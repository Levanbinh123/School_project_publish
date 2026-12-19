using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SchoolProject.Models;
using System.Reflection.Emit;

namespace SchoolProject.Repositories
{
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext(
            DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        // =====================================================
        // DbSets
        // =====================================================
        public GradeConfiguration? GradeConfiguration { get; set; }
        public DbSet<SePayPayment> SePayPayments { get; set; }
        public DbSet<StudyPeriod> StudyPeriods { get; set; }
        public DbSet<TuitionRate> sTuitionRates { get; set; }
        public DbSet<Student> Students { get; set; }
        public DbSet<Teacher> Teachers { get; set; }
        public DbSet<Session> YearlySessions { get; set; }
        // public DbSet<Grade> Grades { get; set; }
        // public DbSet<AssignGrade> AssignGrades { get; set; }
        public DbSet<StudentLeave> StudentLeaves { get; set; }
        public DbSet<TeacherSession> TeacherSessions { get; set; }
        public DbSet<Enroll> Enrolls { get; set; }
        public DbSet<Subject> Subjects { get; set; }
        //  public DbSet<GradeSubject> GradeSubjects { get; set; }
        public DbSet<Attendance> Attendances { get; set; }
        public DbSet<StudentScore> StudentScores { get; set; }
        public DbSet<GraduationRecord> GraduationRecords { get; set; }
        public DbSet<GradeCorrectionRequest> GradeCorrectionRequests { get; set; }
        public DbSet<Assignment> Assignments { get; set; }
        public DbSet<Submission> Submissions { get; set; }
        public DbSet<Fee> Fees { get; set; }
        public DbSet<FeeSettlementEvidence> FeeSettlementEvidences { get; set; }
        public DbSet<StudentPaymentEvidence> StudentPaymentEvidences { get; set; }
        public DbSet<Schedule> Schedules { get; set; }
        public DbSet<SchoolEmailNotification> SchoolEmailNotifications { get; set; }
        public DbSet<Notification> Notifications { get; set; }
        public DbSet<Class> Classes { get; set; }
        public DbSet<ClassSession> ClassSessions { get; set; }
        public DbSet<AuditLog> AuditLogs { get; set; }
        public DbSet<Faculty> Faculties { get; set; }
        public DbSet<Department> Departments { get; set; }
        public DbSet<Major> Majors { get; set; }
        public DbSet<MajorSubject> MajorSubjects { get; set; }
        // public DbSet<SubjectYear> SubjectYears { get; set; }
        public DbSet<SessionSubject> SessionSubjects { get; set; }
        public DbSet<AcademicYear> AcademicYears { get; set; }
        public DbSet<VnPayPayment> VnPayPayments { get; set; }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);
            builder.Entity<ClassSession>(e =>
            {
                e.Property(x => x.CancellationReason).HasMaxLength(500);
                e.Property(x => x.CancelledByUserId).HasMaxLength(255);
                e.Property(x => x.CancelledByName).HasMaxLength(256);
            });
            builder.Entity<SchoolEmailNotification>(e =>
            {
                e.HasKey(x => x.Id);
                e.Property(x => x.Id).HasMaxLength(32).ValueGeneratedNever();
                e.Property(x => x.EventKey).HasMaxLength(120).IsRequired();
                e.HasIndex(x => x.EventKey).IsUnique();
                e.Property(x => x.EventType).HasMaxLength(32).IsRequired();
                e.Property(x => x.RecipientKind).HasMaxLength(16).IsRequired();
                e.Property(x => x.RecipientUserId).HasMaxLength(255);
                e.Property(x => x.RecipientName).HasMaxLength(256).IsRequired();
                e.Property(x => x.RecipientEmail).HasMaxLength(254);
                e.Property(x => x.Subject).HasMaxLength(220).IsRequired();
                e.Property(x => x.Body).HasColumnType("longtext").IsRequired();
                e.Property(x => x.Status).HasMaxLength(20).IsRequired();
                e.Property(x => x.ProviderId).HasMaxLength(100);
                e.Property(x => x.Error).HasMaxLength(300);
                e.HasIndex(x => new { x.Status, x.CreatedAtUtc });
                e.HasIndex(x => x.ClassSessionId);
                e.HasIndex(x => new { x.EventType, x.CreatedAtUtc });
            });
            builder.Entity<FeeSettlementEvidence>(entity =>
            {
                entity.HasKey(x => x.FeeId);
                entity.Property(x => x.FeeId).ValueGeneratedNever();
                entity.Property(x => x.FileName).HasMaxLength(150).IsRequired();
                entity.Property(x => x.ContentType).HasMaxLength(80).IsRequired();
                entity.Property(x => x.Data).HasColumnType("mediumblob").IsRequired();
                entity.Property(x => x.StatementSnapshotJson).HasColumnType("longtext");
                entity.HasOne<Fee>().WithOne().HasForeignKey<FeeSettlementEvidence>(x => x.FeeId)
                    .OnDelete(DeleteBehavior.Restrict);
            });
            builder.Entity<StudentPaymentEvidence>(entity =>
            {
                entity.HasKey(x => x.FeeId);
                entity.Property(x => x.FeeId).ValueGeneratedNever();
                entity.Property(x => x.FileName).HasMaxLength(150).IsRequired();
                entity.Property(x => x.ContentType).HasMaxLength(80).IsRequired();
                entity.Property(x => x.Data).HasColumnType("mediumblob").IsRequired();
                entity.Property(x => x.UploadedByUserId).HasMaxLength(255).IsRequired();
                entity.HasOne<Fee>().WithOne().HasForeignKey<StudentPaymentEvidence>(x => x.FeeId)
                    .OnDelete(DeleteBehavior.Restrict);
            });
            builder.Entity<Fee>().Property(x => x.SettlementReference).HasMaxLength(80);
            builder.Entity<Fee>().Property(x => x.SettlementCode).HasMaxLength(32);
            builder.Entity<Fee>().HasIndex(x => x.SettlementCode).IsUnique();
            builder.Entity<Fee>().Property(x => x.SettlementGatewayReference).HasMaxLength(200);
            builder.Entity<AuditLog>(entity =>
            {
                entity.Property(x => x.FeeOperation).HasMaxLength(32);
                entity.Property(x => x.ActorUserName).HasMaxLength(256);
                entity.HasIndex(x => new { x.FeeId, x.FeeOperation, x.PaymentId });
            });
            builder.Entity<Faculty>().Property(x => x.Name).HasMaxLength(150).IsRequired();
            builder.Entity<Faculty>().HasIndex(x => x.Name).IsUnique();
            builder.Entity<Department>().Property(x => x.Name).HasMaxLength(150).IsRequired();
            builder.Entity<Department>().HasIndex(x => new { x.FacultyId, x.Name }).IsUnique();
            builder.Entity<Department>().HasOne<Faculty>().WithMany().HasForeignKey(x => x.FacultyId).OnDelete(DeleteBehavior.Restrict);
            builder.Entity<Major>().HasOne<Faculty>().WithMany().HasForeignKey(x => x.FacultyId).OnDelete(DeleteBehavior.Restrict);
            builder.Entity<Teacher>().HasOne<Department>().WithMany().HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
            builder.Entity<Student>().HasOne<Curriculum>().WithMany().HasForeignKey(x => x.CurriculumId).OnDelete(DeleteBehavior.Restrict);
            builder.Entity<Curriculum>().ToTable("Curricula");
            builder.Entity<Curriculum>().HasIndex(x => new { x.MajorId, x.Version }).IsUnique();
            builder.Entity<Curriculum>().HasOne<Major>().WithMany().HasForeignKey(x => x.MajorId).OnDelete(DeleteBehavior.Restrict);
            builder.Entity<CurriculumSubject>().ToTable("CurriculumSubjects");
            builder.Entity<CurriculumSubject>().HasKey(x => new { x.CurriculumId, x.SubjectId });
            builder.Entity<Curriculum>().HasMany(x => x.Subjects).WithOne().HasForeignKey(x => x.CurriculumId);
            builder.Entity<CurriculumSubject>().HasOne<Subject>().WithMany().HasForeignKey(x => x.SubjectId).OnDelete(DeleteBehavior.Restrict);
            builder.Entity<SubjectPrerequisite>().ToTable("SubjectPrerequisites");
            builder.Entity<SubjectPrerequisite>().HasKey(x => new { x.SubjectId, x.RequiredSubjectId });
            builder.Entity<SubjectPrerequisite>().HasOne<Subject>().WithMany().HasForeignKey(x => x.SubjectId).OnDelete(DeleteBehavior.Restrict);
            builder.Entity<SubjectPrerequisite>().HasOne<Subject>().WithMany().HasForeignKey(x => x.RequiredSubjectId).OnDelete(DeleteBehavior.Restrict);
            builder.Entity<GraduationRecord>().HasIndex(x => x.StudentId).IsUnique();
            builder.Entity<GradeCorrectionRequest>().HasIndex(x => new { x.ClassSessionId, x.Status });
            builder.Entity<GradeCorrectionRequest>().HasIndex(x => new { x.StudentScoreId, x.Status });
            builder.Entity<AcademicYear>()
    .Property(x => x.CloseSignature)
    .HasColumnType("longtext");
            builder.Entity<AcademicYear>(entity =>
             {
                 entity.HasKey(x => x.Id);



                 entity.HasMany(x => x.Sessions)
                     .WithOne(x => x.AcademicYearInfo)
                     .HasForeignKey(x => x.AcademicYearId)
                     .OnDelete(DeleteBehavior.Restrict);
             });
            //trong so tinh diem
            builder.Entity<GradeConfiguration>(entity =>
            {
                entity.HasKey(x => x.Id);

                entity.HasIndex(x => x.ClassSessionId)
                      .IsUnique();

                entity.Property(x => x.AttendanceWeight)
                      .HasPrecision(5, 2);

                entity.Property(x => x.QuizWeight)
                      .HasPrecision(5, 2);

                entity.Property(x => x.MidtermWeight)
                      .HasPrecision(5, 2);

                entity.Property(x => x.FinalWeight)
                      .HasPrecision(5, 2);

                entity.HasOne(x => x.ClassSession)
                      .WithOne(x => x.GradeConfiguration)
                      .HasForeignKey<GradeConfiguration>(
                          x => x.ClassSessionId)
                      .OnDelete(DeleteBehavior.Restrict);
            });
            //bao luu
            builder.Entity<StudentLeave>(entity =>
            {
                entity.HasKey(x => x.Id);

                entity.Property(x => x.Reason)
                    .IsRequired()
                    .HasMaxLength(500);

                entity.Property(x => x.Status)
                    .HasConversion<int>();

                entity.HasOne(x => x.Student)
                    .WithMany(x => x.StudentLeaves)
                    .HasForeignKey(x => x.StudentId)
                    .OnDelete(DeleteBehavior.Restrict);
            });
            // =====================================================
            // Student -> Major
            // =====================================================

