using SchoolProject.Models;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace SchoolProject.Web.Reports;

public static partial class SettlementStatementPdf
{
    public static byte[] YearReport(AcademicYear year, List<MinuteLine> rows, byte[] png)
    {
        var local = year.ClosedAt!.Value.AddHours(7);
        var code = $"BBNH-{year.Id}-{local:yyyyMMdd}";
        var layout = new Layout(code);
        layout.Center("BIÊN BẢN TỔNG KẾT NĂM HỌC", 16, true);
        layout.Center($"{code}  |  Ngày lập {local:dd/MM/yyyy}", 10);
        layout.Gap(8);
        foreach (var row in rows)
            if (row.Value == "") layout.Section(row.Label);
            else layout.Row(row.Label, row.Value);
        layout.Row("Ký lúc (giờ Việt Nam)", local.ToString("dd/MM/yyyy HH:mm:ss"));
        layout.Note(year.CloseConfirmation!);
        layout.PlaceSignature(png);
        return layout.Finish(code, local);
    }

    private sealed partial class Layout
    {
        private byte[]? _rgb;
        private int _width, _height;
        public void PlaceSignature(byte[] png)
        {
            try
            {
                var info = Image.Identify(png);
                if ((long)info.Width * info.Height > 8000000 || info.Width > 6000 || info.Height > 6000)
                    throw new InvalidOperationException("Ảnh quá lớn. Giới hạn 8 triệu điểm ảnh và 6000 px mỗi chiều.");
                using var image = Image.Load<Rgba32>(new SixLabors.ImageSharp.Formats.DecoderOptions { MaxFrames = 1 }, png);
                double scale = Math.Min(1d, Math.Min(600d / image.Width, 240d / image.Height));
                _width = Math.Max(1, (int)(image.Width * scale));
                _height = Math.Max(1, (int)(image.Height * scale));
                image.Mutate(i => i.Resize(_width, _height));
                _rgb = new byte[3 * _width * _height];
                int k = 0;
                for (int y = 0; y < _height; ++y)
                for (int x = 0; x < _width; ++x)
                {
                    var p = image[x,y];
                    _rgb[k++] = (byte)(255 - (255-p.R)*p.A/255);
                    _rgb[k++] = (byte)(255 - (255-p.G)*p.A/255);
                    _rgb[k++] = (byte)(255 - (255-p.B)*p.A/255);
                }
                if (!_rgb.Any(v => v < 230)) throw new InvalidOperationException("Ảnh chữ ký trống hoặc quá mờ.");
            }
            catch (Exception ex) when (ex is UnknownImageFormatException or InvalidImageContentException or NotSupportedException or ArgumentException)
            {
                throw new InvalidOperationException("Không đọc được ảnh chữ ký PNG.", ex);
            }
            Ensure(116);
            Center("Chữ ký xác nhận nội bộ", 10, true);
            var ratio = Math.Min(195d/_width, 76d/_height);
            var w = _width*ratio;
            var h = _height*ratio;
            Page.Append($"q {N(w)} 0 0 {N(h)} {N((W-w)/2)} {N(_y-h-5)} cm /Sig Do Q\n");
            Gap(h+10);
            Center("Xác nhận bằng tài khoản Admin và ảnh chữ ký", 8);
        }

        private string ImageResource(Pdf pdf)
        {
            if (_rgb == null) return "";
            int id = pdf.Stream(_rgb, $"/Type /XObject /Subtype /Image /Width {_width} /Height {_height} /ColorSpace /DeviceRGB /BitsPerComponent 8");
            return $"/XObject << /Sig {id} 0 R >>";
        }
    }
}
