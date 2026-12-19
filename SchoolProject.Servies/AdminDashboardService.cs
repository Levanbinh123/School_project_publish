
using SchoolProject.Models;
using SchoolProject.Repositories;
using SchoolProject.ViewModels;
using System.Linq;
using Microsoft.EntityFrameworkCore;

namespace SchoolProject.Servies
{
    public class AdminDashboardService : IAdminDashboardService
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly ITuitionReportService _tuition;

        public AdminDashboardService(IUnitOfWork unitOfWork, ITuitionReportService tuition)
        {
            _unitOfWork = unitOfWork;
            _tuition = tuition;
        }

        public async Task<AdminDashboardViewModel> GetDashboard()
        {
            var students = await _unitOfWork.GenericRepository<Student>().Query()
                .Where(x => !x.IsDeleted).GroupBy(x => x.Status)
                .Select(g => new { Status = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Status, x => x.Count);
            var classes = await _unitOfWork.GenericRepository<ClassSession>().Query()
                .GroupBy(x => x.Status).Select(g => new { Status = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Status, x => x.Count);
            var sessions = await _unitOfWork.GenericRepository<Session>().Query()
                .GroupBy(x => x.Status).Select(g => new { Status = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Status, x => x.Count);
            var tuition = await _tuition.GetTuitionOverview();
            var dashboard = new AdminDashboardViewModel
            {
                GeneratedAt = tuition.GeneratedAt,
                TotalStudents = students.Values.Sum(),
                StudyingStudents = students.GetValueOrDefault(StudentStatus.Studying),
                SuspendedStudents = students.GetValueOrDefault(StudentStatus.Suspended),
                OnLeaveStudents = students.GetValueOrDefault(StudentStatus.OnLeave),
                DroppedOutStudents = students.GetValueOrDefault(StudentStatus.DroppedOut),
                GraduatedStudents = students.GetValueOrDefault(StudentStatus.Graduated),
                TotalTeachers = await _unitOfWork.GenericRepository<Teacher>().CountAsync(),
                TotalClasses = classes.Values.Sum(),
                PlannedClasses = classes.GetValueOrDefault(ClassSessionStatus.Planned),
                RegistrationClasses = classes.GetValueOrDefault(ClassSessionStatus.OpenForRegistration) +
                    classes.GetValueOrDefault(ClassSessionStatus.Full) +
                    classes.GetValueOrDefault(ClassSessionStatus.RegistrationClosed) +
                    classes.GetValueOrDefault(ClassSessionStatus.AwaitingPaymentApproval) +
                    classes.GetValueOrDefault(ClassSessionStatus.PaymentOpen) +
                    classes.GetValueOrDefault(ClassSessionStatus.PaymentClosed),
                ConfirmedClasses = classes.GetValueOrDefault(ClassSessionStatus.Confirmed),
                InProgressClasses = classes.GetValueOrDefault(ClassSessionStatus.InProgress),
                CompletedClasses = classes.GetValueOrDefault(ClassSessionStatus.Completed),
                CancelledClasses = classes.GetValueOrDefault(ClassSessionStatus.Cancelled),
                TotalSessions = sessions.Values.Sum(),
                ActiveSessions = sessions.GetValueOrDefault(SessionStatus.Active),
                CompletedSessions = sessions.GetValueOrDefault(SessionStatus.Completed)
            };

            // 7. Thống kê học phí
            // Dùng cùng nguồn số liệu với báo cáo học phí toàn hệ thống.
            dashboard.TotalFees = tuition.TotalFees;
            dashboard.PaidFees = tuition.PaidFees;
            dashboard.UnpaidFees = tuition.UnpaidFees;
            dashboard.TotalExpectedAmount = tuition.TotalExpectedAmount;
            dashboard.TotalPaidAmount = tuition.TotalPaidAmount;
            dashboard.TotalUnpaidAmount = tuition.TotalUnpaidAmount;
            dashboard.TotalHeldAmount = tuition.TotalHeldAmount;
            dashboard.TotalTransferredAmount = tuition.TotalTransferredAmount;
            dashboard.TotalTransferPendingAmount = tuition.TotalTransferPendingAmount;
            dashboard.TotalRefundPendingAmount = tuition.TotalRefundPendingAmount;
            dashboard.TotalRefundedAmount = tuition.TotalRefundedAmount;

            return dashboard;
        }
    }
}
