using System.ComponentModel.DataAnnotations;

namespace SchoolProject.ViewModels;

public sealed class ClassCancellationRequest
{
    [Required, StringLength(500, MinimumLength = 5)]
    public string Reason { get; set; } = "";
    [Required] public int? ExpectedStudents { get; set; }
    [Required] public int? ExpectedRefundCount { get; set; }
    [Required] public decimal? ExpectedRefundAmount { get; set; }
}

public sealed record ClassCancellationPreview(
    int StudentCount, int RefundCount, decimal RefundAmount, bool HasTeacher);

public sealed record ClassCancellationResult(
    int StudentCount, int RefundCount, decimal RefundAmount, int EmailCount, int MissingEmailCount);
