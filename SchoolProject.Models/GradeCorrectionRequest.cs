using System.ComponentModel.DataAnnotations;
namespace SchoolProject.Models;
public class GradeCorrectionRequest
{
    public int Id { get; set; }
    public int StudentScoreId { get; set; }
    public int ClassSessionId { get; set; }
    [MaxLength(450)] public string RequestedBy { get; set; } = "";
    [MaxLength(1000)] public string Reason { get; set; } = "";
    public double OldAttendance { get; set; }
    public double OldQuiz { get; set; }
    public double OldMidterm { get; set; }
    public double OldFinal { get; set; }
    [MaxLength(450)] public string? ReviewedBy { get; set; }
    [MaxLength(1000)] public string? ReviewReason { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public double? ApprovedTotal { get; set; }
    public double OldTotal { get; set; }
    public double ProposedAttendance { get; set; }
    public double ProposedQuiz { get; set; }
    public double ProposedMidterm { get; set; }
    public double ProposedFinal { get; set; }
    [MaxLength(20)] public string Status { get; set; } = "Pending";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
