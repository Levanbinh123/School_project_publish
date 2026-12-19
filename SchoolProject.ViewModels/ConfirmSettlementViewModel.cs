using System.ComponentModel.DataAnnotations;

namespace SchoolProject.ViewModels;

// A bank/receipt reference can be omitted only when the server freshly verifies the exact SePay transaction.
// The client never supplies the internal settlement code or verified gateway reference.
public class ConfirmSettlementViewModel
{
    [StringLength(80)]
    public string? Reference { get; set; }
    public decimal Amount { get; set; }
}
