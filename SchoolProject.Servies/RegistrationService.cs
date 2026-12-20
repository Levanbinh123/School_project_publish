using Microsoft.EntityFrameworkCore;
using SchoolProject.Models;
using SchoolProject.Repositories;
using SchoolProject.ViewModels;
using static SchoolProject.Servies.StudyAttemptHistory;

namespace SchoolProject.Servies
{
    public sealed class RegistrationConflictException(string message)
        : InvalidOperationException(message) { }

    public class RegistrationService : IRegistrationService
    {
        private readonly IUnitOfWork _unitOfWork;

        public RegistrationService(IUnitOfWork unitOfWork)
        {
            _unitOfWork = unitOfWork;
        }

        private async Task<Dictionary<int, int>?> CurriculumYears(Student student)
        {
            if (student.CurriculumId is not int id) return null;
            var curriculum = await _unitOfWork.GenericRepository<Curriculum>().Query()
                .Include(x => x.Subjects).SingleOrDefaultAsync(x => x.Id == id && x.MajorId == student.MajorId && x.IsPublished);
            if (curriculum == null) throw new InvalidOperationException("Invalid student curriculum.");
            return curriculum.Subjects.ToDictionary(x => x.SubjectId, x => x.YearLevel);
        }

        private async Task<Dictionary<int, PreviousResult>> PreviousResults(int studentId, Session term)
            => Best(await LoadAsync(_unitOfWork, studentId, term.Start));

        private static bool HoldsSeat(Enroll enroll)
        {
            return enroll.Status != EnrollStatus.Dropped &&
                   enroll.Status != EnrollStatus.PaymentExpired;
        }

        // Weekly schedules conflict only if at least one shared weekday occurs
        // within the intersection of both class date ranges.
        private static bool HasScheduleConflict(Schedule candidate, Schedule existing)
        {
            if (candidate.Day != existing.Day ||
                candidate.StartTime >= existing.EndTime ||
                existing.StartTime >= candidate.EndTime)
                return false;

            var start = candidate.ClassSession.StartDate.Date > existing.ClassSession.StartDate.Date
                ? candidate.ClassSession.StartDate.Date : existing.ClassSession.StartDate.Date;
            var end = candidate.ClassSession.EndDate.Date < existing.ClassSession.EndDate.Date
                ? candidate.ClassSession.EndDate.Date : existing.ClassSession.EndDate.Date;
            if (start > end) return false;
            int offset = ((int)candidate.Day - (int)start.DayOfWeek + 7) % 7;
            return (end - start).Days >= offset;
        }

        private async Task<List<Schedule>> GetSchedulesAsync(List<int> classIds)
        {
            if (classIds.Count == 0) return new List<Schedule>();
            return await _unitOfWork.GenericRepository<Schedule>().Query()
                .Where(x => classIds.Contains(x.ClassSessionId) &&
                    x.ClassSession.Status != ClassSessionStatus.Cancelled)
                .Include(x => x.ClassSession).ToListAsync();
        }

        // Student.Status của dữ liệu cũ có thể là 0 (cột được thêm sau, mặc định 0) nên chỉ chặn
        // các trạng thái KHÔNG được học một cách tường minh. Trước đây không kiểm tra gì cả:
        // sinh viên bị đình chỉ / đang bảo lưu / đã thôi học / đã xóa vẫn đăng ký và đóng tiền được.
        private static bool IsBlockedFromRegistration(Student student)
        {
            return student.IsDeleted ||
                   student.Status == StudentStatus.Suspended ||
                   student.Status == StudentStatus.OnLeave ||
                   student.Status == StudentStatus.DroppedOut ||
                   student.Status == StudentStatus.Graduated;
        }

