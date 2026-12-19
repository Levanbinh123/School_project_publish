# Bổ sung tra cứu lại SePay khi mã đơn trả HTTP 404

Bản này kế thừa đầy đủ phiếu đối soát PDF A4, mã nội bộ tự sinh, chứng từ/thông tin Admin, khóa đồng thời, nghiệp vụ hoàn tiền và 3 role Admin/Teacher/Student. Không thêm bảng/cột, không có migration mới, không cần đổi Frontend đang dùng bản phiếu PDF.

## Quy trình
1. Nếu hệ thống đã có SePayOrderId hợp lệ, tra chi tiết đúng mã đơn trước, dùng API GET ở cùng môi trường Checkout.
2. Chỉ khi mã đơn chưa lưu hoặc API chi tiết trả 404 mới tìm qua API danh sách đơn với từ khóa OrderInvoiceNumber. Không chuyển qua môi trường Merchant khác, không đổi khóa, không thử mã suy đoán.
3. Chỉ chấp nhận đúng mã hóa đơn nội bộ (so sánh chính xác, không chấp nhận trùng gần đúng). Kiểm tra tối đa 5 trang x 50 dòng, cùng giới hạn 12 giây tổng, tối đa 512 KiB mỗi phản hồi; chỉ nếu danh sách đã kết thúc và có duy nhất một kết quả mới tra chi tiết mã đó. Trùng hóa đơn hoặc chưa duyệt được đầy đủ danh sách thì yêu cầu kiểm tra thêm, không thể xác nhận đối soát.
4. Đối chiếu lại mã hóa đơn, mã đơn trong dữ liệu chi tiết, số tiền học phí và giao dịch, VND, trạng thái CAPTURED và duy nhất một thanh toán APPROVED.
5. Nếu mã tìm lại khác mã đã lưu, chỉ báo khớp khi transaction_id từ SePay khớp chính xác với mã IPN của khoản thu đã ghi nhận. Nếu thiếu hoặc khác mã giao dịch, hoặc chưa có đủ dữ liệu xác minh, hệ thống không coi là khớp; trường hợp này bị chặn đối soát. Không giả định trường id là transaction_id.
6. Không tự cập nhật SePayOrderId, Paid, trạng thái quỹ hay tự xác nhận. Khi xác nhận, Backend tra cứu lại và kiểm tra lại cả mã hóa đơn/mã đơn nội bộ/số tiền/mã giao dịch dưới khóa DB. Nhật ký lưu phương thức tra cứu và mã đơn nội bộ/SePay. Nếu cả hai cách không tìm thấy, giữ nguyên chặn, không cho bỏ qua bằng mã chứng từ giả.
7. HTTP 401/403 và dữ liệu chi tiết đã trả nhưng không khớp không kích hoạt tìm lại. Lỗi khi tìm lại sau 404 cũng không làm mất chặn đối soát.

## Cập nhật và kiểm tra
- Dùng Backend mới. Giữ Frontend bản phiếu đối soát PDF đã nhận; không cần build lại FE.
- Sao lưu cấu hình/DB. Giữ nguyên ConnectionStrings, Jwt và SePay cấu hình đúng môi trường.
- Từ thư mục Backend:
```powershell
dotnet restore SchoolProject.Web/SchoolProject.Web.csproj
dotnet build SchoolProject.Web/SchoolProject.Web.csproj
dotnet run --project SchoolProject.Web
```
Nếu database chưa cập nhật đến migration bản PDF/và các bản trước, chạy database update như bình thường; bản sửa này không tạo thêm migration.
- Admin > Quản lý học phí > mở lại khoản bị lỗi > Tra cứu lại SePay.
- Nếu tìm được chính xác thì kết quả và mô tả hiển thị phía dưới; vẫn phải kiểm tra chứng từ thực tế, không chuyển tiền. Nếu cả hai không tìm thấy, hãy kiểm tra cùng Merchant ID, đúng môi trường Sandbox/Production, thử tạo và thanh toán một đơn Sandbox mới để chẩn đoán. Không phát sinh tiền thật trong Sandbox. Không gửi Secret Key.
- Trường hợp hóa đơn trùng, mã giao dịch khác, thiếu mã giao dịch khi mã đơn khác, hoặc số tiền sai: phải bị chặn.

## Kiểm thử
Đã biên dịch ngoại tuyến cả 6 project BE và chạy bộ kiểm thử HTTP giả lập cho lỗi 404, tìm trên nhiều trang, hóa đơn trùng/gần giống/không có, thiếu/sai mã giao dịch, sai tiền, đơn hủy, lỗi xác thực và tra cứu bình thường. Kiểm tra hồi quy quy tắc đối soát, mã phiếu và phân quyền. Chưa gửi request SePay bằng Merchant thực tế hoặc chạy MySQL/Flutter trên máy người dùng. Không thể bảo đảm đơn Sandbox cũ thật sự tồn tại trên SePay.
