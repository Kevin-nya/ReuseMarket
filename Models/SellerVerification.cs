using System.ComponentModel.DataAnnotations;

namespace ReuseMarket.Models
{
    public class SellerVerification
    {
        public int Id { get; set; }

        // Seller requesting verification.
        [Required]
        public string SellerId { get; set; } = string.Empty;

        public ApplicationUser? Seller { get; set; }

        // Verification request details.
        [Required]
        [StringLength(500)]
        public string Reason { get; set; } = string.Empty;

        // Pending, Approved or Rejected.
        public string Status { get; set; } = "Pending";

        // Admin who reviewed the request.
        public string? ReviewedBy { get; set; }

        public DateTime DateRequested { get; set; } = DateTime.UtcNow;

        public DateTime? DateReviewed { get; set; }
    }
}