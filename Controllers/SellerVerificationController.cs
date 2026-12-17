using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ReuseMarket.Data;
using ReuseMarket.Models;

namespace ReuseMarket.Controllers
{
    [Authorize]
    public class SellerVerificationController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public SellerVerificationController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // Display verification request form.
        [HttpGet]
        [ActionName("Request")]
        public async Task<IActionResult> RequestForm()
        {
            var sellerId = _userManager.GetUserId(User);

            var existingRequest = await _context.SellerVerifications
                .AnyAsync(v => v.SellerId == sellerId &&
                    (v.Status == "Pending" || v.Status == "Approved"));

            if (existingRequest)
            {
                return RedirectToAction(nameof(MyStatus));
            }

            return View();
        }

        // Submit verification request.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [ActionName("Request")]
        public async Task<IActionResult> SubmitRequest(string reason)
        {
            var sellerId = _userManager.GetUserId(User);

            if (string.IsNullOrWhiteSpace(reason))
            {
                ModelState.AddModelError(
                    "reason",
                    "Please explain why you are requesting verification."
                );

                return View();
            }

            reason = reason.Trim();

            if (reason.Length > 500)
            {
                ModelState.AddModelError(
                    "reason",
                    "Your explanation cannot exceed 500 characters."
                );

                return View();
            }

            var existingRequest = await _context.SellerVerifications
                .AnyAsync(v => v.SellerId == sellerId &&
                    (v.Status == "Pending" || v.Status == "Approved"));

            if (existingRequest)
            {
                return RedirectToAction(nameof(MyStatus));
            }

            var verification = new SellerVerification
            {
                SellerId = sellerId!,
                Reason = reason,
                Status = "Pending",
                DateRequested = DateTime.UtcNow
            };

            _context.SellerVerifications.Add(verification);

            await _context.SaveChangesAsync();

            TempData["Success"] = "Your verification request was submitted successfully.";

            return RedirectToAction(nameof(MyStatus));
        }

        // Display seller verification status.
        [HttpGet]
        public async Task<IActionResult> MyStatus()
        {
            var sellerId = _userManager.GetUserId(User);

            var verification = await _context.SellerVerifications
                .Where(v => v.SellerId == sellerId)
                .OrderByDescending(v => v.DateRequested)
                .FirstOrDefaultAsync();

            return View(verification);
        }
    }
}