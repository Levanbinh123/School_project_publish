using System.ComponentModel.DataAnnotations;

namespace SchoolProject.ViewModels
{
    public class ConfirmCashFeeViewModel
    {
        [Required, StringLength(80, MinimumLength = 1)]
        public string Reference { get; set; } = "";
        public decimal Amount { get; set; }
    }
}
