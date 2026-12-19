using System.Data;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SchoolProject.Models;
using SchoolProject.Repositories;
using SchoolProject.Utilities;

namespace SchoolProject.Web.Area.Admin.Controller;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/admin/study-levels")]
public sealed class StudyLevelController(ApplicationDbContext db) : ControllerBase
{
    public sealed record LevelRow(int StudentId, string Name, int? FacultyId, string FacultyName,
        int MajorId, string MajorName, int? CurriculumId, string CurriculumVersion,
        int CurrentLevel, int? ProposedLevel, int Credits, int RequiredCredits, int Duration,
        int Status, string Result, string Reason);
    public sealed record ConfirmRequest(string PreviewToken, bool ConfirmAll);
    private sealed record Batch(Session Session, List<LevelRow> Rows, string Token);
    private static object Summary(IEnumerable<LevelRow> rows)
    {
        var list = rows.ToList();
        return new
        {
            total = list.Count,
            up = list.Count(x => x.Result == "up"),
            down = list.Count(x => x.Result == "down"),
            same = list.Count(x => x.Result == "same"),
            excluded = list.Count(x => x.Result == "excluded"),
            review = list.Count(x => x.Result == "review")
        };
    }

    private async Task<Batch> Build(int sessionId, CancellationToken ct)
    {
        var session = await db.YearlySessions.AsNoTracking().SingleOrDefaultAsync(s => s.Id == sessionId, ct)
            ?? throw new KeyNotFoundException("Không tìm thấy học kỳ.");
        if (session.Status != SessionStatus.Completed)
            throw new InvalidOperationException("Chỉ xét trình độ sau khi học kỳ đã kết thúc.");
        if (await db.YearlySessions.AnyAsync(s => s.Id != sessionId && (s.End > session.End || (s.End == session.End && s.Id > sessionId)) &&
            s.Status == SessionStatus.Completed, ct))
            throw new InvalidOperationException("Chỉ xét học kỳ hoàn thành mới nhất để tránh ghi đè trình độ mới.");
        var cutoff = session.End.Date.AddDays(1);
        // Fixed number of queries; no per-student database requests.
        var students = await db.Students.AsNoTracking()
            .Where(s => !s.IsDeleted && s.DateOfJoin < cutoff)
            .Select(s => new {
                s.Id,
                s.FirstName,
                s.LastName,
                s.MajorId,
                s.CurriculumId,
                s.YearLevel,
                s.Status,
                s.Major.FacultyId,
                MajorName = s.Major.Name,
                s.Major.RequiredCredits,
                s.Major.StudyDurationYears
            })
            .OrderBy(s => s.Id).ToListAsync(ct);
        var faculties = await db.Faculties.AsNoTracking().ToDictionaryAsync(f => f.Id, f => f.Name, ct);
        var curricula = await db.Set<Curriculum>().AsNoTracking().Include(c => c.Subjects).ToListAsync(ct);
        var versions = curricula.ToDictionary(c => c.Id);
        var legacy = (await db.MajorSubjects.AsNoTracking()
            .Select(m => new { m.MajorId, m.SubjectId, m.Subject.Credits }).ToListAsync(ct))
            .GroupBy(m => m.MajorId).ToDictionary(g => g.Key, g => g.ToDictionary(m => m.SubjectId, m => m.Credits));

        var attempts = await db.Enrolls.AsNoTracking()
            .Where(e => !e.Student!.IsDeleted && e.Student.DateOfJoin < cutoff &&
                e.Session!.End < cutoff &&
                (e.Status == EnrollStatus.Approved || e.Status == EnrollStatus.Completed || e.Status == EnrollStatus.Failed || e.Status == EnrollStatus.Registered))
            .Select(e => new {
                e.StudentId,
                e.SubjectId,
                e.Status,
                SessionStatus = e.Session!.Status,
                Finalized = e.StudentScores.Any(s => s.IsFinalized),
                Passed = e.StudentScores.Any(s => s.IsFinalized && s.GPA >= 1.0)
            })
            .ToListAsync(ct);
        var byStudent = attempts.ToLookup(e => e.StudentId);
        var pending = await (from request in db.GradeCorrectionRequests.AsNoTracking()
                             join score in db.StudentScores on request.StudentScoreId equals score.Id
                             join enroll in db.Enrolls on score.EnrollId equals enroll.Id
                             where request.Status == "Pending" && enroll.Session!.End < cutoff
                             select enroll.StudentId).Distinct().ToListAsync(ct);
        var pendingSet = pending.ToHashSet();
        var catalog = curricula.ToDictionary(c => c.Id, c => c.Subjects.ToDictionary(s => s.SubjectId, s => s.Credits));

        var rows = new List<LevelRow>(students.Count);
        foreach (var student in students)
        {
            var version = student.CurriculumId is int id ? versions.GetValueOrDefault(id) : null;
            var required = version?.RequiredCredits ?? student.RequiredCredits;
            var duration = student.StudyDurationYears;
            var subjects = version != null ? catalog[version.Id] : legacy.GetValueOrDefault(student.MajorId);
            var records = byStudent[student.Id].ToList();
            var credits = subjects == null ? 0 : StudyLevelCalculator.AccumulatedCredits(records
                .Where(e => e.SessionStatus == SessionStatus.Completed && e.Status == EnrollStatus.Completed && e.Passed)
                .Select(e => e.SubjectId), subjects);
            string result, reason;
            int? proposed = null;
            if (student.Status != StudentStatus.Studying && (int)student.Status != 0)
            {
                result = "excluded"; reason = "Không trong trạng thái đang học (" + student.Status + ").";
            }
            else if (required <= 0 || duration <= 0 || subjects == null || subjects.Count == 0 ||
                subjects.Values.Any(c => c <= 0) || subjects.Values.Sum(c => (long)c) < required ||
                (student.CurriculumId != null && (version == null || version.MajorId != student.MajorId || !version.IsPublished)))
            {
                result = "review"; reason = "Thiếu hoặc sai cấu hình chương trình đào tạo.";
            }
            else if (pendingSet.Contains(student.Id) || records.Any(e => e.SessionStatus != SessionStatus.Completed ||
                !e.Finalized || e.Status == EnrollStatus.Approved || e.Status == EnrollStatus.Registered ||
                (e.Status == EnrollStatus.Completed && !e.Passed) || (e.Status == EnrollStatus.Failed && e.Passed)))
            {
                result = "review"; reason = "Còn học phần chưa hoàn tất, điểm chưa chốt hoặc đang điều chỉnh.";
            }
            else if (student.YearLevel < 1 || student.YearLevel > duration ||
                (records.Count == 0 && student.YearLevel > 1) ||
                records.Any(e => e.Status == EnrollStatus.Completed && e.Passed && !subjects.ContainsKey(e.SubjectId)))
            {
                result = "review"; reason = "Kiểm tra năm hiện tại, lịch sử học tập hoặc môn ngoài chương trình.";
            }
            else
            {
                proposed = StudyLevelCalculator.Calculate(credits, required, duration);
                result = proposed > student.YearLevel ? "up" : proposed < student.YearLevel ? "down" : "same";
                reason = "Theo tín chỉ tích lũy.";
            }
            rows.Add(new LevelRow(student.Id, (student.FirstName + " " + student.LastName).Trim(),
                student.FacultyId, student.FacultyId is int facultyId ? faculties.GetValueOrDefault(facultyId, "Chưa phân khoa") : "Chưa phân khoa",
                student.MajorId, student.MajorName, student.CurriculumId, version?.Version ?? "Chương trình ngành",
                student.YearLevel, proposed, credits, required, duration, (int)student.Status, result, reason));
        }
        // Token covers every row, not only the visible page/filter. Recompute under transaction on confirm.
        var token = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
            new { session.Id, session.End, session.IsPromoted, session.PromotedAt, rows })));
        return new Batch(session, rows, token);
    }

    private static IEnumerable<LevelRow> Filter(IEnumerable<LevelRow> rows, int? facultyId, int? majorId, string? result, string? search)
    {
        if (facultyId.HasValue) rows = rows.Where(r => (r.FacultyId ?? 0) == facultyId);
        if (majorId.HasValue) rows = rows.Where(r => r.MajorId == majorId);
        if (!string.IsNullOrWhiteSpace(result)) rows = rows.Where(r => r.Result == result);
        if (!string.IsNullOrWhiteSpace(search))
        {
            search = search.Trim();
            rows = rows.Where(r => r.Name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                r.StudentId.ToString().Contains(search, StringComparison.Ordinal));
        }
        return rows;
    }

    [HttpGet("{sessionId:int}/preview")]
    public async Task<IActionResult> Preview(int sessionId, [FromQuery] int? facultyId,
        [FromQuery] int? majorId, [FromQuery] string? result, [FromQuery] string? search,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 25, [FromQuery] bool exportAll = false, CancellationToken ct = default)
    {
        if (page < 1 || pageSize < 1 || pageSize > 100 || (search?.Length ?? 0) > 100)
            return BadRequest(new { message = "Tham số phân trang hoặc tìm kiếm không hợp lệ." });
        try
        {
            var batch = await Build(sessionId, ct);
            var filtered = Filter(batch.Rows, facultyId, majorId, result, search).ToList();
            if (exportAll && filtered.Count > 30000) return BadRequest(new { message = "Hãy lọc theo khoa/ngành để xuất tối đa 30.000 sinh viên." });
            var pages = Math.Max(1, (filtered.Count + pageSize - 1) / pageSize);
            page = Math.Min(page, pages);
            return Ok(new
            {
                sessionId,
                previewToken = batch.Token,
                batch.Session.IsPromoted,
                batch.Session.PromotedAt,
                summary = Summary(batch.Rows),
                filteredSummary = Summary(filtered),
                faculties = batch.Rows.GroupBy(r => new { r.FacultyId, r.FacultyName }).OrderBy(g => g.Key.FacultyName)
                    .Select(g => new { facultyId = g.Key.FacultyId ?? 0, name = g.Key.FacultyName, summary = Summary(g) }),
                majors = batch.Rows.GroupBy(r => new { r.MajorId, r.MajorName, r.FacultyId, r.FacultyName }).OrderBy(g => g.Key.MajorName)
                    .Select(g => new { majorId = g.Key.MajorId, name = g.Key.MajorName, facultyId = g.Key.FacultyId ?? 0, g.Key.FacultyName, summary = Summary(g) }),
                page,
                pageSize,
                total = filtered.Count,
                pages,
                rows = exportAll ? filtered.AsEnumerable() : filtered.Skip((page - 1) * pageSize).Take(pageSize)
            });
        }
        catch (KeyNotFoundException e) { return NotFound(new { message = e.Message }); }
        catch (InvalidOperationException e) { return BadRequest(new { message = e.Message }); }
    }

    [HttpPost("{sessionId:int}/confirm")]
    public async Task<IActionResult> Confirm(int sessionId, ConfirmRequest request, CancellationToken ct)
    {
        if (!request.ConfirmAll || string.IsNullOrWhiteSpace(request.PreviewToken))
            return BadRequest(new { message = "Cần xem trước và xác nhận toàn bộ danh sách hợp lệ." });
        var actor = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(actor)) return Unauthorized();
        // TiDB supports ReadCommitted in pessimistic transactions, not Serializable.
        // Lock the semester row before rebuilding the preview. Concurrent confirmations
        // for this semester must wait, then see the latest committed state/token.
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        try
        {
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT `Id` FROM `YearlySessions` WHERE `Id` = {sessionId} FOR UPDATE", ct);
            var batch = await Build(sessionId, ct);
            if (batch.Token != request.PreviewToken)
                return Conflict(new { message = "Dữ liệu đã thay đổi. Tải lại danh sách trước khi xác nhận." });
            var changes = batch.Rows.Where(r => r.Result is "up" or "down").ToDictionary(r => r.StudentId);
            if (changes.Count > 0)
            {
                foreach (var group in changes.Values.GroupBy(r => new { r.CurrentLevel, Proposed = r.ProposedLevel!.Value }))
                {
                    var ids = group.Select(r => r.StudentId).ToArray();
                    // Limit IN-list size and update only YearLevel.
                    foreach (var chunk in ids.Chunk(500))
                    {
                        var level = group.Key.Proposed;
                        var oldLevel = group.Key.CurrentLevel;
                        var count = await db.Students.Where(s => chunk.Contains(s.Id) && !s.IsDeleted &&
                            s.YearLevel == oldLevel &&
                            (s.Status == StudentStatus.Studying || (int)s.Status == 0))
                            .ExecuteUpdateAsync(set => set.SetProperty(s => s.YearLevel, level), ct);
                        if (count != chunk.Length) throw new InvalidOperationException("Danh sách sinh viên đã thay đổi.");
                    }
                }
            }
            var review = batch.Rows.Count(r => r.Result == "review");
            var session = await db.YearlySessions.SingleAsync(s => s.Id == sessionId, ct);
            // Leave unfinished batches open for correction. Rechecking is safe and does not increment levels twice.
            if (review == 0 && !session.IsPromoted)
            {
                session.IsPromoted = true;
                session.PromotedAt = DateTime.UtcNow;
            }
            else if (review > 0 && session.IsPromoted)
            {
                session.IsPromoted = false;
                session.PromotedAt = null;
            }
            if (changes.Count > 0 || session.IsPromoted != batch.Session.IsPromoted)
                db.AuditLogs.Add(new AuditLog
                {
                    UserId = actor,
                    CreatedAt = DateTime.UtcNow,
                    Action = $"StudyLevel:Session={sessionId};Up={changes.Values.Count(r => r.Result == "up")};Down={changes.Values.Count(r => r.Result == "down")};Review={review};Total={batch.Rows.Count}"
                });
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Ok(new
            {
                updated = changes.Count,
                review,
                session.IsPromoted,
                session.PromotedAt,
                message = $"Đã cập nhật {changes.Count} sinh viên; {review} trường hợp cần kiểm tra."
            });
        }
        catch (KeyNotFoundException e) { return NotFound(new { message = e.Message }); }
        catch (InvalidOperationException e) { return Conflict(new { message = e.Message }); }
    }
}
