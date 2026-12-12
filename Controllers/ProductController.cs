using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using ReuseMarket.Data;
using ReuseMarket.Models;
using System.IO;
using System.Linq;

namespace ReuseMarket.Controllers
{
    public class ProductController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public ProductController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // Display products with search and category filtering.
        public async Task<IActionResult> Index(string searchString, string category)
        {
            var products = _context.Products
                .Include(p => p.Seller)
                .AsQueryable();

            if (!string.IsNullOrEmpty(searchString))
            {
                products = products.Where(p =>
                    p.Name.ToLower().Contains(searchString.ToLower()));
            }

            if (!string.IsNullOrEmpty(category))
            {
                products = products.Where(p =>
                    p.Category == category);
            }

            return View(await products.ToListAsync());
        }

        // Display product details and all images.
        public async Task<IActionResult> Details(int id)
        {
            var product = await _context.Products
                .Include(p => p.Seller)
                .Include(p => p.Images)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (product == null)
            {
                return NotFound();
            }

            return View(product);
        }

        // Open the product editing page.
        [HttpGet]
        [Authorize]
        public async Task<IActionResult> Edit(int id)
        {
            var product = await _context.Products
                .Include(p => p.Images)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (product == null)
            {
                return NotFound();
            }

            var userId = _userManager.GetUserId(User);

            if (product.SellerId != userId)
            {
                return Forbid();
            }

            return View(product);
        }