        // ============================================================
        // 1. GET AVAILABLE CLASS SESSIONS
        // ============================================================
        public async Task<List<ClassSessionViewModel>> GetAvailableClassSessions(
            int studentId,
            int sessionId)
        {
            var student = await _unitOfWork.GenericRepository<Student>()
                .GetByIdAsync(x => x.Id == studentId);

            if (student == null)
                throw new Exception("Không tìm thấy sinh viên.");

            var session = await _unitOfWork.GenericRepository<Session>()
                .GetByIdAsync(x => x.Id == sessionId);

            if (session == null)
                throw new Exception("Không tìm thấy Session.");

            if (IsBlockedFromRegistration(student) || session.Status != SessionStatus.Active || session.IsAcademicYearClosed)
                return new List<ClassSessionViewModel>();

            var curriculumYears = await CurriculumYears(student);
            DateTime now = DateTime.Now;

            var enrolls = _unitOfWork.GenericRepository<Enroll>()
                .GetAll(x => x.StudentId == studentId && x.SessionId == sessionId)
                .ToList();

            // Chỉ chặn môn đang giữ chỗ hoặc đã có kết quả.
            // Dropped/PaymentExpired có thể được đăng ký lại bằng cách tái sử dụng Enroll cũ.
            var unavailableSubjectIds = enrolls
                .Where(x => HoldsSeat(x) ||
                            x.Status == EnrollStatus.Completed ||
                            x.Status == EnrollStatus.Failed)
                .Select(x => x.SubjectId)
                .ToHashSet();

            // Lọc ngay trên database (trạng thái + thời hạn đăng ký) thay vì nạp mọi lớp của học kỳ
            // cùng TOÀN BỘ Enroll của từng lớp rồi mới lọc trong bộ nhớ (rất nặng lúc cao điểm).
            var classSessions = _unitOfWork
                .GenericRepository<ClassSession>()
                .GetAll(
                    x => x.SessionId == sessionId &&
                         x.Status == ClassSessionStatus.OpenForRegistration &&
                         x.RegistrationStart <= now &&
                         x.RegistrationEnd > now,
                    include: query => query
                        .Include(x => x.Class)
                        .Include(x => x.Subject).ThenInclude(x => x!.MajorSubjects)
                        .Include(x => x.HomeroomTeacher))
                .ToList();

            // Sĩ số từng lớp: một truy vấn GROUP BY duy nhất
            var classSessionIds = classSessions
                .Select(x => x.Id)
                .ToList();

            var seatCounts = await _unitOfWork
                .GenericRepository<Enroll>()
                .Query()
                .Where(x => x.ClassSessionId != null &&
                            classSessionIds.Contains(x.ClassSessionId.Value) &&
                            x.Status != EnrollStatus.Dropped &&
                            x.Status != EnrollStatus.PaymentExpired)
                .GroupBy(x => x.ClassSessionId!.Value)
                .Select(g => new { ClassSessionId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.ClassSessionId, x => x.Count);

            var heldClassIds = enrolls.Where(HoldsSeat)
                .Where(x => x.ClassSessionId.HasValue)
                .Select(x => x.ClassSessionId!.Value).Distinct().ToList();
            var heldSchedules = await GetSchedulesAsync(heldClassIds);
            var candidateSchedules = (await GetSchedulesAsync(classSessionIds))
                .ToLookup(x => x.ClassSessionId);

            var history = await PreviousResults(studentId, session);
            unavailableSubjectIds.UnionWith(history.Values.Where(r => r.IsMaximum).Select(r => r.SubjectId));
            var prerequisites = (await _unitOfWork.GenericRepository<SubjectPrerequisite>().Query().ToListAsync()).ToLookup(x => x.SubjectId, x => x.RequiredSubjectId);
            var result = new List<ClassSessionViewModel>();

            foreach (var classSession in classSessions)
            {
                if (classSession.Status != ClassSessionStatus.OpenForRegistration)
                    continue;

                if (now < classSession.RegistrationStart ||
                    now >= classSession.RegistrationEnd)
                    continue;

                if (classSession.Subject == null)
                    continue;

                seatCounts.TryGetValue(classSession.Id, out var actualCount);

                if (actualCount >= classSession.MaxStudents)
                    continue;

                var majorSubject = classSession.Subject.MajorSubjects
                    .FirstOrDefault(x => x.MajorId == student.MajorId);

                if (curriculumYears != null ? (!curriculumYears.TryGetValue(classSession.SubjectId, out var year) || year > student.YearLevel) : (majorSubject == null || majorSubject.YearLevel > student.YearLevel))
                    continue;

                if (prerequisites[classSession.SubjectId].Any(id => history.GetValueOrDefault(id)?.Passed != true))
                    continue;

                if (unavailableSubjectIds.Contains(classSession.SubjectId))
                    continue;

                if (candidateSchedules[classSession.Id].Any(candidate =>
                    heldSchedules.Any(existing => HasScheduleConflict(candidate, existing))))
                    continue;

                //bool isOpenInSession = _unitOfWork
                //    .GenericRepository<SessionSubject>()
                //    .Exists(x => x.SessionId == sessionId &&
                //                 x.SubjectId == classSession.SubjectId &&
                //                 x.IsOpen);

                //if (!isOpenInSession)
                //    continue;

                result.Add(new ClassSessionViewModel
                {
                    Id = classSession.Id,
                    Attempt = AttemptFor(history.GetValueOrDefault(classSession.SubjectId)),
                    ClassId = classSession.ClassId,
                    ClassName = classSession.Class?.Name,
                    SubjectId = classSession.SubjectId,
                    SubjectName = classSession.Subject.Name,
                    SessionId = classSession.SessionId,
                    EnrolledCount = actualCount,
                    MaxStudents = classSession.MaxStudents,
                    RegistrationStart = classSession.RegistrationStart,
                    RegistrationEnd = classSession.RegistrationEnd,
                    StartDate = classSession.StartDate,
                    EndDate = classSession.EndDate,
                    Status = classSession.Status,
                    HomeroomTeacherId = classSession.HomeroomTeacherId,
                    HomeroomTeacherName = classSession.HomeroomTeacher == null
                        ? null
                        : $"{classSession.HomeroomTeacher.FirstName} {classSession.HomeroomTeacher.LastName}"
                });
            }

            return result;
        }

        // ============================================================
        // 2. REGISTER CLASS SESSION + CREATE/REUSE FEE
        // ============================================================
        public async Task<bool> RegisterClassSession(int studentId, int classSessionId)
        {
            await using var transaction = await _unitOfWork.BeginTransactionAsync();

            // Tuần tự hóa theo lớp học phần (chống vượt sĩ số) và theo sinh viên (chống vượt giới hạn
            // tín chỉ / đăng ký trùng khi bấm đúp). Hai lệnh khóa PHẢI đứng trước mọi SELECT thường.
            // Trước đây: đếm sĩ số rồi mới thêm Enroll mà không có khóa => nhiều sinh viên cùng đăng ký
            // vào chỗ cuối cùng đều thành công (vượt MaxStudents). Thứ tự khóa: lớp -> sinh viên.
            await _unitOfWork.LockClassSessionAsync(classSessionId);
            await _unitOfWork.LockStudentAsync(studentId);

            var student = await _unitOfWork.GenericRepository<Student>()
                .GetByIdAsync(x => x.Id == studentId);

            if (student == null)
                throw new Exception("Không tìm thấy sinh viên.");

            if (IsBlockedFromRegistration(student))
                throw new Exception(
                    "Sinh viên không ở trạng thái đang học (đình chỉ, bảo lưu, thôi học, tốt nghiệp hoặc đã xóa) " +
                    "nên không thể đăng ký học phần.");

            // Nạp ClassSession ở chế độ THEO DÕI (tracked) và không Include Enrolls: chỉ cập nhật đúng
            // cột thay đổi, tránh Attach cả đồ thị (có thể xung đột khi đăng ký lại lớp đã hủy).
            var classSession = await _unitOfWork
                .GenericRepository<ClassSession>()
                .GetByIdAsync(
                    x => x.Id == classSessionId,
                    include: query => query
                        .Include(x => x.Subject).ThenInclude(x => x!.MajorSubjects)
                        .Include(x => x.Session),
                    disabledTracking: false);

            if (classSession == null)
                throw new Exception("Không tìm thấy ClassSession.");

            if (classSession.Subject == null || classSession.Session == null)
                throw new Exception("ClassSession chưa được cấu hình môn học hoặc học kỳ.");

            DateTime now = DateTime.Now;

            if (classSession.Status != ClassSessionStatus.OpenForRegistration)
                throw new Exception("Lớp học phần hiện không mở đăng ký.");

            if (now < classSession.RegistrationStart || now >= classSession.RegistrationEnd)
                throw new Exception("Hiện không nằm trong thời hạn đăng ký lớp học phần.");

            var enrollRepository = _unitOfWork.GenericRepository<Enroll>();
            var feeRepository = _unitOfWork.GenericRepository<Fee>();

            // Đếm sĩ số ngay trên database (đã được bảo vệ bởi khóa lớp ở trên)
            int actualCount = await enrollRepository.CountAsync(x =>
                x.ClassSessionId == classSessionId &&
                x.Status != EnrollStatus.Dropped &&
                x.Status != EnrollStatus.PaymentExpired);

            if (actualCount >= classSession.MaxStudents)
                throw new Exception("Lớp học phần đã đủ số lượng sinh viên.");

            var subject = classSession.Subject;
            var session = classSession.Session;
            // Kiểm tra lại sau khi khóa sinh viên, trước khi thay đổi đăng ký hoặc học phí.
            var history = await PreviousResults(studentId, session);
            if (history.GetValueOrDefault(subject.Id)?.IsMaximum == true)
                throw new RegistrationConflictException(
                    "Bạn đã đạt điểm A ở môn này nên không thể đăng ký học cải thiện.");

            var required = await _unitOfWork.GenericRepository<SubjectPrerequisite>().Query()
                .Where(x => x.SubjectId == subject.Id).Select(x => x.RequiredSubjectId).ToListAsync();
            if (required.Any(id => history.GetValueOrDefault(id)?.Passed != true))
                throw new Exception("Sinh viên chưa hoàn thành môn học tiên quyết.");

            if (session.Status != SessionStatus.Active || session.IsAcademicYearClosed)
                throw new Exception("Học kỳ không còn mở đăng ký.");

            var majorSubject = subject.MajorSubjects
                .FirstOrDefault(x => x.MajorId == student.MajorId);

            var curriculumYears = await CurriculumYears(student);
            int? allowedYear = curriculumYears == null ? majorSubject?.YearLevel : (curriculumYears.TryGetValue(subject.Id, out var year) ? year : (int?)null);
            if (allowedYear == null)
                throw new Exception("Môn học không thuộc chương trình đào tạo của sinh viên.");

            if (allowedYear > student.YearLevel)
                throw new Exception("Sinh viên chưa đủ năm để đăng ký môn này.");

            //bool sessionSubjectIsOpen = _unitOfWork
            //    .GenericRepository<SessionSubject>()
            //    .Exists(x => x.SessionId == session.Id &&
            //                 x.SubjectId == subject.Id &&
            //                 x.IsOpen);

            //if (!sessionSubjectIsOpen)
            //    throw new Exception("Môn học chưa mở đăng ký trong học kỳ này.");

            // Unique index StudentId + SubjectId + SessionId:
            // tái sử dụng Enroll đã Dropped/PaymentExpired thay vì tạo bản ghi thứ hai.
            var existingEnroll = await enrollRepository.GetByIdAsync(
                x => x.StudentId == studentId &&
                     x.SubjectId == subject.Id &&
                     x.SessionId == session.Id,
                include: query => query
                    .Include(x => x.Attendances)
                    .Include(x => x.StudentScores));

            if (existingEnroll != null)
            {
                if (existingEnroll.Status != EnrollStatus.Dropped &&
                    existingEnroll.Status != EnrollStatus.PaymentExpired)
                    throw new RegistrationConflictException("Bạn đã đăng ký môn này trong học kỳ hiện tại.");

                if (existingEnroll.Attendances.Any() || existingEnroll.StudentScores.Any())
                    throw new Exception("Không thể đăng ký lại vì đăng ký cũ đã phát sinh điểm danh hoặc điểm số.");
            }

            // Tính tín chỉ của các môn còn hiệu lực trong học kỳ.
            var currentStudentEnrolls = enrollRepository
                .GetAll(
                    x => x.StudentId == studentId && x.SessionId == session.Id,
                    include: query => query.Include(x => x.Subject))
                .Where(HoldsSeat)
                .ToList();

            var registeredClassIds = currentStudentEnrolls
                .Where(x => x.ClassSessionId.HasValue)
                .Select(x => x.ClassSessionId!.Value).Distinct().ToList();
            var registeredSchedules = await GetSchedulesAsync(registeredClassIds);
            var newSchedules = await GetSchedulesAsync(new List<int> { classSessionId });
            if (newSchedules.Any(candidate => registeredSchedules.Any(existing =>
                HasScheduleConflict(candidate, existing))))
                throw new Exception("Lớp học phần bị trùng lịch với môn đã đăng ký.");

            int currentCredits = currentStudentEnrolls
                .Where(x => x.Subject != null)
                .Sum(x => x.Subject!.Credits);

            if (subject.Credits <= 0)
                throw new Exception("Số tín chỉ của môn học không hợp lệ.");

            int totalCredits = currentCredits + subject.Credits;
            if (totalCredits > session.MaxCredits)
            {
                throw new Exception(
                    $"Bạn đã đăng ký {currentCredits} tín chỉ. Môn {subject.Name} có {subject.Credits} tín chỉ. " +
                    $"Tổng {totalCredits} tín chỉ vượt quá giới hạn {session.MaxCredits} tín chỉ của {session.Name}.");
            }

            var tuitionRate = _unitOfWork.GenericRepository<TuitionRate>()
                .GetAll(x => x.SessionId == session.Id)
                .FirstOrDefault();

            if (tuitionRate == null || tuitionRate.PricePerCredit <= 0)
                throw new Exception("Học kỳ này chưa được cấu hình đơn giá tín chỉ hợp lệ.");

            var existingFee = await feeRepository.GetByIdAsync(
                x => x.StudentId == studentId &&
                     x.SubjectId == subject.Id &&
                     x.SessionId == session.Id);

            // Học phí cũ chỉ được dùng lại khi CHƯA phát sinh tiền: Unpaid, hoặc Cancelled
            // (bị hủy do lớp bị hủy / hết hạn thanh toán) và chưa nhận tiền.
            if (existingFee != null &&
                (existingFee.FundsStatus != "NotReceived" ||
                 (existingFee.Status != "Unpaid" && existingFee.Status != "Cancelled")))
            {
                throw new Exception(
                    "Học phí của môn này đã phát sinh giao dịch hoặc đã thanh toán; không thể tạo đăng ký mới tự động.");
            }

            if (existingEnroll == null)
            {
                existingEnroll = new Enroll
                {
                    StudentId = studentId,
                    SubjectId = subject.Id,
                    SessionId = session.Id,
                    ClassSessionId = classSession.Id,
                    Status = EnrollStatus.Registered,
                    RegisteredAt = now
                };
                await enrollRepository.AddAsync(existingEnroll);
            }
            else
            {
                existingEnroll.ClassSessionId = classSession.Id;
                existingEnroll.Status = EnrollStatus.Registered;
                existingEnroll.RegisteredAt = now;
                enrollRepository.Update(existingEnroll);
            }

            if (existingFee == null)
            {
                decimal amount = subject.Credits * tuitionRate.PricePerCredit;

                var fee = new Fee
                {
                    StudentId = studentId,
                    SubjectId = subject.Id,
                    SessionId = session.Id,
                    Credits = subject.Credits,
                    PricePerCredit = tuitionRate.PricePerCredit,
                    Amount = amount,
                    LateFee = 0,
                    TotalAmount = amount,
                    // Ngày thanh toán chính thức sẽ được ClassService thiết lập
                    // khi Admin mở đợt thanh toán sau khi đóng đăng ký.
                    PaymentStartDate = classSession.PaymentStartDate ?? classSession.RegistrationEnd,
                    DueDate = classSession.PaymentEndDate ?? classSession.RegistrationEnd.AddDays(7),
                    Status = "Unpaid",
                    FundsStatus = "NotReceived"
                };

                await feeRepository.AddAsync(fee);
            }
            else if (existingFee.Status == "Cancelled" || existingFee.Status == "Unpaid")
            {
                // Kích hoạt lại học phí đã hủy (đơn giá tín chỉ có thể đã thay đổi)
                decimal amount = subject.Credits * tuitionRate.PricePerCredit;

                existingFee.Status = "Unpaid";
                existingFee.Credits = subject.Credits;
                existingFee.PricePerCredit = tuitionRate.PricePerCredit;
                existingFee.Amount = amount;
                existingFee.LateFee = 0;
                existingFee.TotalAmount = amount;
                existingFee.PaymentStartDate =
                    classSession.PaymentStartDate ?? classSession.RegistrationEnd;
                existingFee.DueDate =
                    classSession.PaymentEndDate ?? classSession.RegistrationEnd.AddDays(7);

                feeRepository.Update(existingFee);
            }

            // classSession đang được theo dõi: chỉ cần gán giá trị, SaveAsync sẽ cập nhật đúng cột
            classSession.EnrolledCount = actualCount + 1;
            if (classSession.EnrolledCount >= classSession.MaxStudents)
                classSession.Status = ClassSessionStatus.Full;

            await _unitOfWork.SaveAsync();
            await transaction.CommitAsync();

            return true;
        }

        // ============================================================
        // 3. GET MY ENROLLMENTS
        // ============================================================
        public async Task<List<EnrollViewModel>> GetMyEnrollments(int studentId, int sessionId)
        {
            var studentExists = _unitOfWork.GenericRepository<Student>()
                .Exists(x => x.Id == studentId);

            if (!studentExists)
                throw new Exception("Không tìm thấy sinh viên.");

            var session = await _unitOfWork.GenericRepository<Session>()
                .GetByIdAsync(x => x.Id == sessionId);

            if (session == null)
                throw new Exception("Không tìm thấy Session.");

            var enrolls = await _unitOfWork.GenericRepository<Enroll>()
                .GetAllAsync(
                    include: query => query
                        .Include(x => x.Subject)
                        .Include(x => x.Session)
                        .Include(x => x.ClassSession).ThenInclude(x => x!.Class)
                        .Include(x => x.ClassSession).ThenInclude(x => x!.HomeroomTeacher),
                    filter: x => x.StudentId == studentId && x.SessionId == sessionId&&x.Status != EnrollStatus.Dropped&&x.Status!=EnrollStatus.PaymentExpired);

            if (!enrolls.Any()) return new List<EnrollViewModel>();
            var history = await PreviousResults(studentId, session);
            return enrolls.Select(x => new EnrollViewModel(x)
            {
                Attempt = AttemptFor(history.GetValueOrDefault(x.SubjectId))
            }).ToList();
        }

        // ============================================================
        // 4. CANCEL REGISTRATION
        // ============================================================
        public async Task<bool> CancelRegistration(int studentId, int classSessionId)
        {
            await using var transaction = await _unitOfWork.BeginTransactionAsync();

            // Cùng thứ tự khóa với RegisterClassSession (lớp -> sinh viên) để tránh deadlock
            await _unitOfWork.LockClassSessionAsync(classSessionId);
            await _unitOfWork.LockStudentAsync(studentId);

            var enrollRepository = _unitOfWork.GenericRepository<Enroll>();
            var feeRepository = _unitOfWork.GenericRepository<Fee>();
            var classRepository = _unitOfWork.GenericRepository<ClassSession>();

            var enroll = await enrollRepository.GetByIdAsync(
                x => x.StudentId == studentId && x.ClassSessionId == classSessionId,
                include: query => query
                    .Include(x => x.Attendances)
                    .Include(x => x.StudentScores));

            if (enroll == null)
                throw new Exception("Không tìm thấy đăng ký lớp học.");

            if (enroll.Status != EnrollStatus.Registered)
                throw new Exception("Chỉ được hủy đăng ký khi đăng ký còn ở trạng thái Registered.");

            if (enroll.Attendances.Any() || enroll.StudentScores.Any())
                throw new Exception("Không thể hủy vì đăng ký đã phát sinh điểm danh hoặc điểm số.");

            var classSession = await classRepository.GetByIdAsync(
                x => x.Id == classSessionId);

            if (classSession == null)
                throw new Exception("Không tìm thấy lớp học phần.");

            DateTime now = DateTime.Now;
            if ((classSession.Status != ClassSessionStatus.OpenForRegistration &&
                 classSession.Status != ClassSessionStatus.Full) ||
                now < classSession.RegistrationStart ||
                now >= classSession.RegistrationEnd)
            {
                throw new Exception("Chỉ được hủy đăng ký trong thời hạn đăng ký lớp học phần.");
            }

            var fee = await feeRepository.GetByIdAsync(
                x => x.StudentId == studentId &&
                     x.SubjectId == enroll.SubjectId &&
                     x.SessionId == enroll.SessionId);

            if (fee != null &&
                (fee.Status != "Unpaid" || fee.FundsStatus != "NotReceived"))
            {
                throw new Exception(
                    "Không thể hủy tự động vì học phí đã phát sinh giao dịch. Vui lòng liên hệ quản trị viên.");
            }

            // Giữ lịch sử đăng ký và Fee để không vi phạm unique index.
            enroll.Status = EnrollStatus.Dropped;
            enrollRepository.Update(enroll);

            if (fee != null)
            {
                fee.Status = "Cancelled";
                feeRepository.Update(fee);
            }

            var remainingEnrolls = enrollRepository
                .GetAll(x => x.ClassSessionId == classSessionId)
                .Where(x => x.Id != enroll.Id && HoldsSeat(x))
                .Select(x => x.StudentId)
                .Distinct()
                .Count();

            classSession.EnrolledCount = remainingEnrolls;
            if (classSession.Status == ClassSessionStatus.Full &&
                remainingEnrolls < classSession.MaxStudents)
            {
                classSession.Status = ClassSessionStatus.OpenForRegistration;
            }

            classRepository.Update(classSession);

            await _unitOfWork.SaveAsync();
            await transaction.CommitAsync();

            return true;
        }
    }
}
