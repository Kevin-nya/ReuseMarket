using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ReuseMarket.Data;
using ReuseMarket.Models;

namespace ReuseMarket.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminVerificationController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public AdminVerificationController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // Display all verification requests.
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var requests = await _context.SellerVerifications
                .Include(v => v.Seller)
                .OrderByDescending(v => v.DateRequested)
                .ToListAsync();
            ViewBag.TotalRequests = requests.Count;
            ViewBag.PendingRequests = requests.Count(v => v.Status == "Pending");
            ViewBag.ApprovedRequests = requests.Count(v => v.Status == "Approved");
            ViewBag.RejectedRequests = requests.Count(v => v.Status == "Rejected");

            return View(requests);
        }

        // Approve a seller verification request.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Approve(int id)
        {
            var verification = await _context.SellerVerifications
                .FirstOrDefaultAsync(v => v.Id == id);

            if (verification == null)
            {
                return NotFound();
            }

            if (verification.Status != "Pending")
            {
                TempData["Error"] = "This request has already been reviewed.";
                return RedirectToAction(nameof(Index));
            }

            verification.Status = "Approved";
            verification.ReviewedBy = _userManager.GetUserId(User);
            verification.DateReviewed = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            TempData["Success"] = "Seller verification approved successfully.";

            return RedirectToAction(nameof(Index));
        }

        // Reject a seller verification request.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reject(int id)
        {
            var verification = await _context.SellerVerifications
                .FirstOrDefaultAsync(v => v.Id == id);

            if (verification == null)
            {
                return NotFound();
            }

            if (verification.Status != "Pending")
            {
                TempData["Error"] = "This request has already been reviewed.";
                return RedirectToAction(nameof(Index));
            }

            verification.Status = "Rejected";
            verification.ReviewedBy = _userManager.GetUserId(User);
            verification.DateReviewed = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            TempData["Success"] = "Seller verification rejected.";

            return RedirectToAction(nameof(Index));
        }
    }
}