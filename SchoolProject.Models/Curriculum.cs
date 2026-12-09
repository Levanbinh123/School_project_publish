using System.ComponentModel.DataAnnotations;
namespace SchoolProject.Models;
public class Curriculum
{
    public int Id { get; set; }
    public int MajorId { get; set; }
    [MaxLength(80)] public string Version { get; set; } = string.Empty;
    public int RequiredCredits { get; set; }
    public double MinimumGraduationGpa { get; set; }
    public bool IsPublished { get; set; }
    public bool IsArchived { get; set; }
    public ICollection<CurriculumSubject> Subjects { get; set; } = new List<CurriculumSubject>();
}
public class CurriculumSubject
{
    public int CurriculumId { get; set; }
    public int SubjectId { get; set; }
    public int Credits { get; set; }
    public int YearLevel { get; set; }
    public bool IsRequired { get; set; }
}