        // Update product details and add new images.
        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            Product product,
            List<IFormFile> imageFiles)
        {
            if (id != product.Id)
            {
                return BadRequest();
            }

            var existingProduct = await _context.Products
                .Include(p => p.Images)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (existingProduct == null)
            {
                return NotFound();
            }

            var userId = _userManager.GetUserId(User);

            if (existingProduct.SellerId != userId)
            {
                return Forbid();
            }

            // Get newly uploaded images.
            var newImages = imageFiles?
                .Where(i => i.Length > 0)
                .ToList() ?? new List<IFormFile>();

            // Ensure the total number of images does not exceed five.
            if (existingProduct.Images.Count + newImages.Count > 5)
            {
                ModelState.AddModelError(
                    "imageFiles",
                    "A product can have a maximum of 5 images.");
            }

            // Validate image extensions and sizes.
            var allowedExtensions = new[]
            {
                ".jpg", ".jpeg", ".png", ".webp"
            };

            foreach (var image in newImages)
            {
                string extension = Path.GetExtension(image.FileName)
                    .ToLowerInvariant();

                if (!allowedExtensions.Contains(extension))
                {
                    ModelState.AddModelError(
                        "imageFiles",
                        "Only JPG, PNG and WEBP images are allowed.");

                    break;
                }

                if (image.Length > 5 * 1024 * 1024)
                {
                    ModelState.AddModelError(
                        "imageFiles",
                        "Each image must not exceed 5 MB.");

                    break;
                }
            }

            if (!ModelState.IsValid)
            {
                return View(existingProduct);
            }

            // Update product information.
            existingProduct.Name = product.Name;
            existingProduct.Description = product.Description;
            existingProduct.Price = product.Price;
            existingProduct.Category = product.Category;
            existingProduct.Location = product.Location;

            // Prepare the image upload directory.
            string uploadsFolder = Path.Combine(
                Directory.GetCurrentDirectory(),
                "wwwroot/images/products");

            Directory.CreateDirectory(uploadsFolder);

            // Save additional images.
            foreach (var image in newImages)
            {
                string extension = Path.GetExtension(image.FileName)
                    .ToLowerInvariant();

                string uniqueFileName =
                    Guid.NewGuid().ToString() + extension;

                string filePath = Path.Combine(
                    uploadsFolder,
                    uniqueFileName);

                using (var fileStream = new FileStream(
                    filePath,
                    FileMode.Create))
                {
                    await image.CopyToAsync(fileStream);
                }

                string imageUrl =
                    "/images/products/" + uniqueFileName;

                var productImage = new ProductImage
                {
                    ImageUrl = imageUrl,
                    ProductId = existingProduct.Id
                };

                _context.ProductImages.Add(productImage);

                existingProduct.Images.Add(productImage);

                // Set the first image if the product has none.
                if (string.IsNullOrEmpty(existingProduct.ImageUrl))
                {
                    existingProduct.ImageUrl = imageUrl;
                }
            }

            await _context.SaveChangesAsync();

            return RedirectToAction("Details", new
            {
                id = existingProduct.Id
            });
        }

        // Open the product deletion confirmation page.
        [HttpGet]
        [Authorize]
        public async Task<IActionResult> Delete(int id)
        {
            var product = await _context.Products
                .FirstOrDefaultAsync(p => p.Id == id);

            if (product == null)
            {
                return NotFound();
            }

            var userId = _userManager.GetUserId(User);

            if (product.SellerId != userId)
            {
                return Forbid();
            }

            return View(product);
        }

        // Process product deletion.
        [HttpPost, ActionName("Delete")]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var product = await _context.Products
                .FirstOrDefaultAsync(p => p.Id == id);

            if (product == null)
            {
                return NotFound();
            }

            var userId = _userManager.GetUserId(User);

            if (product.SellerId != userId)
            {
                return Forbid();
            }

            _context.Products.Remove(product);

            await _context.SaveChangesAsync();

            return RedirectToAction("Index");
        }

        // Open the product creation page.
        [HttpGet]
        [Authorize]
        public IActionResult Create()
        {
            return View();
        }

        // Create a product and save up to five images.
        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            Product product,
            List<IFormFile> imageFiles)
        {
            // Validate image count.
            if (imageFiles != null && imageFiles.Count > 5)
            {
                ModelState.AddModelError(
                    "imageFiles",
                    "You can upload a maximum of 5 images.");
            }

            // Validate image extensions and sizes.
            if (imageFiles != null)
            {
                var allowedExtensions = new[]
                {
                    ".jpg", ".jpeg", ".png", ".webp"
                };

                foreach (var image in imageFiles)
                {
                    if (image.Length == 0)
                    {
                        continue;
                    }

                    string extension = Path.GetExtension(image.FileName)
                        .ToLowerInvariant();

                    if (!allowedExtensions.Contains(extension))
                    {
                        ModelState.AddModelError(
                            "imageFiles",
                            "Only JPG, PNG and WEBP images are allowed.");

                        break;
                    }

                    if (image.Length > 5 * 1024 * 1024)
                    {
                        ModelState.AddModelError(
                            "imageFiles",
                            "Each image must not exceed 5 MB.");

                        break;
                    }
                }
            }

            if (!ModelState.IsValid)
            {
                return View(product);
            }

            // Assign the logged-in seller.
            product.SellerId = _userManager.GetUserId(User);

            // Save product first.
            _context.Products.Add(product);

            await _context.SaveChangesAsync();

            // Save product images.
            if (imageFiles != null)
            {
                string uploadsFolder = Path.Combine(
                    Directory.GetCurrentDirectory(),
                    "wwwroot/images/products");

                Directory.CreateDirectory(uploadsFolder);

                bool isFirstImage = true;

                foreach (var image in imageFiles)
                {
                    if (image.Length == 0)
                    {
                        continue;
                    }

                    string extension = Path.GetExtension(image.FileName)
                        .ToLowerInvariant();

                    string uniqueFileName =
                        Guid.NewGuid().ToString() + extension;

                    string filePath = Path.Combine(
                        uploadsFolder,
                        uniqueFileName);

                    using (var fileStream = new FileStream(
                        filePath,
                        FileMode.Create))
                    {
                        await image.CopyToAsync(fileStream);
                    }

                    string imageUrl =
                        "/images/products/" + uniqueFileName;

                    var productImage = new ProductImage
                    {
                        ImageUrl = imageUrl,
                        ProductId = product.Id
                    };

                    _context.ProductImages.Add(productImage);

                    // Save first image in the older ImageUrl property.
                    if (isFirstImage)
                    {
                        product.ImageUrl = imageUrl;
                        isFirstImage = false;
                    }
                }

                await _context.SaveChangesAsync();
            }

            return RedirectToAction("Index");
        }
    }
}