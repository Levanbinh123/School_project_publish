namespace SchoolProject.ViewModels;

// Immutable facts at settlement time. Actor identity is already stored in the structured audit log.
public sealed record SettlementStatementSnapshot(
    int FeeId, string Code, DateTime ConfirmedAt, int StudentId, string? StudentName,
    int SubjectId, string? SubjectName, int SessionId, string? SessionName, string? AcademicYear,
    string? PaymentMethod, string? TransactionId, DateTime? PaidAt,
    string? GatewayReference, string? BankReference,
    decimal DueAmount, decimal RecordedAmount, decimal ActualAmount,
    string? GatewayCheckStatus, DateTime? GatewayCheckedAtUtc)
{
    public static SettlementStatementSnapshot Capture(FeeViewModel fee, decimal recorded, decimal actual,
        string? academicYear, string? gatewayStatus, DateTime? gatewayCheckedAtUtc) => new(
            fee.Id, fee.SettlementCode!, DateTime.SpecifyKind(fee.TransferredAt!.Value, DateTimeKind.Unspecified), fee.StudentId, fee.StudentName,
            fee.SubjectId, fee.SubjectName, fee.SessionId, fee.SessionName, academicYear,
            fee.PaymentMethod, fee.TransactionId, fee.PaidAt.HasValue ? DateTime.SpecifyKind(fee.PaidAt.Value, DateTimeKind.Unspecified) : null,
            fee.SettlementGatewayReference,
            fee.SettlementReference, fee.TotalAmount, recorded, actual, gatewayStatus, gatewayCheckedAtUtc);
}
