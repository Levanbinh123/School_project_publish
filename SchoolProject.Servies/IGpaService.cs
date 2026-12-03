using SchoolProject.ViewModels;

namespace SchoolProject.Servies
{
    public interface IGpaService
    {
        // Sinh viên tự xem (userId lấy từ JWT)
        Task<SemesterResultViewModel> GetMySemesterResult(
            string userId,
            int sessionId);

        Task<TranscriptViewModel> GetMyTranscript(string userId);

        // Admin xem theo StudentId
        Task<SemesterResultViewModel> GetSemesterResult(
            int studentId,
            int sessionId);

        Task<TranscriptViewModel> GetTranscript(int studentId);
    }
}