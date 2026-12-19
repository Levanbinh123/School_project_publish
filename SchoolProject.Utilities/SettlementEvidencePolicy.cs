namespace SchoolProject.Utilities;

// This is a bounded file-type check, not antivirus scanning or proof of authenticity.
// Only downloadable files are served, never executable content or a public URL.
public static class SettlementEvidencePolicy
{
    public const int MaxBytes = 2 * 1024 * 1024;
    public sealed record CheckedFile(string FileName, string ContentType);

    public static CheckedFile? Check(string? fileName, byte[]? bytes)
    {
        if (bytes == null || bytes.Length < 8 || bytes.Length > MaxBytes || string.IsNullOrWhiteSpace(fileName))
            return null;
        var leaf = Path.GetFileName(fileName.Replace((char)92, '/'));
        var ext = Path.GetExtension(leaf).ToLowerInvariant();
        ReadOnlySpan<byte> data = bytes;
        string? contentType = ext switch
        {
            ".png" when data.Length >= 33 && data.StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) && data.Slice(12, 4).SequenceEqual("IHDR"u8) => "image/png",
            ".jpg" or ".jpeg" when data.StartsWith(new byte[] { 255, 216, 255 }) && data.EndsWith(new byte[] { 255, 217 }) => "image/jpeg",
            ".pdf" when data.StartsWith("%PDF-"u8) && data[Math.Max(0, data.Length - 1024)..].IndexOf("%%EOF"u8) >= 0 => "application/pdf",
            _ => null
        };
        if (contentType == null) return null;
        var stem = new string(Path.GetFileNameWithoutExtension(leaf).Where(c =>
            char.IsLetterOrDigit(c) || c is ' ' or '-' or '_' or '.').ToArray()).Trim();
        if (stem.Length == 0) stem = "chung-tu";
        if (stem.Length > 140) stem = stem[..140];
        return new CheckedFile(stem + ext, contentType);
    }
}
