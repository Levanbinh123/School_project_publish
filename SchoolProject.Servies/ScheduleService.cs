
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using SchoolProject.Models;
using SchoolProject.Repositories;
using SchoolProject.ViewModels;

namespace SchoolProject.Servies
{
    public class ScheduleService : IScheduleService
    {
        private readonly IUnitOfWork _unitOfWork;

        public ScheduleService(IUnitOfWork unitOfWork)
        {
            _unitOfWork = unitOfWork;
        }

        // Lớp đã xác nhận có thể được xếp trước ngày học đầu tiên.
        // Ngày cuối của lớp và học kỳ vẫn được tính trọn ngày.
        private IQueryable<ClassSession> TimetableClasses()
        {
            var today = DateTime.Today;
            return _unitOfWork.GenericRepository<ClassSession>().Query()
                .Where(c => (c.Status == ClassSessionStatus.Confirmed ||
                             c.Status == ClassSessionStatus.InProgress) &&
                    c.EndDate >= today &&
                    (c.Session.Status == SessionStatus.Active ||
                     c.Session.Status == SessionStatus.Planned) &&
                    c.Session.End >= today &&
                    c.Session.AcademicYearInfo != null &&
                    c.Session.AcademicYearInfo.IsCurrent &&
                    c.Session.AcademicYearInfo.Status == AcademicYearStatus.Active);
        }

        private IQueryable<ScheduleViewModel> SchedulesFor(IQueryable<ClassSession> classes)
        {
            var ids = classes.Select(c => c.Id);
            return _unitOfWork.GenericRepository<Schedule>().Query()
                .Where(s => ids.Contains(s.ClassSessionId))
                .OrderBy(s => s.Day).ThenBy(s => s.StartTime)
                .Select(s => new ScheduleViewModel
                {
                    Id = s.Id,
                    ClassSessionId = s.ClassSessionId,
                    SubjectId = s.ClassSession.SubjectId,
                    SubjectName = s.ClassSession.Subject == null ? null : s.ClassSession.Subject.Name,
                    ClassId = s.ClassSession.ClassId,
                    ClassName = s.ClassSession.Class.Name,
                    TeacherId = s.ClassSession.HomeroomTeacherId,
                    TeacherName = s.ClassSession.HomeroomTeacher == null
                        ? null : s.ClassSession.HomeroomTeacher.LastName,
                    Day = s.Day,
                    StartTime = s.StartTime,
                    EndTime = s.EndTime,
                    StartDate = s.ClassSession.StartDate,
                    EndDate = s.ClassSession.EndDate
                });
        }

        public Task<List<ScheduleViewModel>> GetAll() =>
            SchedulesFor(TimetableClasses()).ToListAsync();

        public Task<ScheduleViewModel?> GetById(int id) =>
            SchedulesFor(TimetableClasses()).FirstOrDefaultAsync(s => s.Id == id);

        // =========================================
        // ADD
        // =========================================
        public async Task Add(CreateScheduleViewModel vm)
        {
            // 1. Kiểm tra ClassSession
            var classSession = await ValidateReferences(vm);

            // 2. Kiểm tra giáo viên được phân công
            if (!classSession.HomeroomTeacherId.HasValue)
            {
                throw new Exception(
                    "ClassSession chưa được phân công giáo viên.");
            }

            int teacherId = classSession.HomeroomTeacherId.Value;

            // 3. Lấy giờ bắt đầu và kết thúc từ StudyPeriod
            var (startTime, endTime) = await ResolveStudyTime(vm);

            if (startTime >= endTime)
            {
                throw new Exception(
                    "Giờ bắt đầu phải nhỏ hơn giờ kết thúc.");
            }

            // 4. Kiểm tra trùng lịch
            var repository =
                _unitOfWork.GenericRepository<Schedule>();

            var schedules = await repository.GetAllAsync();

            var classSessions = await _unitOfWork
                .GenericRepository<ClassSession>()
                .GetAllAsync();

            bool hasConflict = schedules.Any(x =>
            {
                // Chỉ kiểm tra lịch cùng ngày và giao nhau về thời gian
                if (x.Day != vm.Day ||
                    x.StartTime >= endTime ||
                    x.EndTime <= startTime)
                {
                    return false;
                }

                var existingSession = classSessions.FirstOrDefault(
                    cs => cs.Id == x.ClassSessionId);

                if (existingSession == null || existingSession.Status == ClassSessionStatus.Cancelled ||
                    !DatesOverlapOnDay(classSession, existingSession, vm.Day))
                {
                    return false;
                }

                // Trùng lớp học phần, lớp hoặc giáo viên
                return x.ClassSessionId == classSession.Id
                    || existingSession.ClassId == classSession.ClassId
                    || existingSession.HomeroomTeacherId == teacherId;
            });

            if (hasConflict)
            {
                throw new Exception(
                    "Không thể tạo lịch: lớp học phần, lớp " +
                    "hoặc giáo viên đã có lịch trùng giờ.");
            }

            await EnsureStudentScheduleAvailable(classSession, vm.Day, startTime, endTime, null);

            // 5. Tạo Schedule
            // Môn học, lớp và giáo viên lấy từ ClassSession
            var schedule = new Schedule
            {
                ClassSessionId = classSession.Id,
                Day = vm.Day,
                StartTime = startTime,
                EndTime = endTime
            };

            // 6. Lưu database
            await repository.AddAsync(schedule);
            _unitOfWork.Save();
        }

