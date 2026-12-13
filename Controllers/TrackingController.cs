using AthenaEcommerce_website.Data;
using AthenaEcommerce_website.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AthenaEcommerce_website.Controllers;

public record TrackRequest(string OrderReference, string PhoneNumber);
public record StageRequest(FulfillmentStage Stage);

[ApiController]
public class TrackingController : ControllerBase
{
    private readonly ApplicationDbContext _db;
    public TrackingController(ApplicationDbContext db) => _db = db;


    private static string Last9(string phone)
    {
        var digits = new string(phone.Where(char.IsDigit).ToArray());
        return digits.Length > 9 ? digits[^9..] : digits;
    }

    [HttpPost("api/tracking")]                          // public; needs BOTH values
    public async Task<IActionResult> Track(TrackRequest request)
    {
        var reference = request.OrderReference.Trim().ToUpper();
        var order = await _db.Order.AsNoTracking()
            .Include(o => o.OrderItems).ThenInclude(l => l.Item)
            .FirstOrDefaultAsync(o => o.OrderReference == reference);
        if (order == null || Last9(order.PhoneNumber) != Last9(request.PhoneNumber))
            return NotFound("No order matches those details.");
        return Ok(new { order.OrderReference, order.Status, Stage = order.FulfillmentStage, order.TotalPrice,
            Items = order.OrderItems.Select(l => new { l.Item!.Name, l.Size, l.Quantity }) });
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("api/orders/{id}/stage")]
    public async Task<IActionResult> SetStage(Guid id, StageRequest request)
    {
        var order = await _db.Order.FindAsync(id);
        if (order == null) return NotFound("Order not found");
        if (order.Status != OrderStatus.Paid) return BadRequest("Only paid orders can be moved.");
        order.FulfillmentStage = request.Stage;
        await _db.SaveChangesAsync();
        return Ok();
    }
}