using Microsoft.EntityFrameworkCore;
using SchoolProject.Models;
using SchoolProject.Repositories;
using SchoolProject.ViewModels;

namespace SchoolProject.Servies;

public static class FeeOperationAudit
{
    public const string Collection = "CashCollection";
    public const string Settlement = "Settlement";
    public const string RefundRequested = "RefundRequested";
    public const string DueDateUpdate = "DueDateUpdate";
    public const string RefundCash = "RefundCash";
    public const string RefundSePay = "RefundSePay";
    public const string RefundVnPay = "RefundVnPay";

    public static string RefundOperation(string provider) => provider switch
    {
        "cash" => RefundCash,
        "sepay" => RefundSePay,
        "vnpay" => RefundVnPay,
        _ => throw new ArgumentException("Phương thức hoàn tiền không hợp lệ.", nameof(provider))
    };

    // Only structured records, never infer an actor from unrelated legacy text.
    public static Task<List<FeeOperationViewModel>> GetForFeeAsync(IUnitOfWork uow, int feeId) =>
        uow.GenericRepository<AuditLog>().Query()
            .Where(x => x.FeeId == feeId && x.FeeOperation != null)
            .OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id)
            .Select(x => new FeeOperationViewModel(x.FeeOperation!, x.FeeId!.Value, x.PaymentId,
                x.UserId, x.ActorUserName, x.ActorName, x.CreatedAt)).ToListAsync();

    public static async Task<string> AlreadyProcessedAsync(
        IUnitOfWork uow, int feeId, string operation, int? paymentId, string label)
    {
        var actor = await uow.GenericRepository<AuditLog>().Query()
            .Where(x => x.FeeId == feeId && x.FeeOperation == operation && x.PaymentId == paymentId)
            .OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id)
            .Select(x => new FeeOperationViewModel(x.FeeOperation!, x.FeeId!.Value, x.PaymentId,
                x.UserId, x.ActorUserName, x.ActorName, x.CreatedAt)).FirstOrDefaultAsync();
        return actor == null
            ? $"Khoản này đã {label}. Vui lòng tải lại dữ liệu."
            : $"Khoản này đã {label} bởi {actor.ActorLabel}. Vui lòng tải lại dữ liệu.";
    }
}
