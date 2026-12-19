using System.Text.Json;
using SchoolProject.ViewModels;

namespace SchoolProject.Servies;

public sealed record SettlementStatementData(SettlementStatementSnapshot Snapshot,
    FeeOperationViewModel Actor, SettlementEvidenceViewModel Evidence,
    StudentPaymentEvidenceViewModel? StudentEvidence, string CurrentFundsStatus, string CurrentFeeStatus,
    DateTime? RefundedAt, bool LegacyExtract);

public static class SettlementStatementPolicy
{
    // Only confirmed records with a real stored code, attachment and a unique authenticated actor.
    // Older coded records without a snapshot can be extracted only while the original paid,
    // transferred payment is still intact. Never invent a historical snapshot or actor.
    public static SettlementStatementData? Build(SettlementReviewViewModel review)
    {
        var f = review.Fee;
        if (f.Id <= 0 || f.TransferredAt == null || f.SettlementCode != SettlementCodePolicy.Create(f.Id, f.TransferredAt.Value)
            || review.Evidence == null || review.Evidence.SizeBytes <= 0)
            return null;
        var actors = f.AdminActions?.Where(a => a.Operation == FeeOperationAudit.Settlement && a.FeeId == f.Id).ToList();
        if (actors?.Count != 1 || string.IsNullOrWhiteSpace(actors[0].UserId)) return null;
        bool legacy = review.StatementSnapshotJson == null;
        SettlementStatementSnapshot? s;
        if (legacy)
        {
            if (f.FundsStatus != "Transferred" || f.Status != "Paid" || f.RefundedAt.HasValue ||
                f.TotalAmount <= 0 || review.RecordedAmount != f.TotalAmount ||
                f.PaidAt == null || string.IsNullOrWhiteSpace(f.TransactionId)) return null;
            // Prior confirmation required exact equality of all three amounts.
            s = SettlementStatementSnapshot.Capture(f, f.TotalAmount, f.TotalAmount, null, null, null);
        }
        else
        {
            try { s = JsonSerializer.Deserialize<SettlementStatementSnapshot>(review.StatementSnapshotJson!); }
            catch (JsonException) { return null; }
        }
        if (s == null || s.FeeId != f.Id || s.StudentId != f.StudentId || s.Code != f.SettlementCode ||
            Math.Abs((s.ConfirmedAt - f.TransferredAt.Value).Ticks) >= TimeSpan.TicksPerMillisecond || s.DueAmount <= 0 ||
            s.RecordedAmount != s.DueAmount || s.ActualAmount != s.DueAmount ||
            s.PaidAt == null || string.IsNullOrWhiteSpace(s.TransactionId)) return null;
        return new(s, actors[0], review.Evidence, f.StudentEvidence, f.FundsStatus, f.Status, f.RefundedAt, legacy);
    }
}
