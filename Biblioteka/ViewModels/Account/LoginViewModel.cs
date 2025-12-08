using System.ComponentModel.DataAnnotations;

namespace Biblioteka.ViewModels.Account
{
    public class LoginViewModel
    {
        [Required]
        [Display(Name = "Login lub email")]
        public string UserNameOrEmail { get; set; } = string.Empty;

        [Required]
        [DataType(DataType.Password)]
        [Display(Name = "Hasło")]
        public string Password { get; set; } = string.Empty;

        [Display(Name = "Zapamiętaj mnie")]
        public bool RememberMe { get; set; }
    }
}

