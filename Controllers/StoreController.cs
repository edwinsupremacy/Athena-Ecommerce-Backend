using AthenaEcommerce_website.Data;
using AthenaEcommerce_website.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AthenaEcommerce_website.Controllers;

[ApiController]
[Route("api/store")]
public class StoreController : ControllerBase
{
    private readonly ApplicationDbContext _db;
    public StoreController(ApplicationDbContext db) => _db = db;

    [HttpGet("highlights")]
    public async Task<IActionResult> Highlights()
    {
        var newest = await _db.Item.Where(i => !i.IsDeleted)
            .OrderByDescending(i => i.CreatedAt != null).ThenByDescending(i => i.CreatedAt)
            .Take(4).Include(i => i.ItemSizes).ToListAsync();

        var topIds = await _db.OrderItem                       // most units in paid orders
            .Where(l => l.Order!.Status == OrderStatus.Paid && !l.Item!.IsDeleted)
            .GroupBy(l => l.ItemId)
            .OrderByDescending(g => g.Sum(l => l.Quantity))
            .Select(g => g.Key).Take(4).ToListAsync();
        var top = await _db.Item.Where(i => topIds.Contains(i.Id)).Include(i => i.ItemSizes).ToListAsync();

        object Shape(Item i) => new { i.Id, i.Name, i.Price, i.ImageUrl,   
            Sizes = i.ItemSizes.Select(s => new { s.Size, s.StockAvailable }) };

        return Ok(new { NewArrivals = newest.Select(Shape),
                        BestSellers = top.OrderBy(i => topIds.IndexOf(i.Id)).Select(Shape) });
    }
}