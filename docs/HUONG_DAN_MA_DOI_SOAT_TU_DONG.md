# Mã phiếu đối soát tự động

Giữ nguyên 3 role Admin, Teacher, Student. Kế thừa minh chứng sinh viên, tra cứu trực tiếp SePay, lịch sử Admin, khóa đồng thời, báo cáo và nghiệp vụ hoàn tiền của phiên bản trước.

## Phân biệt ba mã

| Trường | Nguồn | Ví dụ minh họa |
|---|---|---|
| Mã phiếu đối soát (SettlementCode) | Hệ thống cấp khi xác nhận thành công | DS-20261219-000125 |
| Mã giao dịch SePay đã đối chiếu (SettlementGatewayReference) | transaction_id từ REST API SePay, đối chiếu chính xác với giao dịch đã ghi nhận | TX-123 |
| Mã chứng từ ngân hàng / phiếu thu (SettlementReference) | Admin đọc từ chứng từ thực tế | BANK-123 |

Mã phiếu có dạng DS-yyyyMMdd-ID khoản học phí (ID đệm tối thiểu 6 chữ số). Ngày lấy cùng thời điểm lưu TransferredAt của server, ID là khóa chính Fee, không phải số thứ tự theo ngày. Khóa hàng và unique index đảm bảo một khoản chỉ cấp một mã khi xác nhận; không dùng MAX+1. Mã không thay cho biên lai/sao kê của ngân hàng và không tự phát sinh khi sinh viên chỉ thanh toán.

## Quy trình

1. Admin > Quản lý học phí > Chờ đối soát > Đối soát.
2. Kiểm tra thông tin học phí, giao dịch, minh chứng sinh viên (nếu có), sao kê/phiếu thu thực tế.
3. Nếu SePay: chọn tra cứu trực tiếp ở giao dịch đã thanh toán. Khi kết quả Matched đầy đủ về trạng thái, số tiền, mã transaction_id và VND, hệ thống tự hiển thị mã SePay đã xác minh, không cần nhập lại. Mã chứng từ ngân hàng có thể nhập thêm nếu có.
4. Nếu chưa có mã khớp chính xác (thiếu trường transaction_id, API không khả dụng...) hoặc không phải SePay, nhập mã của chứng từ thực tế. Khi SePay trả về sai lệch rõ ràng hoặc trạng thái cần xử lý, không thể xác nhận đối soát; phải giải quyết nguyên nhân trước.
5. Nhập số tiền thực nhận, đính kèm chứng từ độc lập PNG/JPG/JPEG/PDF tối đa 2 MiB, đánh dấu đã kiểm tra và xác nhận. Minh chứng sinh viên không thay cho chứng từ Admin. Backend tra cứu lại SePay khi xác nhận và tái kiểm tra dữ liệu nội bộ dưới khóa.
6. Sau khi lưu thành công, mở chi tiết hoặc màn Đối soát để thấy mã phiếu, mã giao dịch SePay (nếu khớp), mã ngân hàng (nếu có), chứng từ, người và thời điểm xác nhận. Có thể tìm theo các mã ở danh sách học phí.
7. Nếu hai Admin cùng xác nhận, chỉ giao dịch đầu tiên thành công; người thứ hai nhận lỗi đã xử lý hoặc khoản thu thay đổi, tải lại để xem kết quả và lịch sử.

Không tự chuyển tiền, hoàn tiền, tạo biên lai ngân hàng hoặc coi mã Checkout là bằng chứng tiền đã vào ngân hàng. Các khoản đã đối soát trước migration giữ mã chứng từ cũ; không hồi tố mã phiếu/mã SePay, hiển thị chưa cấp cho dữ liệu cũ.

## Nâng cấp

Sao lưu database; dùng cả BE lẫn FE bản này. Cấu hình ConnectionStrings__DefaultConnection, Jwt__Key, Jwt__Issuer, Jwt__Audience và các cấu hình SePay theo hướng dẫn trước. Từ thư mục BE:

```powershell
dotnet ef database update --project SchoolProject.Repositories --startup-project SchoolProject.Web
dotnet run --project SchoolProject.Web
```

Migration 20261219140000_AddSettlementCodeAndGatewayReference chỉ bổ sung hai cột nullable và unique index cho mã phiếu. Không xóa dữ liệu. Không cần chạy migrations add. Khởi động lại FE (flutter pub get, flutter run -d chrome) theo cấu hình URL API đã dùng.

## Kiểm tra

- SePay trả transaction_id khớp: nhập số tiền, tệp chứng từ, tick xác nhận; bỏ trống mã chứng từ ngân hàng, lưu, kiểm tra hai mã.
- SePay chỉ khớp đơn hoặc API không khả dụng: bắt buộc nhập mã chứng từ thực tế; thử bỏ trống để kiểm tra chặn lưu. Không nhập mã minh họa giả.
- Giao dịch sai số tiền: không xác nhận; xử lý sai lệch.
- Tiền mặt: vẫn phải có mã phiếu thu; khi đối soát thành công được cấp mã phiếu nội bộ.
- Hai tài khoản Admin cùng mở khoản chưa đối soát, xác nhận gần đồng thời: kiểm tra chỉ một thao tác thành công, một mã và một người xác nhận.
- Dữ liệu cũ: không đổi mã chứng từ cũ, không phát sinh mã phiếu mới.
- Đã xác nhận: thử tải lại, tìm theo mã và xác nhận lại; không cấp mã thứ hai.

Đã kiểm tra ngoại tuyến biên dịch 6 project BE bằng Roslyn/.NET 8, sinh SQL migration MySQL, quy tắc cấp mã (10.000 ID song song), quy tắc mã SePay và DTO, kiểm tra hồi quy nghiệp vụ/chứng từ/phân quyền, Dart model và các kiểm tra model. Chưa chạy tích hợp MySQL thực tế, SePay merchant thực tế, full Flutter build/test hoặc triển khai. Cần thực hiện kiểm thử thủ công trên môi trường dự án.
