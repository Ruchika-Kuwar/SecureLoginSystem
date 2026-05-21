using System.ComponentModel.DataAnnotations;

namespace LoginSystem.Models
{
    public class ResetPasswordViewModel
    {
        public string Token { get; set; } = string.Empty;

        [Required]
        public string NewPassword { get; set; } = string.Empty;

        [Required]
        [Compare("NewPassword")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }
}