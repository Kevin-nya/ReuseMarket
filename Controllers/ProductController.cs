using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using ReuseMarket.Data;
using ReuseMarket.Models;
using System.IO;
using System.Linq;
using ReuseMarket.Models.ViewModels;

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

            var productList = await products
                .OrderByDescending(p => p.DatePosted)
                .ToListAsync();

            var viewModel = new List<ProductListingViewModel>();

            foreach (var product in productList)
            {
                bool isVerified = false;

                if (product.SellerId != null)
                {
                    isVerified = await _context.SellerVerifications
                        .AnyAsync(v =>
                            v.SellerId == product.SellerId &&
                            v.Status == "Approved");
                }

                viewModel.Add(new ProductListingViewModel
                {
                    Product = product,
                    IsSellerVerified = isVerified
                });
            }

            return View(viewModel);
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

            ViewBag.IsSellerVerified = await _context.SellerVerifications
                .AnyAsync(v =>
                    v.SellerId == product.SellerId &&
                    v.Status == "Approved");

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

            // Update product details, add new images and remove selected images.
            [HttpPost]
            [Authorize]
            [ValidateAntiForgeryToken]
            public async Task<IActionResult> Edit(
                int id,
                Product product,
                List<IFormFile> imageFiles,
                List<int> imagesToDelete)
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

                // Identify images belonging to this product that were selected for removal.
                imagesToDelete ??= new List<int>();

                var imagesBeingRemoved = existingProduct.Images
                    .Where(i => imagesToDelete.Contains(i.Id))
                    .ToList();

                // Get newly uploaded images.
                var newImages = imageFiles?
                    .Where(i => i.Length > 0)
                    .ToList() ?? new List<IFormFile>();

                // Calculate remaining images after removal.
                int remainingImages =
                    existingProduct.Images.Count - imagesBeingRemoved.Count;

                // Enforce maximum of five images.
                if (remainingImages + newImages.Count > 5)
                {
                    ModelState.AddModelError(
                        "imageFiles",
                        "A product can have a maximum of 5 images.");
                }

                // Validate uploaded images.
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

                // Prepare upload directory.
                string uploadsFolder = Path.Combine(
                    Directory.GetCurrentDirectory(),
                    "wwwroot/images/products");

                Directory.CreateDirectory(uploadsFolder);

                // Remove selected images from the database.
                foreach (var image in imagesBeingRemoved)
                {
                    existingProduct.Images.Remove(image);
                    _context.ProductImages.Remove(image);
                }

                // Add new images.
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
                }

                // Update the main product image.
                existingProduct.ImageUrl = existingProduct.Images
                    .FirstOrDefault()?.ImageUrl;

                // Save database changes.
                await _context.SaveChangesAsync();

                // Delete removed image files from storage.
                foreach (var image in imagesBeingRemoved)
                {
                    string fileName = Path.GetFileName(image.ImageUrl);

                    string filePath = Path.Combine(
                        uploadsFolder,
                        fileName);

                    if (System.IO.File.Exists(filePath))
                    {
                        System.IO.File.Delete(filePath);
                    }
                }

                return RedirectToAction("Details", new
                {
                    id = existingProduct.Id
                });
            }
            // Mark a product as sold.
[HttpPost]
[Authorize]
[ValidateAntiForgeryToken]
public async Task<IActionResult> MarkAsSold(int id)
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

    product.IsSold = true;

    await _context.SaveChangesAsync();

    TempData["Success"] = "Your product has been marked as sold.";

    return RedirectToAction("Details", new { id = product.Id });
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