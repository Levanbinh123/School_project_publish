namespace SchoolProject.Utilities
{
    /// <summary>
    /// Cấu hình khởi tạo dữ liệu (section "Seed" trong cấu hình).
    /// Mật khẩu Admin KHÔNG được ghi cứng trong mã nguồn: đặt bằng biến môi trường
    /// (Seed__AdminEmail, Seed__AdminPassword) hoặc dotnet user-secrets.
    /// </summary>
    public class SeedSettings
    {
        // true: tự chạy mọi migration còn thiếu khi ứng dụng khởi động.
        // Khi chạy nhiều instance song song nên để false và chạy migration trong bước deploy.
        public bool AutoMigrate { get; set; } = true;

        // Chỉ dùng để tạo tài khoản Admin đầu tiên khi hệ thống CHƯA có Admin nào.
        public string? AdminEmail { get; set; }

        public string? AdminPassword { get; set; }
    }
}
