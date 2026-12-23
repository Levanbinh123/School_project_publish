using Microsoft.EntityFrameworkCore;
using SchoolProject.Models;
using SchoolProject.Repositories;
using SchoolProject.Servies.Academiyear;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace SchoolProject.Web.Reports;

public sealed record MinuteLine(string Label, string Value);
public sealed record YearPreview(List<MinuteLine> Rows, string Token);
public sealed class YearMinutesService(ApplicationDbContext db, IConfiguration config) : IYearMinutes
{
    public Task LockAsync(int id) => db.Database.ExecuteSqlInterpolatedAsync(
        $"SELECT Id FROM AcademicYears WHERE Id={id} FOR UPDATE");

    public async Task<YearPreview> Preview(AcademicYear year, string actor)
    {
        var user = await db.Users.AsNoTracking().SingleAsync(u => u.Id == actor);
        var sessions = await db.YearlySessions.AsNoTracking().Where(s => s.AcademicYearId == year.Id)
            .OrderBy(s => s.SemesterNumber).ThenBy(s => s.Id)
            .Select(s => new { s.Id, s.Name, s.IsPromoted }).ToListAsync();
        var ids = sessions.Select(s => s.Id).ToArray();
        var classes = await db.Set<ClassSession>().Where(c => ids.Contains(c.SessionId))
            .Select(c => c.Status).ToListAsync();
        var records = await db.Set<Enroll>().Where(e => ids.Contains(e.SessionId) &&
            (e.Status == EnrollStatus.Completed || e.Status == EnrollStatus.Failed ||
             e.Status == EnrollStatus.Approved))
            .Select(e => new {e.StudentId, e.Status, e.Student!.MajorId,
                Major = e.Student!.Major.Name, e.Student!.Major.FacultyId}).ToListAsync();
        var faculties = await db.Set<Faculty>().ToDictionaryAsync(f => f.Id, f => f.Name);
        var fees = await db.Set<Fee>().Where(f => ids.Contains(f.SessionId))
            .Select(f => new { f.Status, f.FundsStatus, f.TotalAmount }).ToListAsync();
        var rows = new List<MinuteLine>();
        void Add(string key, string value = "") => rows.Add(new(key, value));
        string Money(decimal amount) => amount.ToString("N0", CultureInfo.GetCultureInfo("vi-VN")) + " VNĐ";
        Add("Đơn vị", config["Reports:InstitutionName"] ?? "Hệ thống quản lý đào tạo");
        Add("Năm học", $"{year.StartDate:yyyy} - {year.EndDate:yyyy} ({year.StartDate:dd/MM/yyyy} - {year.EndDate:dd/MM/yyyy})");
        Add("I. Quy mô đào tạo");
        Add("Học kỳ", sessions.Count.ToString());
        Add("Lớp học phần", $"{classes.Count} lớp, trong đó {classes.Count(c => c == ClassSessionStatus.Cancelled)} lớp đã hủy");
        Add("Sinh viên", $"{records.Select(e => e.StudentId).Distinct().Count()} sinh viên có lượt học được duyệt, đạt hoặc không đạt");
        Add("II. Kết quả theo khoa và ngành");
        foreach (var g in records.GroupBy(e => new {e.FacultyId, e.MajorId, e.Major})
            .OrderBy(g => g.Key.FacultyId).ThenBy(g => g.Key.MajorId))
        {
            var faculty = faculties.GetValueOrDefault(g.Key.FacultyId ?? -1, "Chưa phân khoa");
            Add($"{faculty} / {g.Key.Major}", $"{g.Select(e => e.StudentId).Distinct().Count()} SV | Lượt học đạt: {g.Count(e => e.Status == EnrollStatus.Completed)}, không đạt: {g.Count(e => e.Status == EnrollStatus.Failed)}, đang duyệt học: {g.Count(e => e.Status == EnrollStatus.Approved)}");
        }
        if (records.Count == 0) Add("Kết quả", "Không có lượt học phù hợp");
        Add("III. Xét trình độ theo học kỳ");
        foreach (var s in sessions)
        {
            var prefix = $"StudyLevel:Session={s.Id};";
            var logs = await db.AuditLogs.Where(a => a.Action.StartsWith(prefix))
                .OrderBy(a => a.Id).Select(a => a.Action).ToListAsync();
            int Count(string log, string field) => int.TryParse(log.Split(';')
                .FirstOrDefault(v => v.StartsWith(field + "="))?.Split('=').Last(), out var n) ? n : 0;
            Add(s.Name, (s.IsPromoted ? "Đã xét" : "Chưa hoàn tất") +
                (logs.Count == 0 ? " | Không có nhật ký chi tiết" :
                $" | {logs.Sum(l => Count(l,"Up"))} lượt tăng, {logs.Sum(l => Count(l,"Down"))} lượt giảm. Đợt ghi nhận cuối: {Count(logs[^1],"Review")} hồ sơ cần rà soát."));
        }
        Add("IV. Học phí tại thời điểm lập");
        Add("Đã thu, trừ khoản hoàn và chờ hoàn", Money(fees.Where(f => f.Status == "Paid" &&
            f.FundsStatus is not ("Refunded" or "RefundPending")).Sum(f => f.TotalAmount)));
        Add("Chưa thu", Money(fees.Where(f => f.Status is "Unpaid" or "Pending" or "Overdue").Sum(f => f.TotalAmount)));
        Add("Chờ hoàn", Money(fees.Where(f => f.FundsStatus == "RefundPending").Sum(f => f.TotalAmount)));
        Add("Đã hoàn", Money(fees.Where(f => f.FundsStatus == "Refunded").Sum(f => f.TotalAmount)));
        Add("V. Xác nhận của quản trị viên");
        Add("Người ký", $"{user.FullName} ({user.UserName})");
        Add("Mã tài khoản", actor);
        return new(rows, Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new {year.Id, rows}))));
    }

    public async Task ArchiveAsync(AcademicYear year, byte[] signature, string? previewToken)
    {
        var preview = await Preview(year, year.ClosedByUserId!);
        if (preview.Token != previewToken)
            throw new InvalidOperationException("Dữ liệu đã thay đổi hoặc thiếu bản xem trước. Vui lòng mở lại biên bản.");
        var bytes = SettlementStatementPdf.YearReport(year, preview.Rows, signature);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO AcademicYearMinutes (YearId, PdfData) VALUES ({year.Id}, {bytes})");
    }
}