        // =========================================
        // UPDATE
        // =========================================
        public async Task Update(
            int id,
            CreateScheduleViewModel vm)
        {
            var repository =
                _unitOfWork.GenericRepository<Schedule>();

            // 1. Tìm lịch cần sửa
            var schedule = await repository
                .GetByIdAsync(x => x.Id == id);

            if (schedule == null)
            {
                throw new Exception("Không tìm thấy Schedule.");
            }

            await EnsureScheduleEditable(schedule);
            if (schedule.ClassSessionId != vm.ClassSessionId)
                throw new Exception("Không được chuyển lịch sang lớp học phần khác.");

            // 2. Kiểm tra ClassSession
            var classSession = await ValidateReferences(vm);

            if (!classSession.HomeroomTeacherId.HasValue)
            {
                throw new Exception(
                    "ClassSession chưa được phân công giáo viên.");
            }

            int teacherId = classSession.HomeroomTeacherId.Value;

            // 3. Xác định giờ học
            var (startTime, endTime) = await ResolveStudyTime(vm);

            if (startTime >= endTime)
            {
                throw new Exception(
                    "Giờ bắt đầu phải nhỏ hơn giờ kết thúc.");
            }

            // 4. Kiểm tra trùng với các lịch khác
            var schedules = await repository.GetAllAsync();

            var classSessions = await _unitOfWork
                .GenericRepository<ClassSession>()
                .GetAllAsync();

            bool hasConflict = schedules.Any(x =>
            {
                // Không so sánh với chính lịch đang sửa
                if (x.Id == id ||
                    x.Day != vm.Day ||
                    x.StartTime >= endTime ||
                    x.EndTime <= startTime)
                {
                    return false;
                }

                var existingSession = classSessions.FirstOrDefault(
                    cs => cs.Id == x.ClassSessionId);

                if (existingSession == null || existingSession.Status == ClassSessionStatus.Cancelled ||
                    !DatesOverlapOnDay(classSession, existingSession, vm.Day))
                {
                    return false;
                }

                return x.ClassSessionId == classSession.Id
                    || existingSession.ClassId == classSession.ClassId
                    || existingSession.HomeroomTeacherId == teacherId;
            });

            if (hasConflict)
            {
                throw new Exception(
                    "Không thể cập nhật lịch: lớp học phần, lớp " +
                    "hoặc giáo viên đã có lịch trùng giờ.");
            }

            await EnsureStudentScheduleAvailable(classSession, vm.Day, startTime, endTime, id);

            // 5. Cập nhật lịch
            schedule.ClassSessionId = classSession.Id;
            schedule.Day = vm.Day;
            schedule.StartTime = startTime;
            schedule.EndTime = endTime;

            repository.Update(schedule);
            _unitOfWork.Save();
        }

        // =========================================
        // DELETE
        // =========================================
        public async Task Delete(int id)
        {
            var repository =
                _unitOfWork.GenericRepository<Schedule>();

            var schedule = await repository
                .GetByIdAsync(x => x.Id == id);

            if (schedule == null)
            {
                throw new Exception("Không tìm thấy Schedule.");
            }

            await EnsureScheduleEditable(schedule);
            repository.Delete(schedule);
            _unitOfWork.Save();
        }

