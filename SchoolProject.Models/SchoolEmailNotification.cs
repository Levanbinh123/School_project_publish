namespace SchoolProject.Models;

// Durable, private delivery record. Snapshot survives changes to the class or recipient.
public sealed class SchoolEmailNotification
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string EventKey { get; set; } = "";
    public string EventType { get; set; } = "";
    public int? ClassSessionId { get; set; }
    public int? FeeId { get; set; }
    public string RecipientKind { get; set; } = "";
    public int RecipientId { get; set; }
    public string? RecipientUserId { get; set; }
    public string RecipientName { get; set; } = "";
    public string? RecipientEmail { get; set; }
    public string Subject { get; set; } = "";
    public string Body { get; set; } = "";
    public string Status { get; set; } = "Pending";
    public int Attempts { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? LastAttemptAtUtc { get; set; }
    public DateTime? SentAtUtc { get; set; }
    public string? ProviderId { get; set; }
    public string? Error { get; set; }
}
