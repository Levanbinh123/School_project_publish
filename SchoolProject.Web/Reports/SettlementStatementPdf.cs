using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using SchoolProject.Servies;

namespace SchoolProject.Web.Reports;

/// <summary>Small, dependency-free A4 report writer. Embeds Noto Sans (OFL) and a Unicode map.
/// All dynamic text is hex-encoded, not inserted as raw PDF instructions.</summary>
public static partial class SettlementStatementPdf
{
    private static readonly CultureInfo Vi = CultureInfo.GetCultureInfo("vi-VN");
    private static readonly Lazy<Font> Regular = new(() => new Font("Regular"));
    private static readonly Lazy<Font> Bold = new(() => new Font("Bold"));
    private static string N(double d) => d.ToString("0.###", CultureInfo.InvariantCulture);
    private static string Date(DateTime? d) => d?.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture) ?? "Không có";
    private static string Money(decimal m) => m.ToString(m == decimal.Truncate(m) ? "#,0" : "#,0.00", Vi) + " VND";
    private static string Show(string? s) => string.IsNullOrWhiteSpace(s) ? "Không có" : s.Trim();

    public static byte[] Render(SettlementStatementData statement, string? institution, string? address, DateTime printedAt)
    {
        var s = statement.Snapshot;
        var l = new Layout(s.Code);
        l.Center(string.IsNullOrWhiteSpace(institution) ? "HỆ THỐNG QUẢN LÝ ĐÀO TẠO" : institution, 11, true);
        if (!string.IsNullOrWhiteSpace(address)) l.Center(address, 9);
        l.Gap(8);
        l.Center("PHIẾU ĐỐI SOÁT THANH TOÁN HỌC PHÍ", 16, true);
        l.Center("Chứng từ đối chiếu nội bộ", 10);
        l.Center("Số: " + s.Code, 11, true);
        l.Center("Ngày xác nhận: " + Date(s.ConfirmedAt), 10);
        l.Gap(8);
        l.Section("I. THÔNG TIN SINH VIÊN VÀ KHOẢN PHÍ");
        l.Row("Họ và tên", Show(s.StudentName));
        l.Row("ID sinh viên / ID học phí", $"{s.StudentId} / {s.FeeId}");
        l.Row("Môn học", Show(s.SubjectName) + $" (ID {s.SubjectId})");
        l.Row("Học kỳ / năm học", Show(s.SessionName) + (s.AcademicYear == null ? "" : " / " + s.AcademicYear));
        l.Section("II. THÔNG TIN GIAO DỊCH");
        l.Row("Phương thức", s.PaymentMethod switch { "SEPAY" => "SePay", "VNPAY" => "VNPay", "CASH" => "Tiền mặt", _ => Show(s.PaymentMethod) });
        l.Row("Mã giao dịch ghi nhận", Show(s.TransactionId));
        l.Row("Thời điểm thanh toán", Date(s.PaidAt));
        if (s.PaymentMethod == "SEPAY")
        {
            l.Row("Mã SePay đã xác minh", Show(s.GatewayReference));
            if (s.GatewayCheckedAtUtc.HasValue)
                l.Row("Tra cứu SePay (UTC)", GatewayStatus(s.GatewayCheckStatus) + " / " + Date(s.GatewayCheckedAtUtc));
        }
        l.Row("Mã sao kê / phiếu thu", Show(s.BankReference));
        l.Section("III. KẾT QUẢ TẠI THỜI ĐIỂM ĐỐI SOÁT");
        l.Row("Học phí phải thu", Money(s.DueAmount), true);
        l.Row("Thanh toán đã ghi nhận", Money(s.RecordedAmount), true);
        l.Row("Thực nhận Admin xác nhận", Money(s.ActualAmount), true);
        l.Row("Chênh lệch thực nhận", Money(s.ActualAmount - s.DueAmount), true);
        l.Note("Bằng chữ: " + AmountInWords(s.ActualAmount) + ".");
        l.Section("IV. CHỨNG TỪ KÈM THEO");
        l.Row("Chứng từ Admin lưu", statement.Evidence.FileName);
        if (statement.StudentEvidence != null)
            l.Row("Minh chứng sinh viên", statement.StudentEvidence.FileName);
        l.Section("V. XÁC NHẬN VÀ LƯU VẾT", 120);
        l.Row("Người xác nhận", statement.Actor.ActorLabel);
        l.Row("ID tài khoản xác nhận", statement.Actor.UserId);
        l.Row("Kết quả lúc xác nhận", "Khớp số tiền; đã ghi nhận đối soát.");
        l.Row("Trạng thái hiện tại", CurrentStatus(statement));
        l.Note(statement.LegacyExtract
            ? "Bản trích xuất từ hồ sơ đã xác nhận trước khi lưu ảnh chụp dữ liệu; tên sinh viên, môn và học kỳ theo dữ liệu hiện tại."
            : "Thông tin giao dịch và số tiền lấy từ ảnh chụp dữ liệu tại lần xác nhận; trạng thái hiện tại có thể thay đổi.");
        l.Note("Admin đã xác nhận dựa trên chứng từ thực tế. Phiếu nội bộ không thay thế sao kê, hóa đơn hoặc biên lai chính thức; không phải chữ ký số.");
        l.SignatureSpace();
        return l.Finish(s.Code, printedAt);
    }

    private static string GatewayStatus(string? s) => s switch {
        "Matched" => "Khớp", "OrderMatched" => "Khớp đơn, thiếu mã giao dịch",
        "Unavailable" => "Không truy vấn được", _ => Show(s) };
    private static string CurrentStatus(SettlementStatementData d) => d.CurrentFundsStatus switch {
        "Transferred" when d.CurrentFeeStatus == "Paid" => "Đã đối soát",
        "RefundPending" => "Chờ hoàn tiền (sau đối soát)",
        "Refunded" => "Đã hoàn tiền: " + Date(d.RefundedAt),
        _ => "Đã thay đổi sau đối soát; kiểm tra hồ sơ hiện tại"
    };

    public static string AmountInWords(decimal amount)
    {
        if (amount < 0 || amount > 999999999999999999m) return Money(amount);
        string[] digits = ["không","một","hai","ba","bốn","năm","sáu","bảy","tám","chín"];
        string[] groups = ["","nghìn","triệu","tỷ","nghìn tỷ","triệu tỷ"];
        long v = (long)decimal.Truncate(amount);
        var chunks = new List<int>(); do { chunks.Add((int)(v % 1000)); v /= 1000; } while (v > 0);
        var result = new List<string>();
        for (int i = chunks.Count - 1; i >= 0; i--)
        {
            int x = chunks[i]; if (x == 0 && chunks.Count > 1) continue;
            int h = x / 100, t = x / 10 % 10, u = x % 10;
            bool readHundreds = h > 0 || i < chunks.Count - 1;
            if (readHundreds) { result.Add(digits[h]); result.Add("trăm"); }
            if (t > 1) { result.Add(digits[t]); result.Add("mươi"); }
            else if (t == 1) result.Add("mười");
            else if (u > 0 && readHundreds) result.Add("lẻ");
            if (u > 0 || x == 0 && chunks.Count == 1)
                result.Add(u == 1 && t > 1 ? "mốt" : u == 5 && t > 0 ? "lăm" : digits[u]);
            if (i > 0) result.Add(groups[i]);
        }
        var text = string.Join(" ", result) + " đồng";
        var fractional = amount - decimal.Truncate(amount);
        if (fractional != 0) text += " và " + fractional.ToString("0.############################", Vi) + " đồng";
        return char.ToUpper(text[0], Vi) + text[1..];
    }

    private sealed class Font
    {
        public readonly string Name;
        private readonly byte[] _font, _map;
        public Font(string style)
        {
            Name = "NotoSans-" + style;
            _font = ReadResource(Name + ".ttf"); _map = ReadResource(Name + ".map");
            if (_map.Length != 65536 * 4) throw new InvalidDataException("Font map invalid.");
        }
        private static byte[] ReadResource(string name)
        {
            using var s = typeof(SettlementStatementPdf).Assembly.GetManifestResourceStream("SchoolProject.Web.Reports.Fonts." + name)
                ?? throw new InvalidOperationException("Missing embedded PDF font: " + name);
            using var m = new MemoryStream(); s.CopyTo(m); return m.ToArray();
        }
        private ushort Gid(char c) => BinaryPrimitives.ReadUInt16BigEndian(_map.AsSpan(c * 4, 2));
        private int Width(char c) => BinaryPrimitives.ReadUInt16BigEndian(_map.AsSpan(c * 4 + 2, 2));
        public string Clean(string s)
        {
            // Vietnamese is normalized to NFC; unsupported glyphs explicitly appear as ?.
            var buf = new StringBuilder();
            foreach (var rune in s.EnumerateRunes()) buf.Append(rune.IsBmp ? (char)rune.Value : '?');
            return new string(buf.ToString().Normalize(NormalizationForm.FormC).Select(c => char.IsControl(c) ? ' ' :
                Gid(c) == 0 ? '?' : c).ToArray());
        }
        public double Measure(string s, double size) => s.Sum(c => Width(c)) * size / 1000;
        public int Embed(Pdf pdf, HashSet<char> used)
        {
            var chars = used.OrderBy(x => x).ToArray();
            byte[] cidMap = new byte[(chars.Length == 0 ? 0 : chars[^1] + 1) * 2];
            foreach (char c in chars) BinaryPrimitives.WriteUInt16BigEndian(cidMap.AsSpan(c * 2, 2), Gid(c));
            int f = pdf.Stream(_font, "/Length1 " + _font.Length), map = pdf.Stream(cidMap);
            int descriptor = pdf.Add("<< /Type /FontDescriptor /FontName /" + Name +
                " /Flags 32 /FontBBox [-1000 -1000 3000 2000] /ItalicAngle 0 /Ascent 1069 /Descent -293 /CapHeight 714 /StemV " +
                (Name.EndsWith("Bold") ? "120" : "80") + $" /FontFile2 {f} 0 R >>");
            string widths = string.Join(" ", chars.Select(c => $"{(int)c} [{Width(c)}]"));
            int cid = pdf.Add($"<< /Type /Font /Subtype /CIDFontType2 /BaseFont /{Name} /CIDSystemInfo << /Registry (Adobe) /Ordering (Identity) /Supplement 0 >> /FontDescriptor {descriptor} 0 R /CIDToGIDMap {map} 0 R /DW 1000 /W [{widths}] >>");
            const string cmap = "/CIDInit /ProcSet findresource begin\n12 dict begin\nbegincmap\n/CIDSystemInfo << /Registry (Adobe) /Ordering (UCS) /Supplement 0 >> def\n/CMapName /Identity-UCS def\n/CMapType 2 def\n1 begincodespacerange\n<0000> <FFFF>\nendcodespacerange\n1 beginbfrange\n<0000> <FFFF> <0000>\nendbfrange\nendcmap\nCMapName currentdict /CMap defineresource pop\nend\nend";
            int unicode = pdf.Stream(Encoding.ASCII.GetBytes(cmap));
            return pdf.Add($"<< /Type /Font /Subtype /Type0 /BaseFont /{Name} /Encoding /Identity-H /DescendantFonts [{cid} 0 R] /ToUnicode {unicode} 0 R >>");
        }
    }

    private sealed partial class Layout
    {
        private const double W = 595.28, H = 841.89, Left = 42, Right = W - 42, Bottom = 55, Line = 14;
        private const double Column = 220;
        private readonly List<StringBuilder> _pages = [new()];
        private readonly HashSet<char> _reg = [], _bold = [];
        private double _y = H - 40;
        private readonly string _code;
        public Layout(string code) { _code = code; }
        private StringBuilder Page => _pages[^1];
        private void Ensure(double space)
        {
            if (_y - space < Bottom)
            {
                _pages.Add(new()); _y = H - 40;
                Text(Page, (_code.StartsWith("BBNH-") ? "BIÊN BẢN NĂM HỌC | " : "PHIẾU ĐỐI SOÁT (TIẾP THEO) | ") + _code, Left, _y - 11, 10, true);
                _y -= 24; Rule(_y); _y -= 9;
            }
        }
        public void Gap(double size) { Ensure(size); _y -= size; }
        private static List<string> Wrap(string text, double width, Font font, double size)
        {
            text = font.Clean(text);
            // Preserve every character of long transaction IDs; no truncation.
            var items = new List<string>(); var current = "";
            foreach (string word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (current.Length > 0 && font.Measure(current + " " + word, size) <= width)
                { current += " " + word; continue; }
                if (current.Length > 0) { items.Add(current); current = ""; }
                foreach (var c in word)
                {
                    if (current.Length > 0 && font.Measure(current + c, size) > width)
                    { items.Add(current); current = ""; }
                    current += c;
                }
            }
            if (current.Length > 0 || items.Count == 0) items.Add(current);
            return items;
        }
        private void Text(StringBuilder target, string value, double x, double y, double size, bool bold = false)
        {
            string clean = (bold ? Bold.Value : Regular.Value).Clean(value);
            var chars = bold ? _bold : _reg; foreach (char c in clean) chars.Add(c);
            target.Append($"BT /{(bold ? "F2" : "F1")} {N(size)} Tf 1 0 0 1 {N(x)} {N(y)} Tm <{Convert.ToHexString(Encoding.BigEndianUnicode.GetBytes(clean))}> Tj ET\n");
        }
        private void Rule(double y) => Page.Append($"0.72 G 0.5 w {N(Left)} {N(y)} m {N(Right)} {N(y)} l S 0 G\n");
        public void Center(string s, double size, bool bold = false)
        {
            Font f = bold ? Bold.Value : Regular.Value;
            foreach (string line in Wrap(s, Right - Left, f, size))
            {
                Ensure(size + 5); Text(Page, line, (W - f.Measure(line, size)) / 2, _y - size, size, bold);
                _y -= size + 5;
            }
        }
        public void Section(string name, double minSpace = 47)
        {
            Ensure(minSpace); _y -= 7;
            Page.Append($"0.93 g {N(Left)} {N(_y - 22)} {N(Right - Left)} 22 re f 0 g\n");
            Text(Page, name, Left + 7, _y - 15, 10, true); _y -= 22;
        }
        public void Row(string key, string value, bool amount = false)
        {
            const double size = 9.5;
            var labels = Wrap(key, Column - Left - 14, Regular.Value, size);
            var values = Wrap(value, Right - Column - 14, amount ? Bold.Value : Regular.Value, size);
            int count = Math.Max(labels.Count, values.Count);
            for (int i = 0; i < count; i++)
            {
                Ensure(Line + 5);
                if (i < labels.Count) Text(Page, labels[i], Left + 7, _y - 12, size);
                if (i < values.Count)
                {
                    var v = values[i];
                    Text(Page, v, amount ? Right - 7 - Bold.Value.Measure(v, size) : Column + 7, _y - 12, size, amount);
                }
                _y -= Line;
            }
            _y -= 4; Rule(_y);
        }
        public void Note(string note)
        {
            foreach (var line in Wrap(note, Right - Left - 14, Regular.Value, 8.5))
            { Ensure(13); Text(Page, line, Left + 7, _y - 10, 8.5); _y -= 12; }
            _y -= 3;
        }
        public void SignatureSpace()
        {
            Ensure(36);
            Text(Page, "Chữ ký người xác nhận (nếu cần bản giấy):", Left + 7, _y - 11, 9);
            Page.Append($"0.5 G 0.5 w {N(Column + 7)} {N(_y - 28)} m {N(Right - 7)} {N(_y - 28)} l S 0 G\n");
            _y -= 36;
        }
        public byte[] Finish(string code, DateTime date)
        {
            for (int i = 0; i < _pages.Count; i++)
            {
                var footer = _pages[i];
                footer.Append($"0.7 G 0.5 w {N(Left)} 43 m {N(Right)} 43 l S 0 G\n");
                Text(footer, $"Bản xuất: {Date(date)} | {code}", Left, 29, 8);
                Text(footer, $"Trang {i + 1}/{_pages.Count}", Right - 62, 29, 8);
            }
            var pdf = new Pdf();
            int catalog = pdf.Add(""), tree = pdf.Add("");
            int reg = Regular.Value.Embed(pdf, _reg), bold = Bold.Value.Embed(pdf, _bold);
            var extra = ImageResource(pdf);
            var pageIds = new List<int>();
            foreach (var page in _pages)
            {
                int stream = pdf.Stream(Encoding.ASCII.GetBytes(page.ToString()));
                pageIds.Add(pdf.Add($"<< /Type /Page /Parent {tree} 0 R /MediaBox [0 0 {N(W)} {N(H)}] /Resources << /Font << /F1 {reg} 0 R /F2 {bold} 0 R >> {extra} >> /Contents {stream} 0 R >>"));
            }
            pdf.Set(catalog, $"<< /Type /Catalog /Pages {tree} 0 R >>");
            pdf.Set(tree, $"<< /Type /Pages /Count {pageIds.Count} /Kids [{string.Join(" ", pageIds.Select(x => x + " 0 R"))}] >>");
            return pdf.Write(catalog);
        }
    }

    private sealed class Pdf
    {
        private readonly List<byte[]> _objects = [];
        public int Add(string value) { _objects.Add(Encoding.ASCII.GetBytes(value)); return _objects.Count; }
        public void Set(int id, string value) => _objects[id - 1] = Encoding.ASCII.GetBytes(value);
        public int Stream(byte[] bytes, string extra = "")
        {
            using var compressed = new MemoryStream();
            using (var zip = new ZLibStream(compressed, CompressionLevel.Optimal, true)) zip.Write(bytes);
            using var obj = new MemoryStream();
            obj.Write(Encoding.ASCII.GetBytes($"<< /Length {compressed.Length} /Filter /FlateDecode {extra} >>\nstream\n"));
            compressed.Position = 0; compressed.CopyTo(obj); obj.Write(Encoding.ASCII.GetBytes("\nendstream"));
            _objects.Add(obj.ToArray()); return _objects.Count;
        }
        public byte[] Write(int root)
        {
            using var m = new MemoryStream();
            void Put(string s) => m.Write(Encoding.ASCII.GetBytes(s));
            Put("%PDF-1.7\n"); m.Write(new byte[] { 37, 226, 227, 207, 211, 10 });
            var offsets = new List<long> { 0 };
            for (int i = 0; i < _objects.Count; i++)
            {
                offsets.Add(m.Position); Put($"{i + 1} 0 obj\n"); m.Write(_objects[i]); Put("\nendobj\n");
            }
            long xref = m.Position;
            Put($"xref\n0 {offsets.Count}\n0000000000 65535 f \n");
            foreach (var p in offsets.Skip(1)) Put(p.ToString("D10", CultureInfo.InvariantCulture) + " 00000 n \n");
            Put($"trailer\n<< /Size {offsets.Count} /Root {root} 0 R >>\nstartxref\n{xref}\n%%EOF\n");
            return m.ToArray();
        }
    }
}
