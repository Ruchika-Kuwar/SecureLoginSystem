using System.ComponentModel.DataAnnotations;

namespace LoginSystem.Models
{
    public class User
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Name required")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "Email required")]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Password required")]
        public string Password { get; set; } = string.Empty;

        public string Role { get; set; } = "User";

        public string? ResetToken { get; set; }

        public string? OtpCode { get; set; }

        public DateTime? OtpExpiry { get; set; }
    }
}