using Microsoft.EntityFrameworkCore.Query;
using SchoolProject.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;

namespace SchoolProject.Repositories
{
   public interface IGenericRepository<T> : IDisposable
        where T : class
    {
        IEnumerable<T> GetAll(
            Expression<Func<T, bool>> filter = null,
            Func<IQueryable<T>, IOrderedQueryable<T>> orderBy = null,
            Func<IQueryable<T>, IIncludableQueryable<T, object>> include = null,
            bool disabledTracking = true
        );

        T GetById(object id);

        Task<T> GetByIdAsync(
            Expression<Func<T, bool>> filter = null,
            Func<IQueryable<T>, IIncludableQueryable<T, object>> include = null,
            bool disabledTracking = true
        );

        void Add(T entity);

        Task<T> AddAsync(T entity);

        void AddRange(List<T> entity);

        void Update(T entity);

        Task<T> UpdateAsync(T entity);

        void Delete(T entity);

        Task<T> DeleteAsync(T entity);

        void DeleteRange(List<T> entityList);

        bool Exists(Expression<Func<T, bool>> filter = null);

        // Phiên bản async: kiểm tra tồn tại / đếm ngay trên database (không nạp dữ liệu về bộ nhớ)
        Task<bool> ExistsAsync(
            Expression<Func<T, bool>>? filter = null,
            CancellationToken cancellationToken = default);

        Task<int> CountAsync(
            Expression<Func<T, bool>>? filter = null,
            CancellationToken cancellationToken = default);

        // Trả về IQueryable để service tự lọc/nhóm/phân trang trên database.
        // Lưu ý: GetAll(...) luôn ToList() ngay, nên GetAll().Where(...) lọc trong bộ nhớ.
        IQueryable<T> Query(bool disabledTracking = true);
        Task<IEnumerable<T>> GetAllAsync(
    Func<IQueryable<T>, IIncludableQueryable<T, object>> include = null,
    Expression<Func<T, bool>> filter = null,
    bool disabledTracking = true);
    }
}