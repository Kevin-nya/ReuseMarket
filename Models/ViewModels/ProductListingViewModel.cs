using ReuseMarket.Models;

namespace ReuseMarket.Models.ViewModels
{
    public class ProductListingViewModel
    {
        public Product Product { get; set; } = null!;

        public bool IsSellerVerified { get; set; }
    }
}
