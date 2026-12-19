namespace SchoolProject.Models;

public class Faculty
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

public class Department
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int FacultyId { get; set; }
}