            builder.Entity<Student>()
                .HasOne(x => x.Major)
                .WithMany(x => x.Students)
                .HasForeignKey(x => x.MajorId)
                .OnDelete(DeleteBehavior.Restrict);

            // =====================================================
            // Subject -> Major
            // =====================================================

            builder.Entity<MajorSubject>()
                .HasKey(x => new { x.MajorId, x.SubjectId });

            builder.Entity<MajorSubject>()
                .HasOne(x => x.Major)
                .WithMany(x => x.MajorSubjects)
                .HasForeignKey(x => x.MajorId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<MajorSubject>()
                .HasOne(x => x.Subject)
                .WithMany(x => x.MajorSubjects)
                .HasForeignKey(x => x.SubjectId)
                .OnDelete(DeleteBehavior.Restrict);


            // =====================================================
            // SubjectYear -> Subject
            // =====================================================

            // =====================================================
            // Fee -> Student
            // =====================================================

            builder.Entity<Fee>()
                .HasOne(x => x.Student)
                .WithMany()
                .HasForeignKey(x => x.StudentId)
                .OnDelete(DeleteBehavior.Restrict);

            // =====================================================
            // Fee -> Subject
            // =====================================================

            builder.Entity<Fee>()
                .HasOne(x => x.Subject)
                .WithMany()
                .HasForeignKey(x => x.SubjectId)
                .OnDelete(DeleteBehavior.Restrict);

            // =====================================================
            // Fee -> Session
            // =====================================================

            builder.Entity<Fee>()
                .HasOne(x => x.Session)
                .WithMany()
                .HasForeignKey(x => x.SessionId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Fee>()
                .HasIndex(x => new
                {
                    x.StudentId,
                    x.SubjectId,
                    x.SessionId
                })
                .IsUnique();

            // =====================================================
            // TuitionRate -> Session
            // =====================================================
            builder.Entity<TuitionRate>()
    .HasOne(x => x.Session)
    .WithMany(x => x.TuitionRates)
    .HasForeignKey(x => x.SessionId)
    .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<TuitionRate>()
                .HasIndex(x => x.SessionId)
                .IsUnique();

            // =====================================================
            // VnPayPayment -> Fee
            // =====================================================

            builder.Entity<VnPayPayment>().Property(x => x.RefundTransactionNo).HasMaxLength(100);
            builder.Entity<VnPayPayment>().HasIndex(x => x.RefundTransactionNo).IsUnique();
            builder.Entity<VnPayPayment>()
                .HasOne(x => x.Fee)
                .WithMany(x => x.VnPayPayments)
                .HasForeignKey(x => x.FeeId)
                .OnDelete(DeleteBehavior.Restrict);

            // =====================================================
            // AssignGrade -> Grade
            // =====================================================

            //builder.Entity<AssignGrade>()
            //    .HasOne(x => x.Grade)
            //    .WithMany(x => x.AssignGrades)
            //    .HasForeignKey(x => x.GradeId)
            //    .OnDelete(DeleteBehavior.SetNull);

            // =====================================================
            // AssignGrade -> Teacher
            // =====================================================

            //builder.Entity<AssignGrade>()
            //    .HasIndex(x => new
            //    {
            //        x.TeacherId,
            //        x.GradeId
            //    })
            //    .IsUnique();

            //builder.Entity<AssignGrade>()
            //    .HasOne(x => x.Teacher)
            //    .WithMany(x => x.AssignGrades)
            //    .HasForeignKey(x => x.TeacherId)
            //    .OnDelete(DeleteBehavior.SetNull);

            // =====================================================
            // Enroll -> Student
            // =====================================================

            builder.Entity<Enroll>()
                .HasOne(x => x.Student)
                .WithMany(x => x.Enrolls)
                .HasForeignKey(x => x.StudentId)
                .OnDelete(DeleteBehavior.Restrict);

            // =====================================================
            // Enroll unique
            // Student + Subject + Session
            // =====================================================

            builder.Entity<Enroll>()
                .HasIndex(x => new
                {
                    x.StudentId,
                    x.SubjectId,
                    x.SessionId
                })
                .IsUnique();

            // =====================================================
            // Enroll -> ClassSession
            // =====================================================

            builder.Entity<Enroll>()
                .HasOne(x => x.ClassSession)
                .WithMany(x => x.Enrolls)
                .HasForeignKey(x => x.ClassSessionId)
                .OnDelete(DeleteBehavior.SetNull);

            // =====================================================
            // Enroll -> Subject
            // =====================================================

            builder.Entity<Enroll>()
                .HasOne(x => x.Subject)
                .WithMany()
                .HasForeignKey(x => x.SubjectId)
                .OnDelete(DeleteBehavior.Restrict);

            // =====================================================
            // Enroll -> Session
            // =====================================================

            builder.Entity<Enroll>()
                .HasOne(x => x.Session)
                .WithMany()
                .HasForeignKey(x => x.SessionId)
                .OnDelete(DeleteBehavior.Restrict);

            // =====================================================
            // TeacherSession
            // =====================================================

            builder.Entity<TeacherSession>()
                .HasIndex(x => new
                {
                    x.TeacherId,
                    x.SessionId
                })
                .IsUnique();

            builder.Entity<TeacherSession>()
                .HasOne(x => x.Teacher)
                .WithMany(x => x.TeacherSessions)
                .HasForeignKey(x => x.TeacherId)
                .OnDelete(DeleteBehavior.SetNull);

            builder.Entity<TeacherSession>()
                .HasOne(x => x.Session)
                .WithMany(x => x.TeacherSessions)
                .HasForeignKey(x => x.SessionId)
                .OnDelete(DeleteBehavior.SetNull);

            // =====================================================
            // GradeSubject
            // =====================================================

            //builder.Entity<GradeSubject>()
            //    .HasKey(x => new
            //    {
            //        x.GradeId,
            //        x.SubjectId
            //    });

            builder.Entity<Attendance>()
            .HasOne(x => x.Schedule)
            .WithMany()
            .HasForeignKey(x => x.ScheduleId)
            .OnDelete(DeleteBehavior.Restrict);

            // =====================================================
            // Attendance unique
            // Một sinh viên chỉ có một kết quả điểm danh
            // trong cùng một lịch học và ngày học
            // =====================================================

            builder.Entity<Attendance>()
                .HasIndex(x => new
                {
                    x.ScheduleId,
                    x.EnrollId,
                    x.Date
                })
                .IsUnique();

            // =====================================================
            // StudentScore
            // =====================================================

            builder.Entity<StudentScore>()
                .HasIndex(x => new
                {
                    x.EnrollId,

                })
                .IsUnique();

            builder.Entity<StudentScore>()
                .HasOne(x => x.Enroll)
                .WithMany(x => x.StudentScores)
                .HasForeignKey(x => x.EnrollId)
                .OnDelete(DeleteBehavior.Cascade);


            // =====================================================
            // AuditLog -> User
            // =====================================================

            builder.Entity<AuditLog>()
                .HasOne(x => x.User)
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);


            // =====================================================
            // Assignment -> ClassSession
            // =====================================================

            builder.Entity<Assignment>()
                .HasOne(x => x.ClassSession)
                .WithMany()
                .HasForeignKey(x => x.ClassSessionId)
                .OnDelete(DeleteBehavior.Restrict);

            // =====================================================
            // Submission -> Assignment
            // =====================================================

            builder.Entity<Submission>()
                .HasOne(x => x.Assignment)
                .WithMany(x => x.Submissions)
                .HasForeignKey(x => x.AssignmentId)
                .OnDelete(DeleteBehavior.Cascade);

            // =====================================================
            // Submission -> Student
            // =====================================================

            builder.Entity<Submission>()
                .HasOne(x => x.Student)
                .WithMany()
                .HasForeignKey(x => x.StudentId)
                .OnDelete(DeleteBehavior.Restrict);

            // =====================================================
            // Student chỉ nộp 1 lần / Assignment
            // =====================================================

            builder.Entity<Submission>()
                .HasIndex(x => new
                {
                    x.AssignmentId,
                    x.StudentId
                })
                .IsUnique();

       
            // ClassSession -> Class
            // =====================================================

            builder.Entity<ClassSession>()
                .HasOne(x => x.Class)
                .WithMany(x => x.ClassSessions)
                .HasForeignKey(x => x.ClassId)
                .OnDelete(DeleteBehavior.Restrict);

            // =====================================================
            // ClassSession -> Subject
            // =====================================================

            builder.Entity<ClassSession>()
                .HasOne(x => x.Subject)
                .WithMany()
                .HasForeignKey(x => x.SubjectId)
                .OnDelete(DeleteBehavior.Restrict);

            // =====================================================
            // ClassSession -> Session
            // =====================================================

            builder.Entity<ClassSession>()
                .HasOne(x => x.Session)
                .WithMany(x => x.ClassSessions)
                .HasForeignKey(x => x.SessionId)
                .OnDelete(DeleteBehavior.Restrict);

            // =====================================================
            // ClassSession -> HomeroomTeacher
            // =====================================================

            builder.Entity<ClassSession>()
                .HasOne(x => x.HomeroomTeacher)
                .WithMany()
                .HasForeignKey(x => x.HomeroomTeacherId)
                .OnDelete(DeleteBehavior.SetNull);

            // =====================================================
            // ClassSession unique
            // Class + Subject + Session
            // =====================================================

            builder.Entity<ClassSession>()
     .HasIndex(x => new
     {
         x.ClassId,
         x.SubjectId,
         x.SessionId
     });
            // =====================================================
            // Schedule -> ClassSession
            // =====================================================

            builder.Entity<Schedule>()
                .HasOne(x => x.ClassSession)
                .WithMany()
                .HasForeignKey(x => x.ClassSessionId)
                .OnDelete(DeleteBehavior.Cascade);

            // =====================================================
            // Schedule -> Subject
            // =====================================================

            builder.Entity<Schedule>()
                .HasOne(x => x.Subject)
                .WithMany()
                .HasForeignKey(x => x.SubjectId)
                .OnDelete(DeleteBehavior.Restrict);

            // =====================================================
            // Schedule -> Teacher
            // =====================================================

            builder.Entity<Schedule>()
                .HasOne(x => x.Teacher)
                .WithMany()
                .HasForeignKey(x => x.TeacherId)
                .OnDelete(DeleteBehavior.Restrict);

            // =====================================================
            // ApplicationUser -> Student
            // =====================================================

            builder.Entity<ApplicationUser>()
                .HasOne(x => x.Student)
                .WithOne()
                .HasForeignKey<ApplicationUser>(x => x.StudentId)
                .OnDelete(DeleteBehavior.SetNull);

            // =====================================================
            // ApplicationUser -> Teacher
            // =====================================================

            builder.Entity<ApplicationUser>()
                .HasOne(x => x.Teacher)
                .WithOne()
                .HasForeignKey<ApplicationUser>(x => x.TeacherId)
                .OnDelete(DeleteBehavior.SetNull);

            // =====================================================
            // SessionSubject -> Session
            // =====================================================

            builder.Entity<SessionSubject>()
                .HasOne(x => x.Session)
                .WithMany()
                .HasForeignKey(x => x.SessionId)
                .OnDelete(DeleteBehavior.Restrict);

            // =====================================================
            // SessionSubject -> Subject
            // =====================================================

            builder.Entity<SessionSubject>()
                .HasOne(x => x.Subject)
                .WithMany()
                .HasForeignKey(x => x.SubjectId)
                .OnDelete(DeleteBehavior.Restrict);

            // =====================================================
            // SessionSubject unique
            // Session + Subject
            // =====================================================

            builder.Entity<SessionSubject>()
                .HasIndex(x => new
                {
                    x.SessionId,
                    x.SubjectId
                })
                .IsUnique();
            ///payment 2
            // =====================================================
            // SePayPayment
            // =====================================================

            builder.Entity<SePayPayment>(entity =>
            {
                // Tên bảng đã tồn tại trong MySQL
                entity.ToTable("sepaypayment");

                entity.HasKey(x => x.Id);
                entity.Property(x => x.RefundTransactionNo).HasMaxLength(100);
                entity.HasIndex(x => x.RefundTransactionNo).IsUnique();

                entity.HasIndex(x => x.OrderInvoiceNumber)
                    .IsUnique();

                entity.Property(x => x.OrderInvoiceNumber)
                    .IsRequired()
                    .HasMaxLength(100);

                entity.Property(x => x.Amount)
                    .HasPrecision(18, 2);

                entity.Property(x => x.Status)
                    .IsRequired()
                    .HasMaxLength(30);

                entity.HasOne(x => x.Fee)
                    .WithMany(x => x.SePayPayments)
                    .HasForeignKey(x => x.FeeId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.Student)
                    .WithMany()
                    .HasForeignKey(x => x.StudentId)
                    .OnDelete(DeleteBehavior.Restrict);
            });
        }
    }
}