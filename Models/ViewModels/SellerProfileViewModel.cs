using ReuseMarket.Models;

namespace ReuseMarket.Models.ViewModels
{
    public class SellerProfileViewModel
    {
        public ApplicationUser Seller { get; set; } = null!;

        public List<Product> Products { get; set; } = new List<Product>();

        public bool IsVerified { get; set; }
    }
}