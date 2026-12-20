
using SchoolProject.Models;

namespace SchoolProject.ViewModels
{
    public class FeeViewModel
    {
        public FeeViewModel(Fee fee)
        {
            Id = fee.Id;

            StudentId = fee.StudentId;
            StudentName = fee.Student == null ? null : $"{fee.Student.FirstName} {fee.Student.LastName}".Trim();
            SubjectName = fee.Subject?.Name;
            SessionName = fee.Session?.Name;
            SubjectId = fee.SubjectId;
            SessionId = fee.SessionId;

            Credits = fee.Credits;
            PricePerCredit = fee.PricePerCredit;

            Amount = fee.Amount;
            LateFee = fee.LateFee;
            TotalAmount = fee.TotalAmount;
            PaymentStartDate = fee.PaymentStartDate == DateTime.MinValue ? null : fee.PaymentStartDate;
            FundsStatus = fee.FundsStatus;
            var now = DateTime.Now;
            var outstanding = fee.Status is "Unpaid" or "Pending" or "Overdue";
            IsPaymentWindowOpen = outstanding && fee.FundsStatus == "NotReceived" &&
                PaymentStartDate.HasValue && fee.PaymentStartDate <= now && now <= fee.DueDate;
            IsOverdue = outstanding && fee.FundsStatus == "NotReceived" &&
                PaymentStartDate.HasValue && fee.DueDate < now;
            TransferredAt = fee.TransferredAt;
            RefundedAt = fee.RefundedAt;
            DueDate = fee.DueDate;

            Status = fee.Status;
            PaymentMethod = fee.PaymentMethod;
            TransactionId = fee.TransactionId;
            PaidAt = fee.PaidAt;
        }

        public int Id { get; set; }

        public int StudentId { get; set; }
        public string? StudentName { get; set; }

        public int SubjectId { get; set; }
        public string? SubjectName { get; set; }

        public int SessionId { get; set; }
        public string? SessionName { get; set; }
        public string? AcademicYear { get; set; }
        public string? AttemptKind { get; set; }
        public decimal LateFee { get; set; }
        public decimal TotalAmount { get; set; }
        public DateTime? PaymentStartDate { get; set; }
        public string FundsStatus { get; set; } = "";
        public bool IsPaymentWindowOpen { get; set; }
        public bool IsOverdue { get; set; }
        public bool CanConfirmSettlement { get; set; }
        public bool CanUploadStudentEvidence { get; set; }
        public StudentPaymentEvidenceViewModel? StudentEvidence { get; set; }
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public string? SettlementCode { get; set; }
        public string? SettlementReference { get; set; }
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public string? SettlementGatewayReference { get; set; }
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public List<FeeOperationViewModel>? AdminActions { get; set; }
        public DateTime? TransferredAt { get; set; }
        public DateTime? RefundedAt { get; set; }

        public int Credits { get; set; }

        public decimal PricePerCredit { get; set; }

        public decimal Amount { get; set; }

        public DateTime DueDate { get; set; }

        public string Status { get; set; } = string.Empty;

        public string? PaymentMethod { get; set; }

        public string? TransactionId { get; set; }

        public DateTime? PaidAt { get; set; }
    }
}
