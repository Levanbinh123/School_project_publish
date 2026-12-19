namespace SchoolProject.ViewModels;

public record SettlementTransactionViewModel(
    int Id, string Provider, string? Method, int StudentId, string? OrderReference, string? ProviderOrderId,
    string? TransactionReference, decimal Amount, string Status,
    DateTime CreatedAt, DateTime? PaidAt, DateTime? RefundedAt, string? RefundReference);

public record SettlementEvidenceViewModel(string FileName, string ContentType, int SizeBytes, DateTime CreatedAt);

public class SettlementReviewViewModel
{
    public FeeViewModel Fee { get; set; } = null!;
    public decimal? RecordedAmount { get; set; }
    public bool CanConfirm { get; set; }
    public string? BlockReason { get; set; }
    public List<SettlementTransactionViewModel> Transactions { get; set; } = new();
    public SettlementEvidenceViewModel? Evidence { get; set; }
    public bool CanDownloadStatement { get; set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public string? StatementSnapshotJson { get; set; }
}
