namespace SchoolProject.Models;

// Stored separately so ordinary fee/report queries never load the attachment.
public class FeeSettlementEvidence
{
    public int FeeId { get; set; }
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public int SizeBytes { get; set; }
    public byte[] Data { get; set; } = Array.Empty<byte>();
    public string? StatementSnapshotJson { get; set; }
    public DateTime CreatedAt { get; set; }
}
