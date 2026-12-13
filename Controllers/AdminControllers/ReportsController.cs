using System.Globalization;
using AthenaEcommerce_website.Data;
using AthenaEcommerce_website.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AthenaEcommerce_website.Controllers.AdminControllers;

[Route("api/reports")]
[ApiController]
[Authorize(Roles = "Admin")]
public class ReportsController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    public ReportsController(ApplicationDbContext context) => _context = context;

    [HttpGet("monthly-sales")]
    public async Task<IActionResult> MonthlySales([FromQuery] string? month)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Africa/Nairobi");  // shop's clock
        var now = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, zone);
        var start = new DateTime(now.Year, now.Month, 1);
        if (month != null && !DateTime.TryParseExact(month, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out start))
            return BadRequest("Month must look like 2026-12.");
        var fromUtc = TimeZoneInfo.ConvertTimeToUtc(start, zone);          // database uses UTC
        var toUtc = TimeZoneInfo.ConvertTimeToUtc(start.AddMonths(1), zone);

        var orders = await _context.Order.AsNoTracking()
            .Include(o => o.OrderItems).ThenInclude(i => i.Item)
            .Where(o => o.Status == OrderStatus.Paid && o.CreatedAt >= fromUtc && o.CreatedAt < toUtc)
            .OrderBy(o => o.CreatedAt).ToListAsync();
        var lines = orders.SelectMany(o => o.OrderItems).ToList();

        return Ok(new
        {
            Month = start.ToString("MMMM yyyy", CultureInfo.InvariantCulture),
            MonthKey = start.ToString("yyyy-MM"),
            GeneratedAt = now.ToString("dd MMM yyyy, HH:mm"),
            Revenue = orders.Sum(o => o.TotalPrice),
            OrderCount = orders.Count,
            ItemsSold = lines.Sum(l => l.Quantity),
            Orders = orders.Select(o => new
            {
                Date = TimeZoneInfo.ConvertTimeFromUtc(o.CreatedAt, zone).ToString("dd MMM"),
                o.OrderReference,
                Customer = $"{o.FirstName} {o.SecondName}",
                Receipt = o.MpesaReceiptNumber ?? "-",
                o.TotalPrice
            }),
            Products = lines.GroupBy(l => l.Item?.Name ?? "Item")
                .Select(g => new { Name = g.Key, Quantity = g.Sum(l => l.Quantity), Revenue = g.Sum(l => l.Quantity * l.PriceAtPurchase) })
                .OrderByDescending(p => p.Revenue)
        });
    }
}