        private static bool DatesOverlapOnDay(ClassSession a, ClassSession b, DayOfWeek day)
        {
            var start = a.StartDate.Date > b.StartDate.Date ? a.StartDate.Date : b.StartDate.Date;
            var end = a.EndDate.Date < b.EndDate.Date ? a.EndDate.Date : b.EndDate.Date;
            return start <= end && (end - start).Days >= ((int)day - (int)start.DayOfWeek + 7) % 7;
        }

        private async Task EnsureScheduleEditable(Schedule schedule)
        {
            if (!await TimetableClasses().AnyAsync(c => c.Id == schedule.ClassSessionId &&
                    c.Status == ClassSessionStatus.Confirmed))
                throw new Exception("Chỉ được sửa hoặc xóa lịch của lớp đã xác nhận trong học kỳ còn hiệu lực.");
            if (_unitOfWork.GenericRepository<Attendance>().Query().Any(x => x.ScheduleId == schedule.Id))
                throw new Exception("Không được sửa hoặc xóa lịch đã có điểm danh.");
        }

        private async Task EnsureStudentScheduleAvailable(ClassSession target, DayOfWeek day,
            TimeSpan start, TimeSpan end, int? excludedId)
        {
            var enrolls = _unitOfWork.GenericRepository<Enroll>().Query();
            var students = enrolls.Where(x => x.ClassSessionId == target.Id &&
                (x.Status == EnrollStatus.Registered || x.Status == EnrollStatus.Approved))
                .Select(x => x.StudentId);
            var otherIds = enrolls.Where(x => x.ClassSessionId.HasValue &&
                x.ClassSessionId != target.Id && students.Contains(x.StudentId) &&
                (x.Status == EnrollStatus.Registered || x.Status == EnrollStatus.Approved))
                .Select(x => x.ClassSessionId.Value).Distinct().ToList();
            if (otherIds.Count == 0) return;
            var sessions = _unitOfWork.GenericRepository<ClassSession>().Query()
                .Where(x => otherIds.Contains(x.Id) && x.Status != ClassSessionStatus.Cancelled)
                .ToList().ToDictionary(x => x.Id);
            var schedules = _unitOfWork.GenericRepository<Schedule>().Query()
                .Where(x => otherIds.Contains(x.ClassSessionId) && x.Day == day &&
                    x.StartTime < end && x.EndTime > start).ToList();
            if (schedules.Any(x => x.Id != excludedId && sessions.TryGetValue(x.ClassSessionId, out var other)
                && DatesOverlapOnDay(target, other, day)))
                throw new Exception("Lịch học trùng với môn khác của sinh viên đã đăng ký.");
            await Task.CompletedTask;
        }

        // =========================================
        // RESOLVE STUDY TIME
        // Chuyển tiết bắt đầu/kết thúc thành giờ
        // =========================================
        private async Task<(TimeSpan StartTime, TimeSpan EndTime)>
            ResolveStudyTime(CreateScheduleViewModel vm)
        {
            if (vm.StartPeriodId <= 0 ||
                vm.EndPeriodId <= 0)
            {
                throw new Exception(
                    "Vui lòng chọn tiết bắt đầu và tiết kết thúc hợp lệ.");
            }

            var periodRepository =
                _unitOfWork.GenericRepository<StudyPeriod>();

            // Lấy tiết bắt đầu
            var startPeriod = await periodRepository
                .GetByIdAsync(x => x.Id == vm.StartPeriodId);

            if (startPeriod == null || !startPeriod.IsActive)
            {
                throw new Exception(
                    "Tiết bắt đầu không tồn tại hoặc đã bị vô hiệu hóa.");
            }

            // Lấy tiết kết thúc
            var endPeriod = await periodRepository
                .GetByIdAsync(x => x.Id == vm.EndPeriodId);

            if (endPeriod == null || !endPeriod.IsActive)
            {
                throw new Exception(
                    "Tiết kết thúc không tồn tại hoặc đã bị vô hiệu hóa.");
            }

            // Kiểm tra thứ tự tiết
            if (startPeriod.PeriodNumber > endPeriod.PeriodNumber)
            {
                throw new Exception(
                    "Tiết bắt đầu phải nhỏ hơn hoặc bằng tiết kết thúc.");
            }

            // Lấy các tiết hoạt động trong khoảng
            var allPeriods = await periodRepository.GetAllAsync();

            var selectedPeriods = allPeriods
                .Where(p =>
                    p.IsActive &&
                    p.PeriodNumber >= startPeriod.PeriodNumber &&
                    p.PeriodNumber <= endPeriod.PeriodNumber)
                .OrderBy(p => p.PeriodNumber)
                .ToList();

            if (selectedPeriods.Count == 0)
            {
                throw new Exception(
                    "Không tìm thấy các tiết học đã chọn.");
            }

            // Đảm bảo đúng tiết đầu và tiết cuối
            if (selectedPeriods.First().Id != startPeriod.Id ||
                selectedPeriods.Last().Id != endPeriod.Id)
            {
                throw new Exception(
                    "Khoảng tiết học không hợp lệ.");
            }

            // Kiểm tra tính liên tiếp và thời gian liền nhau
            for (int i = 1; i < selectedPeriods.Count; i++)
            {
                var previous = selectedPeriods[i - 1];
                var current = selectedPeriods[i];

                if (current.PeriodNumber !=
                    previous.PeriodNumber + 1)
                {
                    throw new Exception(
                        "Các tiết học được chọn không liên tiếp.");
                }

                if (previous.EndTime != current.StartTime)
                {
                    throw new Exception(
                        "Giờ kết thúc tiết trước phải bằng " +
                        "giờ bắt đầu tiết tiếp theo.");
                }
            }

            return (
                selectedPeriods.First().StartTime,
                selectedPeriods.Last().EndTime
            );
        }

