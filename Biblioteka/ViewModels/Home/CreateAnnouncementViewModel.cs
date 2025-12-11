using System.ComponentModel.DataAnnotations;

namespace Biblioteka.ViewModels.Home
{
    public class CreateAnnouncementViewModel
    {
        [Required]
        [StringLength(150)]
        public string Title { get; set; } = string.Empty;

        [Required]
        [DataType(DataType.MultilineText)]
        public string Content { get; set; } = string.Empty;

        [Display(Name = "Widoczna")]
        public bool IsActive { get; set; } = true;
    }
}
