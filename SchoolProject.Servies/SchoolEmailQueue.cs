using System.Globalization;
using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using SchoolProject.Models;
using SchoolProject.Repositories;

namespace SchoolProject.Servies;

public sealed class SchoolEmailQueue(IUnitOfWork uow)
{
    public const string ClassCancelled = "ClassCancelled";
    public const string RefundConfirmed = "RefundConfirmed";

    public static bool IsValidEmail(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= 254 &&
        MailAddress.TryCreate(value, out var address) &&
        string.Equals(address.Address, value, StringComparison.OrdinalIgnoreCase);

    public static bool IsRefundPendingAfterCancellation(Fee fee) =>
        fee.FundsStatus != "Refunded" &&
        (fee.Status == "Paid" || fee.FundsStatus is "Held" or "TransferPending" or "Transferred" or "RefundPending");

    public static string Money(decimal amount) =>
        amount.ToString("N0", CultureInfo.GetCultureInfo("vi-VN")) + " VNĐ";

    private async Task<SchoolEmailNotification> ForRecipient(
        string role, int id, string eventKey, string eventType, string subject, string body,
        int? classId = null, int? feeId = null)
    {
        // Use the account's registered email; never accept recipient addresses from the client.
        string? key;
        string name;
        if (role == "Student")
        {
            var student = await uow.GenericRepository<Student>().Query()
                .Where(x => x.Id == id).Select(x => new { x.KeyId, x.FirstName, x.LastName }).SingleOrDefaultAsync();
            key = student?.KeyId;
            name = student == null ? $"Sinh viên #{id}" : $"{student.LastName} {student.FirstName}".Trim();
        }
        else
        {
            var teacher = await uow.GenericRepository<Teacher>().Query()
                .Where(x => x.Id == id).Select(x => new { x.KeyId, x.FirstName, x.LastName }).SingleOrDefaultAsync();
            key = teacher?.KeyId;
            name = teacher == null ? $"Giảng viên #{id}" : $"{teacher.LastName} {teacher.FirstName}".Trim();
        }

        if (string.IsNullOrWhiteSpace(name)) name = $"{role} #{id}";
        if (name.Length > 256) name = name[..256];
        var email = string.IsNullOrWhiteSpace(key) ? null :
            await uow.GenericRepository<ApplicationUser>().Query().Where(x => x.Id == key)
                .Select(x => x.Email).SingleOrDefaultAsync();
        email = email?.Trim();
        var valid = IsValidEmail(email);
        var notification = new SchoolEmailNotification
        {
            EventKey = eventKey, EventType = eventType, ClassSessionId = classId, FeeId = feeId,
            RecipientKind = role, RecipientId = id, RecipientUserId = key,
            RecipientName = name, RecipientEmail = valid ? email : null,
            Subject = subject, Body = $"Kính gửi {name},\n\n{body}\n\nTrân trọng,\nBộ phận quản lý đào tạo.",
            Status = valid ? "Pending" : "MissingEmail",
            Error = valid ? null : "Tài khoản chưa có địa chỉ email hợp lệ."
        };
        uow.GenericRepository<SchoolEmailNotification>().Add(notification);
        return notification;
    }

    // Called inside the same transaction as class cancellation, AFTER fee states have changed.
    public async Task<List<SchoolEmailNotification>> QueueCancellationAsync(
        ClassSession cls, IEnumerable<int> studentIds, IReadOnlyList<Fee> fees, string reason)
    {
        var result = new List<SchoolEmailNotification>();
        var subject = cls.Subject?.Name ?? $"Môn #{cls.SubjectId}";
        var common = $"Lớp học phần #{cls.Id} – {subject}\nPhòng: {cls.Class?.Name}\n" +
            $"Học kỳ: {cls.Session?.Name}\nLý do hủy: {reason}\n" +
            $"Thời điểm hủy: {DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)):dd/MM/yyyy HH:mm} (UTC+7)\n\n";
        foreach (var studentId in studentIds.Distinct())
        {
            var studentFees = fees.Where(x => x.StudentId == studentId).ToList();
            var pending = studentFees.Where(x => x.FundsStatus == "RefundPending").Sum(x => x.TotalAmount);
            var payment = studentFees.Any(x => x.FundsStatus == "RefundPending")
                ? $"Học phí dự kiến chờ hoàn tại thời điểm hủy lớp: {Money(pending)}. Hệ thống không tự chuyển tiền."
                : studentFees.Any(x => x.FundsStatus == "Refunded")
                    ? "Học phí liên quan đã được ghi nhận hoàn tiền."
                    : "Bạn không cần thanh toán học phí cho lớp đã hủy.";
            result.Add(await ForRecipient("Student", studentId, $"class-cancel:{cls.Id}:student:{studentId}",
                ClassCancelled, $"Thông báo hủy lớp học phần #{cls.Id}",
                common + payment + "\nVui lòng đăng nhập hệ thống để kiểm tra đăng ký và học phí.",
                cls.Id, studentFees.FirstOrDefault()?.Id));
        }
        if (cls.HomeroomTeacherId is int teacherId)
            result.Add(await ForRecipient("Teacher", teacherId, $"class-cancel:{cls.Id}:teacher:{teacherId}",
                ClassCancelled, $"Thông báo hủy lớp học phần #{cls.Id}",
                common + "Lớp học phần đã hủy; vui lòng kiểm tra lại lịch giảng dạy trên hệ thống.", cls.Id));
        return result;
    }

    // Only called after an admin has recorded an externally completed refund.
    public async Task QueueRefundAsync(Fee fee, string provider, int paymentId, decimal amount, string reference)
    {
        var subject = await uow.GenericRepository<Subject>().Query().Where(x => x.Id == fee.SubjectId)
            .Select(x => x.Name).SingleOrDefaultAsync() ?? $"Môn #{fee.SubjectId}";
        var content = $"Nhà trường đã ghi nhận giao dịch hoàn tiền học phí.\n" +
            $"Môn học: {subject}\nMã học phí: #{fee.Id}\nSố tiền đã hoàn: {Money(amount)}\n" +
            $"Phương thức: {provider.ToUpperInvariant()}\nMã chứng từ hoàn tiền: {reference}\n" +
            $"Thời điểm ghi nhận: {DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)):dd/MM/yyyy HH:mm} (UTC+7)\n" +
            "Vui lòng đối chiếu khoản tiền thực nhận và liên hệ nhà trường nếu có sai lệch. " +
            "Email này xác nhận việc ghi nhận giao dịch trên hệ thống, không thay thế chứng từ ngân hàng.";
        await ForRecipient("Student", fee.StudentId, $"refund:{provider}:{fee.Id}:{paymentId}",
            RefundConfirmed, $"Xác nhận ghi nhận hoàn tiền học phí #{fee.Id}", content, feeId: fee.Id);
    }
}
