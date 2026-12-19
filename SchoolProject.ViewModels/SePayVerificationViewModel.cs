namespace SchoolProject.ViewModels;

// Minimal order/transaction fields, never the full provider response (which may contain PII).
public record SePayVerificationViewModel
{
    public int PaymentId { get; init; }
    public int FeeId { get; init; }
    public string Environment { get; init; } = "";
    public DateTime CheckedAtUtc { get; init; } = DateTime.UtcNow;
    public string Status { get; init; } = "Unavailable";
    public string Message { get; init; } = "";
    public string? LookupMethod { get; init; }
    public string LocalInvoice { get; init; } = "";
    public string? LocalOrderId { get; init; }
    public string? LocalTransactionReference { get; init; }
    public string LocalStatus { get; init; } = "";
    public decimal LocalAmount { get; init; }
    public decimal FeeAmount { get; init; }
    public string? RemoteInvoice { get; init; }
    public string? RemoteOrderId { get; init; }
    public string? RemoteOrderStatus { get; init; }
    public decimal? RemoteOrderAmount { get; init; }
    public string? RemoteCurrency { get; init; }
    public string? RemoteTransactionReference { get; init; }
    public decimal? RemoteTransactionAmount { get; init; }
    public string? RemoteTransactionStatus { get; init; }
    public string? RemoteTransactionDate { get; init; }
}