        // =========================================
        // VALIDATE REFERENCES
        // Kiểm tra ClassSession và lớp
        // =========================================
        // =========================================
        private async Task<ClassSession> ValidateReferences(
            CreateScheduleViewModel vm)
        {
            var classSession = await TimetableClasses()
                .FirstOrDefaultAsync(c => c.Id == vm.ClassSessionId);
            if (classSession == null || classSession.Status != ClassSessionStatus.Confirmed)
                throw new Exception("Chỉ được xếp lịch cho lớp đã xác nhận trong học kỳ còn hiệu lực.");

            // 3. Kiểm tra lớp học có tồn tại không
            var classEntity = await _unitOfWork
                .GenericRepository<Class>()
                .GetByIdAsync(x => x.Id == classSession.ClassId);

            if (classEntity == null)
            {
                throw new Exception(
                    "Không tìm thấy lớp học.");
            }

            return classSession;
        }

        // =========================================
        // STUDENT: GET MY SCHEDULE
        // =========================================
        public async Task<List<ScheduleViewModel>>
            GetStudentScheduleByUserId(string userId, bool includeHistory = false)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                throw new UnauthorizedAccessException(
                    "Không tìm thấy UserId.");
            }

            // 1. Tìm Student theo tài khoản đăng nhập
            var student = await _unitOfWork
                .GenericRepository<Student>()
                .GetByIdAsync(x =>
                    x.KeyId == userId &&
                    !x.IsDeleted);

            if (student == null)
            {
                throw new UnauthorizedAccessException(
                    "Tài khoản này chưa được liên kết với học sinh.");
            }

            // Lịch sử điểm danh vẫn cần mã lịch cũ, chỉ trong các lớp của chính sinh viên.
            var classes = includeHistory
                ? _unitOfWork.GenericRepository<ClassSession>().Query()
                    .Where(c => c.Status != ClassSessionStatus.Cancelled)
                : TimetableClasses();

            var enrolled = classes.Where(c => c.Enrolls.Any(e =>
                e.StudentId == student.Id &&
                (e.Status == EnrollStatus.Approved ||
                 e.Status == EnrollStatus.Completed || e.Status == EnrollStatus.Failed)));
            return await SchedulesFor(enrolled).ToListAsync();
        }

        // =========================================
        // TEACHER: GET MY TEACHING SCHEDULE
        // =========================================
        public async Task<List<ScheduleViewModel>>
            GetTeacherScheduleByUserId(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                throw new UnauthorizedAccessException(
                    "Không tìm thấy UserId.");
            }

            // 1. Tìm Teacher theo tài khoản đăng nhập
            var teacher = await _unitOfWork
                .GenericRepository<Teacher>()
                .GetByIdAsync(x => x.KeyId == userId);

            if (teacher == null)
            {
                throw new UnauthorizedAccessException(
                    "Tài khoản này chưa được liên kết với giáo viên.");
            }

            var assigned = TimetableClasses().Where(c => c.HomeroomTeacherId == teacher.Id);
            return await SchedulesFor(assigned).ToListAsync();
        }
    }
}
