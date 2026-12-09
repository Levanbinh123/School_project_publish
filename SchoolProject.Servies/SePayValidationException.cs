namespace SchoolProject.Servies;

public sealed class SePayValidationException : System.Exception
{
    public SePayValidationException(string message) : base(message) { }
}
