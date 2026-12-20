namespace SchoolProject.ViewModels;

// Dữ liệu suy ra từ các lần học trước. Không ghi đè lịch sử khi đăng ký.
public sealed record StudyAttemptViewModel(
    string Kind,
    string? PreviousGrade = null,
    double? PreviousScore = null,
    string? PreviousTerm = null);
