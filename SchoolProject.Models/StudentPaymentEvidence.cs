namespace SchoolProject.Models;

// A student-submitted attachment, not a confirmed payment or admin settlement certificate.
public class StudentPaymentEvidence
{
    public int FeeId { get; set; }
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public int SizeBytes { get; set; }
    public byte[] Data { get; set; } = Array.Empty<byte>();
    public DateTime UploadedAt { get; set; }
    public string UploadedByUserId { get; set; } = "";
}
