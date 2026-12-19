
using Microsoft.EntityFrameworkCore.Storage;

namespace SchoolProject.Repositories
{
    public interface IUnitOfWork
    {
        IGenericRepository<T> GenericRepository<T>()
            where T : class;

        void Save();

        Task<int> SaveAsync(
            CancellationToken cancellationToken = default);

        Task<IDbContextTransaction> BeginTransactionAsync(
            CancellationToken cancellationToken = default,
            System.Data.IsolationLevel? isolationLevel = null);

        // Khóa hàng (SELECT ... FOR UPDATE) để tuần tự hóa các thao tác đồng thời.
        // CHỈ có tác dụng bên trong transaction và phải được gọi TRƯỚC mọi câu SELECT thường
        // của transaction đó (InnoDB REPEATABLE READ tạo snapshot ở lần đọc thường đầu tiên).
        // Thứ tự khóa thống nhất: ClassSession -> Student -> Fee (tránh deadlock).
        Task LockClassSessionAsync(
            int classSessionId,
            CancellationToken cancellationToken = default);

        Task LockStudentAsync(
            int studentId,
            CancellationToken cancellationToken = default);

        Task LockFeeAsync(
            int feeId,
            CancellationToken cancellationToken = default);
    }
}
