using AthenaEcommerce_website.Data;
using AthenaEcommerce_website.DTOs.Callbacks;
using AthenaEcommerce_website.DTOs.CheckoutDto;
using AthenaEcommerce_website.Models;
using AthenaEcommerce_website.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AthenaEcommerce_website.Controllers.CheckoutService
{
    [Route("transaction")]
    [ApiController]
    public class CheckoutService : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly MpesaService _mpesaService;

        private readonly EmailService _email;

        public CheckoutService(ApplicationDbContext context, MpesaService mpesaService,EmailService email)
        {
            _context = context;
            _mpesaService = mpesaService;
            _email = email;
        }


        [HttpPost("checkout-items")]
        public async Task<IActionResult> CheckoutItems([FromBody] CheckoutRequestDto checkoutRequestDto)
        {
            if (checkoutRequestDto == null || checkoutRequestDto.Items == null || checkoutRequestDto.Items.Count == 0)
            {
                return BadRequest("Invalid checkout request.");
            }

            if (!ModelState.IsValid)
            {
                return BadRequest("Please provide valid checkout items");
            }

            var order = new Order
            {
                FirstName = checkoutRequestDto.FirstName,
                SecondName = checkoutRequestDto.SecondName,
                PhoneNumber = checkoutRequestDto.PhoneNumber,
                Email = checkoutRequestDto.Email?.Trim() ?? string.Empty,
                ModeOfCollection = checkoutRequestDto.ModeOfCollection,
                DeliveryLocation = checkoutRequestDto.DeliveryLocation,
                OrderReference = Guid.NewGuid().ToString("N").Substring(0, 8).ToUpper(),
                Status = OrderStatus.Pending,
            };

            decimal totalPrice = 0;

            foreach (var checkoutItem in checkoutRequestDto.Items)
            {
                var item = await _context.Item.FindAsync(checkoutItem.ItemId);

                if (item == null)
                {
                    return BadRequest($"Item {checkoutItem.ItemId} not found.");
                }

                var itemSize = await _context.ItemSize
                    .FirstOrDefaultAsync(s => s.ItemId == checkoutItem.ItemId && s.Size == checkoutItem.Size);

                if (itemSize == null)
                {
                    return BadRequest($"Size {checkoutItem.Size} not available for {item.Name}.");
                }

                if (itemSize.StockAvailable < checkoutItem.Quantity)
                {
                    return BadRequest($"Not enough stock for {item.Name} in size {checkoutItem.Size}.");
                }

                var orderItem = new OrderItem
                {
                    ItemId = item.Id,
                    Size = checkoutItem.Size,
                    Quantity = checkoutItem.Quantity,
                    PriceAtPurchase = item.Price,
                };

                order.OrderItems.Add(orderItem);

                itemSize.StockAvailable -= checkoutItem.Quantity;

                totalPrice += item.Price * checkoutItem.Quantity;
            }

            order.TotalPrice = totalPrice;

            _context.Order.Add(order);
            await _context.SaveChangesAsync();

            /////mpesa stk push




            MpesaStkPushResponse stkResponse;
            try
            {
                stkResponse = await _mpesaService.InitiateStkPushAsync(
                checkoutRequestDto.PhoneNumber, totalPrice, order.OrderReference);
            }
            catch (Exception ex)
            {
                foreach (var orderItem in order.OrderItems)
                {
                    var itemSize = await _context.ItemSize
                        .FirstOrDefaultAsync(s => s.ItemId == orderItem.ItemId && s.Size == orderItem.Size);

                    if (itemSize != null) itemSize.StockAvailable += orderItem.Quantity;
                }

                order.Status = OrderStatus.Failed;
                await _context.SaveChangesAsync();

                return StatusCode(502, $"Payment initiation failed: {ex.Message}");
            }

            order.CheckoutRequestId = stkResponse.CheckoutRequestID;
            await _context.SaveChangesAsync();


            return Ok(new
            {
                order.OrderReference,
                TotalPrice = totalPrice,
                stkResponse.CustomerMessage
            });
        }

        [HttpPost("mpesa-callback")]
        public async Task<IActionResult> MpesaCallback([FromBody] MpesaCallbackDto callback)
        {
            var stkCallback = callback.Body.StkCallback;

            var order = await _context.Order
                .Include(o => o.OrderItems)
                .FirstOrDefaultAsync(o => o.CheckoutRequestId == stkCallback.CheckoutRequestID);

            if (order == null)
                return Ok(new { ResultCode = 0, ResultDesc = "Accepted" });

            if (order.Status != OrderStatus.Pending)
                return Ok(new { ResultCode = 0, ResultDesc = "Accepted" });

            
            MpesaStkQueryResponse verified;
            try
            {
                verified = await _mpesaService.QueryStkStatusAsync(stkCallback.CheckoutRequestID);
            }
            catch (Exception)
            {
                // Could not verify right now 
                return Ok(new { ResultCode = 0, ResultDesc = "Accepted" });
            }

            if (verified.ResultCode == "0")
            {
                var receiptItem = stkCallback.CallbackMetadata?.Item
                    .FirstOrDefault(i => i.Name == "MpesaReceiptNumber");

                var amountItem = stkCallback.CallbackMetadata?.Item
                    .FirstOrDefault(i => i.Name == "Amount");
                var paidAmount = amountItem?.Value.GetDecimal() ?? 0;

                if (paidAmount < order.TotalPrice)
                {
                    await RestoreStockAsync(order);
                    order.Status = OrderStatus.Failed;
                }
                else
                {
                    var receipt = receiptItem?.Value.GetString();

var changed = await _context.Order
    .Where(o => o.Id == order.Id && o.Status == OrderStatus.Pending)
    .ExecuteUpdateAsync(s => s
        .SetProperty(o => o.Status, OrderStatus.Paid)
        .SetProperty(o => o.MpesaReceiptNumber, receipt));

if (changed == 1 && !string.IsNullOrWhiteSpace(order.Email))
{
    var paid = await _context.Order
        .AsNoTracking()
        .Include(o => o.OrderItems)
        .ThenInclude(i => i.Item)
        .FirstAsync(o => o.Id == order.Id);

    await _email.SendReceiptAsync(paid);
}

return Ok(new { ResultCode = 0, ResultDesc = "Accepted" });
                }
            }
            else
            {
                await RestoreStockAsync(order);
                order.Status = OrderStatus.Failed;
            }

            await _context.SaveChangesAsync();

            return Ok(new { ResultCode = 0, ResultDesc = "Accepted" });
        }

        private async Task RestoreStockAsync(Order order)
        {
            foreach (var orderItem in order.OrderItems)
            {
                var itemSize = await _context.ItemSize
                    .FirstOrDefaultAsync(s => s.ItemId == orderItem.ItemId && s.Size == orderItem.Size);

                if (itemSize != null) itemSize.StockAvailable += orderItem.Quantity;
            }

        }
        [HttpGet("status/{orderReference}")]
        public async Task<IActionResult> GetOrderStatus(string orderReference)
        {
            var order = await _context.Order
                .FirstOrDefaultAsync(o => o.OrderReference == orderReference);

            if (order == null) return NotFound();

            return Ok(new
            {
                order.OrderReference,
                order.Status,
                order.MpesaReceiptNumber
            });
        }

    }
    

}
