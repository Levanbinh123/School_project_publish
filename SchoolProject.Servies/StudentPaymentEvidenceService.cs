using Microsoft.EntityFrameworkCore;
using SchoolProject.Models;
using SchoolProject.Repositories;
using SchoolProject.Utilities;
using SchoolProject.ViewModels;

namespace SchoolProject.Servies;

public sealed class StudentPaymentEvidenceService(IUnitOfWork uow, IAuditService audit)
{
    // Only metadata is materialized for normal fee lists. No attachment bytes in JSON.
    public static async Task AddMetadataAsync(IUnitOfWork uow, List<Fee> fees, List<FeeViewModel> views, bool student)
    {
        var ids = fees.Select(f => f.Id).ToArray();
        if (ids.Length == 0) return;
        var metadata = await uow.GenericRepository<StudentPaymentEvidence>().Query()
            .Where(e => ids.Contains(e.FeeId))
            .Select(e => new { e.FeeId, File = new StudentPaymentEvidenceViewModel(e.FileName, e.ContentType, e.SizeBytes, e.UploadedAt) })
            .ToListAsync();
        var byId = metadata.ToDictionary(e => e.FeeId, e => e.File);
        var attempts = new HashSet<int>();
        if (student)
        {
            var unpaidIds = fees.Where(f => f.Status is "Unpaid" or "Pending" or "Overdue").Select(f => f.Id).ToArray();
            if (unpaidIds.Length > 0)
            {
                var studentId = fees[0].StudentId;
                attempts.UnionWith(await uow.GenericRepository<SePayPayment>().Query().Where(p => unpaidIds.Contains(p.FeeId) && p.StudentId == studentId)
                    .Select(p => p.FeeId).Distinct().ToListAsync());
                attempts.UnionWith(await uow.GenericRepository<VnPayPayment>().Query().Where(p => unpaidIds.Contains(p.FeeId) && p.StudentId == studentId)
                    .Select(p => p.FeeId).Distinct().ToListAsync());
            }
        }
        var feesById = fees.ToDictionary(f => f.Id);
        foreach (var view in views)
        {
            view.StudentEvidence = byId.GetValueOrDefault(view.Id);
            var f = feesById[view.Id];
            view.CanUploadStudentEvidence = student && StudentEvidencePolicy.CanUpload(f, attempts.Contains(f.Id));
        }
    }

    private Task<int> OwnerId(string userId) => uow.GenericRepository<Student>().Query()
        .Where(s => s.KeyId == userId && !s.IsDeleted).Select(s => s.Id).FirstOrDefaultAsync();

    public async Task<StudentPaymentEvidenceViewModel> UploadAsync(string userId, int feeId, string fileName, byte[] bytes)
    {
        var file = SettlementEvidencePolicy.Check(fileName, bytes);
        if (file == null) throw new FeeOperationException("Chọn ảnh PNG, JPG hoặc PDF hợp lệ, tối đa 2 MB.");
        var studentId = await OwnerId(userId);
        if (studentId <= 0) throw new UnauthorizedAccessException();
        // The same Fee row lock as payment IPN/settlement protects eligibility and replacement.
        await using var tx = await uow.BeginTransactionAsync();
        await uow.LockFeeAsync(feeId);
        var fee = await uow.GenericRepository<Fee>().GetByIdAsync(f => f.Id == feeId && f.StudentId == studentId);
        if (fee == null) throw new KeyNotFoundException("Không tìm thấy khoản học phí.");
        var attempt = await uow.GenericRepository<SePayPayment>().ExistsAsync(p => p.FeeId == feeId && p.StudentId == studentId) ||
            await uow.GenericRepository<VnPayPayment>().ExistsAsync(p => p.FeeId == feeId && p.StudentId == studentId);
        if (!StudentEvidencePolicy.CanUpload(fee, attempt))
            throw new FeeOperationException("Chỉ nộp minh chứng cho khoản đã thu hoặc có lần thanh toán trực tuyến, chưa đối soát/hủy/hoàn.");
        var repo = uow.GenericRepository<StudentPaymentEvidence>();
        var existing = await repo.GetByIdAsync(e => e.FeeId == feeId, disabledTracking: false);
        var row = existing ?? new StudentPaymentEvidence { FeeId = feeId };
        row.FileName = file.FileName;
        row.ContentType = file.ContentType;
        row.SizeBytes = bytes.Length;
        row.Data = bytes;
        row.UploadedAt = DateTime.Now;
        row.UploadedByUserId = userId;
        if (existing == null) repo.Add(row);
        audit.Record($"Sinh viên {(existing == null ? "nộp" : "thay")} minh chứng thanh toán: fee={feeId}; file={row.FileName}; bytes={row.SizeBytes}.");
        // No modification to Fee, payment status, balance or receipt.
        await uow.SaveAsync();
        await tx.CommitAsync();
        return new StudentPaymentEvidenceViewModel(row.FileName, row.ContentType, row.SizeBytes, row.UploadedAt);
    }

    public async Task<StudentPaymentEvidence?> DownloadForStudentAsync(string userId, int feeId)
    {
        var studentId = await OwnerId(userId);
        if (studentId <= 0) throw new UnauthorizedAccessException();
        if (!await uow.GenericRepository<Fee>().ExistsAsync(f => f.Id == feeId && f.StudentId == studentId))
            return null;
        return await DownloadForAdminAsync(feeId);
    }

    public Task<StudentPaymentEvidence?> DownloadForAdminAsync(int feeId) =>
        uow.GenericRepository<StudentPaymentEvidence>().Query().SingleOrDefaultAsync(e => e.FeeId == feeId);
}
