using SchoolProject.Models;

namespace SchoolProject.Servies.Academiyear;

public interface IYearMinutes
{
    Task LockAsync(int id);
    Task ArchiveAsync(AcademicYear year, byte[] signature, string? previewToken);
}
