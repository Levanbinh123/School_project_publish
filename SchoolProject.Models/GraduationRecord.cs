using System.ComponentModel.DataAnnotations;
namespace SchoolProject.Models;
public class GraduationRecord
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public int MajorId { get; set; }
    public int RequiredCredits { get; set; }
    public int PassedCredits { get; set; }
    public int CurriculumPassedCredits { get; set; }
    public double Gpa { get; set; }
    public double MinimumGpa { get; set; }
    public DateTime ApprovedAt { get; set; }
    [MaxLength(450)] public string ApprovedBy { get; set; } = "";
    [MaxLength(1000)] public string Reason { get; set; } = "";
    public string ReviewJson { get; set; } = "";
}
