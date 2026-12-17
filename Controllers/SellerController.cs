using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ReuseMarket.Data;
using ReuseMarket.Models;
using ReuseMarket.Models.ViewModels;

namespace ReuseMarket.Controllers
{
    public class SellerController : Controller
    {
        private readonly ApplicationDbContext _context;

        public SellerController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Profile(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return NotFound();
            }

            var seller = await _context.Users
                .FirstOrDefaultAsync(u => u.Id == id);

            if (seller == null)
            {
                return NotFound();
            }

            var products = await _context.Products
                .Where(p => p.SellerId == id)
                .OrderByDescending(p => p.DatePosted)
                .ToListAsync();

            var isVerified = await _context.SellerVerifications
    .AnyAsync(v => v.SellerId == id && v.Status == "Approved");

            var viewModel = new SellerProfileViewModel
            {
                Seller = seller,
                Products = products,
                IsVerified = isVerified
            };

            return View(viewModel);
        }
    }
}