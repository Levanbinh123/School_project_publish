# Xét trình độ hàng loạt – SchoolProject

## 1. Cài đặt
- Backend: BE_School_Xet_Trinh_Do_Hang_Loat.zip, dựa trên BE_School_SePay_TraCuu_404.zip.
- Frontend: FE_School_Xet_Trinh_Do_Hang_Loat.zip, dựa trên FE_School_Phieu_DoiSoat_PDF.zip.
- Giải nén vào hai thư mục riêng. Sao lưu repo hiện tại và database trước khi thay đổi. Nếu có chỉnh sửa mới hơn trên Git, merge các file liệt kê bên dưới thay vì ghi đè toàn bộ.
- Dùng lệnh build/deploy hiện có trên Render; cấu hình biến môi trường hiện tại, không đưa credentials vào Git. Không có migration mới vì tái sử dụng Students.YearLevel, YearlySessions.IsPromoted, PromotedAt, AuditLogs.
- Backend local: dotnet restore; dotnet build; dotnet test SchoolProject.Tests/SchoolProject.Tests.csproj (cần .NET 8 và NuGet).
- Frontend local: flutter pub get; flutter analyze; flutter build web (cùng --dart-define=API_BASE_URL=... như hiện tại). Deploy BE trước, sau đó FE.

## 2. Chính sách
- Chỉ xét học kỳ hoàn thành mới nhất (thứ tự End, Id), để không ghi đè trình độ hiện tại bằng dữ liệu một kỳ cũ. Chỉ lấy sinh viên chưa xóa và đã nhập học trước/hết ngày kết thúc kỳ.
- Trình độ = min(số năm đào tạo chuẩn, 1 + floor(tín chỉ tích lũy * số năm / tổng tín chỉ chuẩn)).
- Ưu tiên phiên bản chương trình được gán cho sinh viên; số năm chuẩn lấy từ ngành (Curriculum chưa lưu số năm riêng). Nếu không có CurriculumId, dùng cấu hình ngành và danh mục MajorSubjects. Không đếm trùng học phần học lại. Chỉ tính môn trong chương trình, điểm GPA đã chốt >= 1, đăng ký Completed và học kỳ Completed. Không xét điểm từ học kỳ kết thúc sau mốc được chọn.
- Không xét sinh viên bảo lưu, đình chỉ, thôi học, tốt nghiệp. Status 0 của dữ liệu cũ được coi là đang học giống RegistrationService. Không đổi trạng thái tốt nghiệp.
- Thiếu cấu hình, thiếu lịch sử của SV đã ở năm >1, có yêu cầu chỉnh điểm Pending, điểm chưa chốt hoặc trạng thái đăng ký/điểm không nhất quán, học phần đạt nằm ngoài chương trình: đưa vào "Cần kiểm tra" và không cập nhật.
- Chấp nhận xếp lại thấp hơn khi dữ liệu đủ và số tín chỉ thực sự thấp hơn ngưỡng; Admin thấy số lượng giảm trước khi xác nhận. Đây là quyết định triển khai theo xếp trình độ tín chỉ, không phải giảm số năm đã theo học.
- Hệ thống hiện chưa có dữ liệu công nhận/miễn/đổi tín chỉ với cấu trúc riêng; tính theo các điểm đã ghi trong hệ thống, cần bổ sung chính sách nếu có sinh viên chuyển trường/miễn học. Chưa thay đổi luật YearLevel trong RegistrationService: nếu ngành không phân bổ đủ tín chỉ trước ngưỡng, việc chặn đăng ký môn nằm ở năm cao hơn có thể cần điều chỉnh theo quy chế.
- Không khóa các trường hợp lỗi; cho phép sửa dữ liệu và xét lại. Chỉ đánh dấu IsPromoted khi hoàn tất, không còn trường hợp cần kiểm tra. Chạy lại tính mức tuyệt đối nên không cộng năm hai lần.
- Báo cáo là trạng thái xem trước hiện tại, không phải lịch sử từng sinh viên. Xuất Excel trước khi xác nhận nếu cần giữ đối chiếu năm cũ/mới. AuditLogs lưu tổng số thay đổi cùng người và thời điểm xác nhận.

