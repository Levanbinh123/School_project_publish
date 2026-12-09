namespace SchoolProject.Servies;

public sealed class AssignmentValidationException : System.Exception
{
    public AssignmentValidationException(string message) : base(message) { }
}
