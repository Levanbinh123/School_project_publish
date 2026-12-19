using SchoolProject.Models;
using SchoolProject.ViewModels;

namespace SchoolProject.Servies
{
    public interface IFeeService
    {
        // =========================================================
        // ADMIN
        // =========================================================

        Task<List<FeeViewModel>> GetAllFees();

        Task<FeeViewModel?> GetFeeById(
            int id);

        Task<FeeViewModel> CreateFee(
            CreateFeeViewModel vm);

        Task<FeeViewModel> UpdateFee(
            int id,
            UpdateFeeViewModel vm);

        Task<FeeViewModel> ConfirmCash(int id, ConfirmCashFeeViewModel vm);

        Task<SettlementReviewViewModel?> GetSettlementReview(int id);
        Task<FeeSettlementEvidence?> GetSettlementEvidence(int id);
        Task<FeeViewModel> ConfirmSettlement(int id, ConfirmSettlementViewModel vm, string fileName, byte[] attachment, SePayVerificationViewModel? gatewayCheck = null);

        Task<bool> DeleteFee(
            int id);


        // =========================================================
        // STUDENT
        // =========================================================

        Task<List<FeeViewModel>> GetMyFees(
            string userId);

        Task<FeeViewModel?> GetMyFee(
            string userId,
            int feeId);

    }
}