## 3. Demo FE
1. Đăng nhập Admin. Quản lý đào tạo → Học kỳ; tạo hoặc chọn học kỳ có ngày kết thúc đã qua.
2. Đảm bảo lớp hoàn tất/hủy, đăng ký đã xử lý, giảng viên chốt điểm và không còn yêu cầu chỉnh điểm chờ duyệt. Bấm kết thúc học kỳ theo quy trình có sẵn. Nếu chưa đủ điều kiện, dùng thông báo của hệ thống để sửa.
3. Vào Quản lý đào tạo → Xét trình độ. Tab chỉ hiện cho Admin. Chọn học kỳ hoàn thành mới nhất.
4. Kiểm tra 6 số liệu tổng quan và bảng thống kê toàn trường theo khoa, ngành. Nhấn tên khoa/ngành hoặc dùng bộ lọc; chọn 25/50/100 dòng/trang, tìm theo tên hoặc ID sinh viên.
5. Ví dụ một ngành 132 TC/4 năm: sinh viên 32 TC -> năm 1, 33 TC -> năm 2, 66 TC -> năm 3, 99 TC -> năm 4. Dữ liệu phải là điểm đã chốt hợp lệ từ các học kỳ đã hoàn thành. Học lại cùng môn chỉ được tính một lần.
6. Xuất Excel: sheet SinhVien gồm toàn bộ kết quả theo bộ lọc, TheoKhoa và TheoNganh là báo cáo toàn trường. Giới hạn xuất 30.000 dòng, lọc tiếp nếu vượt. Lưu bản xem trước nếu muốn đối chiếu.
7. Tích xác nhận → Xác nhận hàng loạt → xác nhận hộp thoại. Thao tác cập nhật tất cả sinh viên hợp lệ toàn trường, không chỉ bộ lọc đang xem. Các trường hợp cần kiểm tra/không xét bị bỏ qua. Dữ liệu thay đổi sau xem trước sẽ bị từ chối; tải lại trước khi xét.
8. Sau xác nhận, tab tự tải lại; số tăng/giảm trở về 0 với các sinh viên vừa cập nhật. Kiểm tra Quản lý sinh viên: trình độ mới hiển thị tại cột năm. Kiểm tra Audit Logs. Thử xác nhận lại: không tăng thêm.
9. Sửa lỗi dữ liệu nếu có và xét lại cùng kỳ. Nếu kỳ sau đã hoàn thành thì chỉ được xét kỳ mới nhất.

## 4. API (Admin)
GET /api/admin/study-levels/{sessionId}/preview?page=1&pageSize=25&facultyId=...&majorId=...&result=up&search=...
- result: up/down/same/excluded/review; facultyId=0 là chưa phân khoa; các bộ lọc không ảnh hưởng summary toàn trường.
- exportAll=true: xuất tất cả hàng thỏa bộ lọc (tối đa 30.000), gồm cùng token xem trước.
POST /api/admin/study-levels/{sessionId}/confirm
{"previewToken":"token từ GET","confirmAll":true}
Không truyền năm mới từ FE. Backend tính lại trong transaction Serializable, so token toàn bộ danh sách, cập nhật đúng YearLevel theo nhóm tối đa 500 ID/lệnh. Nếu truy vấn bị xung đột, không xác nhận thành công; tải lại và thử lại.

## 5. File thay đổi
BE:
- SchoolProject.Web/Area/Admin/Controller/StudyLevelController.cs
- SchoolProject.Utilities/StudyLevelCalculator.cs
- SchoolProject.Tests/StudyLevelCalculatorTests.cs
FE:
- lib/screens/admin/study_level_screen.dart
- lib/screens/admin/training_management_screen.dart

## 6. Kiểm thử
- Biên dịch C# toàn bộ 6 project sản phẩm bằng Roslyn/.NET 8 với các assembly phụ thuộc đã có: PASS.
- Smoke test thuật toán: 9 mốc tín chỉ, môn trùng/ngoài CTĐT, 1.000 hồ sơ giả lập: PASS.
- EF ToQueryString với MySQL cho truy vấn hồ sơ, đăng ký/điểm và chỉnh điểm: PASS.
- Dart format thành công; chưa có Flutter SDK để build/analyze FE đầy đủ.
- Chưa thực thi API với MySQL thật, chưa đo thời gian xử lý 1.000 hồ sơ trên DB/Render, chưa deploy. Cần kiểm thử với dữ liệu riêng trước khi đưa vào hệ thống chính thức.
