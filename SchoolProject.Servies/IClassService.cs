using SchoolProject.ViewModels;

namespace SchoolProject.Servies
{
    public interface IClassService
    {
        // =========================
        // CLASS
        // =========================

        Task AddClass(CreateClassViewModel vm);
        Task UpdateClass(int id, CreateClassViewModel vm);
        Task DeleteClass(int id);
        Task<ClassViewModel?> GetClassById(int id);
        Task<List<ClassViewModel>> GetAllClass();

        // =========================
        // CLASS SESSION
        // =========================

        Task<ClassSessionViewModel> AddClassSession(
            CreateClassSessionViewModel vm);

        Task<List<ClassSessionViewModel>> GetClassSessions(
            int classId);

        Task<List<ClassSessionViewModel>> GetAllClassSessions();

        // =========================
        // ADD STUDENTS
        // =========================

        Task<int> AddStudentsToClassSession(
            int classSessionId,
            List<int> studentList);

        // =========================
        // PAYMENT APPROVAL
        // =========================

        Task<List<ClassSessionViewModel>>
            GetClassesAwaitingPaymentApproval();

        Task ApprovePaymentPeriod(int id);

        Task<ClassSessionPaymentSummaryViewModel>
            GetPaymentSummary(int classSessionId);

        // =========================
        // CONFIRM / CANCEL
        // =========================

        Task ConfirmClassSession(int id);

        Task<ClassCancellationPreview> GetCancellationPreview(int id);
        Task<ClassCancellationResult> CancelClassSession(int id, ClassCancellationRequest request, string actorId);

        // =========================
        // EXTEND REGISTRATION
        // =========================
        Task ExtendRegistration(int id, DateTime newRegistrationEnd);
    }
}