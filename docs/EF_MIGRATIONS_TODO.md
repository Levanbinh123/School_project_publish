# Các thay đổi cần migration / thiết kế (CHƯA áp dụng vào mã)

Các mục dưới đây **đổi schema** nên không thể đưa vào bản vá một cách an toàn khi chưa có `dotnet ef`
(nếu thêm vào model mà chưa có migration, EF sẽ truy vấn cột chưa tồn tại và ứng dụng lỗi).
Làm theo thứ tự: sửa model → `dotnet ef migrations add HardenForProduction` → **đọc kỹ file migration sinh ra**
→ thử trên bản sao dữ liệu → `dotnet ef migrations script --idempotent` để chạy trên production.

```bash
dotnet ef migrations add HardenForProduction --project SchoolProject.Repositories --startup-project SchoolProject.Web
dotnet ef migrations script --idempotent --project SchoolProject.Repositories --startup-project SchoolProject.Web -o deploy.sql
```

## 0. Sửa dữ liệu cũ (không cần migration — chạy ngay)

`Students.Status` được thêm bằng migration `AddStudentLeave` với `defaultValue: 0`, trong khi enum bắt đầu từ
`Studying = 1`. Sinh viên tạo trước migration đó đang có `Status = 0` (không phải giá trị hợp lệ):

```sql
SELECT COUNT(*) FROM Students WHERE Status = 0;
UPDATE Students SET Status = 1 WHERE Status = 0 AND IsDeleted = 0;   -- 1 = Studying
```

(Bản vá chỉ chặn đăng ký với các trạng thái xấu tường minh nên `Status = 0` vẫn đăng ký được, nhưng báo cáo/lọc
theo trạng thái sẽ sai nếu không sửa.)

## 1. Độ chính xác tiền tệ

Hiện `Fee.Amount/LateFee/PricePerCredit/TotalAmount`, `TuitionRate.PricePerCredit`, `VnPayPayment.Amount` là
`decimal(65,30)` (mặc định của Pomelo). `SePayPayment.Amount` đã là `(18,2)`.

```csharp
builder.Entity<Fee>(e =>
{
    e.Property(x => x.PricePerCredit).HasPrecision(18, 2);
    e.Property(x => x.Amount).HasPrecision(18, 2);
    e.Property(x => x.LateFee).HasPrecision(18, 2);
    e.Property(x => x.TotalAmount).HasPrecision(18, 2);
});
builder.Entity<TuitionRate>().Property(x => x.PricePerCredit).HasPrecision(18, 2);
builder.Entity<VnPayPayment>().Property(x => x.Amount).HasPrecision(18, 2);
```

## 2. Khoá lạc quan (chống ghi đè mất dữ liệu)

`GenericRepository.Update()` đánh dấu **mọi cột** là Modified và model chưa có token đồng thời nào, nên hai người
sửa cùng một bản ghi sẽ ghi đè nhau. Bản vá đã dùng khoá hàng (`SELECT … FOR UPDATE`) cho đăng ký học phần và thanh
toán; phần còn lại nên dùng token đồng thời. Cách độc lập với nhà cung cấp CSDL:

```csharp
public interface IConcurrencyVersioned { Guid ConcurrencyStamp { get; set; } }

public class Fee : IConcurrencyVersioned
{
    // ...
    [ConcurrencyCheck]
    public Guid ConcurrencyStamp { get; set; } = Guid.NewGuid();
}

// ApplicationDbContext
public override int SaveChanges(bool acceptAllChangesOnSuccess)
{ Touch(); return base.SaveChanges(acceptAllChangesOnSuccess); }

public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken ct = default)
{ Touch(); return base.SaveChangesAsync(acceptAllChangesOnSuccess, ct); }

private void Touch()
{
    foreach (var e in ChangeTracker.Entries<IConcurrencyVersioned>()
                                   .Where(x => x.State == EntityState.Modified))
        e.Entity.ConcurrencyStamp = Guid.NewGuid();
}
```

Áp dụng trước cho: `Fee`, `ClassSession`, `StudentScore`, `Enroll`. `DbUpdateConcurrencyException` đã được
`GlobalExceptionHandler` trả về HTTP 409. Cột mới cần giá trị mặc định cho hàng cũ (migration sinh `Guid.Empty`;
nên thêm bước `UPDATE … SET ConcurrencyStamp = UUID()`).

## 3. Chỉ mục (kiểm tra bằng `EXPLAIN` trước khi áp dụng)

```csharp
builder.Entity<Enroll>().HasIndex(x => new { x.ClassSessionId, x.Status });   // đếm sĩ số
builder.Entity<ClassSession>().HasIndex(x => new { x.SessionId, x.Status });   // danh sách lớp mở đăng ký
builder.Entity<Fee>().HasIndex(x => new { x.Status, x.FundsStatus });          // báo cáo học phí
builder.Entity<SePayPayment>().HasIndex(x => new { x.FeeId, x.Status });       // tìm giao dịch Pending
builder.Entity<Student>().HasIndex(x => x.KeyId);                              // mọi API sinh viên tra theo KeyId
```

## 4. Trạng thái dạng chuỗi → enum (không đổi kiểu cột)

`Fee.Status`, `Fee.FundsStatus`, `SePayPayment.Status`, `VnPayPayment.Status` đang là chuỗi viết tay rải rác
(đã từng lệch nhau: tài liệu nói `Pending/Paid/Failed/Refunded` nhưng mã dùng thêm `Expired/Voided/RefundPending`).

```csharp
public enum FeeStatus { Unpaid, Pending, Paid, Overdue, Cancelled }
builder.Entity<Fee>().Property(x => x.Status).HasConversion<string>();   // DB vẫn lưu "Unpaid", "Paid"…
```

## 5. Soft-delete bằng bộ lọc toàn cục

Chỉ vài service tự lọc `!IsDeleted`; `RegistrationService`, `SePayService`… không lọc.

```csharp
builder.Entity<Student>().HasQueryFilter(x => !x.IsDeleted);
// màn hình quản trị cần xem cả bản ghi đã xoá: .IgnoreQueryFilters()
```

## 6. `AuditLog.UserId` cho phép null

Hiện là khoá ngoại bắt buộc nên **sự kiện hệ thống** (IPN thanh toán, tác vụ nền) không ghi được vào bảng.
Đổi thành `string? UserId` rồi cho `AuditService` ghi cả sự kiện không có người dùng.

## 7. Thời gian: thống nhất một quy ước

Mã dùng `DateTime.Now` (46 chỗ) lẫn `DateTime.UtcNow` (3 chỗ). Bản vá giữ `DateTime.Now` và đặt `TZ=Asia/Ho_Chi_Minh`
cho container. Về lâu dài: lưu UTC, inject `TimeProvider` (có sẵn trong .NET 8) và chuyển sang giờ Việt Nam
(`Asia/Ho_Chi_Minh`) chỉ ở tầng hiển thị.

## 8. Học phí: ràng buộc duy nhất (StudentId, SubjectId, SessionId)

Mỗi sinh viên chỉ có một dòng `Fee` cho một môn trong một học kỳ. Sau khi lớp bị hủy và đã hoàn tiền
(`FundsStatus = Refunded`) sinh viên **không thể** đăng ký lại môn đó trong cùng học kỳ vì dòng `Fee` cũ không dùng
lại được. Cách xử lý đúng là thêm cột `Attempt` (hoặc bảng lịch sử) vào khoá duy nhất — cần quyết định nghiệp vụ.
