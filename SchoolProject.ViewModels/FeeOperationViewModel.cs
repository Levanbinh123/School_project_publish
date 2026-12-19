namespace SchoolProject.ViewModels;

// Admin-only projection, never returned as part of student finance data.
public record FeeOperationViewModel(
    string Operation, int FeeId, int? PaymentId,
    string UserId, string? UserName, string? FullName, DateTime CreatedAt)
{
    public string ActorLabel => string.IsNullOrWhiteSpace(FullName)
        ? UserName ?? UserId
        : string.IsNullOrWhiteSpace(UserName) ? FullName : $"{FullName} ({UserName})";
}
