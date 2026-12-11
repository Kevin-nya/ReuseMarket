
using Microsoft.AspNetCore.Identity;

namespace ReuseMarket.Models
{
    public class ApplicationUser : IdentityUser
    {
        public string? FullName { get; set; }

        // Seller profile information
        public string? ProfilePictureUrl { get; set; }

        public string? Location { get; set; }

        public string? Bio { get; set; }

        public DateTime DateJoined { get; set; } = DateTime.UtcNow;
    }
}
