
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace SchoolProject.Repositories
{
    public class UnitOfWork : IUnitOfWork
    {
        private readonly ApplicationDbContext _context;

        public UnitOfWork(ApplicationDbContext context)
        {
            _context = context;
        }

        // Lấy Repository
        public IGenericRepository<T> GenericRepository<T>()
            where T : class
        {
            return new GenericRepository<T>(_context);
        }

        // Lưu dữ liệu đồng bộ (giữ lại để tương thích code cũ)
        public void Save()
        {
            _context.SaveChanges();
        }

        // Lưu dữ liệu bất đồng bộ
        public async Task<int> SaveAsync(
            CancellationToken cancellationToken = default)
        {
            return await _context.SaveChangesAsync(cancellationToken);
        }

        // Bắt đầu Transaction
        public async Task<IDbContextTransaction> BeginTransactionAsync(
            CancellationToken cancellationToken = default,
            System.Data.IsolationLevel? isolationLevel = null)
        {
            return isolationLevel.HasValue
                ? await _context.Database.BeginTransactionAsync(isolationLevel.Value, cancellationToken)
                : await _context.Database.BeginTransactionAsync(cancellationToken);
        }

        // Khóa hàng bằng SELECT ... FOR UPDATE (tên bảng cố định, giá trị được tham số hóa)
        public Task LockClassSessionAsync(
            int classSessionId,
            CancellationToken cancellationToken = default)
        {
            return _context.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT `Id` FROM `ClassSessions` WHERE `Id` = {classSessionId} FOR UPDATE",
                cancellationToken);
        }

        public Task LockStudentAsync(
            int studentId,
            CancellationToken cancellationToken = default)
        {
            return _context.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT `Id` FROM `Students` WHERE `Id` = {studentId} FOR UPDATE",
                cancellationToken);
        }

        public Task LockFeeAsync(
            int feeId,
            CancellationToken cancellationToken = default)
        {
            return _context.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT `Id` FROM `Fees` WHERE `Id` = {feeId} FOR UPDATE",
                cancellationToken);
        }
    }
}
