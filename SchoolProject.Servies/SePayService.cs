
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SchoolProject.Models;
using SchoolProject.Repositories;
using SchoolProject.Utilities;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SchoolProject.Servies
{
    public partial class SePayService : ISePayService
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly SePaySettings _settings;
        private readonly ILogger<SePayService> _logger;

        public SePayService(
            IUnitOfWork unitOfWork,
            IOptions<SePaySettings> options,
            ILogger<SePayService> logger)
        {
            _unitOfWork = unitOfWork;
            _settings = options.Value;
            _logger = logger;
        }

        // =====================================================
        // 1. CREATE PAYMENT
        // =====================================================

        public async Task<string> CreatePayment(
            string userId,
            int feeId)
        {
            // Transaction + khóa hàng Fee: hai yêu cầu "Thanh toán" đồng thời (bấm đúp, hai thiết bị)
            // không thể cùng tạo ra hai hóa đơn Pending cho một khoản học phí.
            // Lệnh khóa phải là câu lệnh ĐẦU TIÊN của transaction.
            await using var transaction =
                await _unitOfWork.BeginTransactionAsync();

            await _unitOfWork.LockFeeAsync(feeId);

            // Tìm sinh viên theo tài khoản đăng nhập
            var student = await _unitOfWork
                .GenericRepository<Student>()
                .GetByIdAsync(
                    filter: x => x.KeyId == userId && !x.IsDeleted
                );

            if (student == null)
                throw new SePayValidationException("Không tìm thấy sinh viên.");

            // Tìm học phí của sinh viên
            var fee = await _unitOfWork
                .GenericRepository<Fee>()
                .GetByIdAsync(
                    filter: x =>
                        x.Id == feeId &&
                        x.StudentId == student.Id
                );

            if (fee == null)
                throw new SePayValidationException("Không tìm thấy học phí.");

            if (fee.Status == "Paid")
                throw new SePayValidationException("Học phí này đã được thanh toán.");

            if (fee.TotalAmount <= 0)
                throw new SePayValidationException("Số tiền thanh toán không hợp lệ.");

            // Kiểm tra lớp có đang mở thanh toán không
            await GetOpenPaymentClassSession(fee);

            // Kiểm tra VNPay đã thanh toán chưa
            var vnPayPaid = _unitOfWork
      .GenericRepository<VnPayPayment>()
      .Exists(x =>
          x.FeeId == fee.Id &&
          x.Status == "Paid"
      );
            if (vnPayPaid)
                throw new SePayValidationException(
                    "Học phí đã được thanh toán qua VNPay."
                );

            // Lấy giao dịch SePay
            var sePayPayments = await _unitOfWork
                .GenericRepository<SePayPayment>()
                .GetAllAsync(
                    filter: x => x.FeeId == fee.Id,
                    disabledTracking: false
                );

            if (sePayPayments.Any(x => x.Status == "Paid"))
                throw new SePayValidationException(
                    "Học phí đã được thanh toán qua SePay."
                );

            var now = DateTime.Now;

            // Tái sử dụng giao dịch Pending còn hạn
            var pendingPayment = sePayPayments
                .Where(x => x.Status == "Pending")
                .OrderByDescending(x => x.CreatedAt)
                .FirstOrDefault();

            if (pendingPayment != null &&
                pendingPayment.Amount == fee.TotalAmount &&
                now - pendingPayment.CreatedAt <
                TimeSpan.FromMinutes(15))
            {
                return pendingPayment.OrderInvoiceNumber;
            }

            // Hết hạn giao dịch cũ
            foreach (var oldPayment in sePayPayments
                .Where(x => x.Status == "Pending"))
            {
                oldPayment.Status = "Expired";

                _unitOfWork
                    .GenericRepository<SePayPayment>()
                    .Update(oldPayment);
            }

            // Tạo mã hóa đơn mới
            var invoiceNumber =
                $"SPF{fee.Id}_{now:yyyyMMddHHmmssfff}_" +
                Guid.NewGuid().ToString("N");

            var payment = new SePayPayment
            {
                FeeId = fee.Id,
                StudentId = student.Id,
                OrderInvoiceNumber = invoiceNumber,
                Amount = fee.TotalAmount,
                Status = "Pending",
                CreatedAt = now
            };

            await _unitOfWork
                .GenericRepository<SePayPayment>()
                .AddAsync(payment);

            await _unitOfWork.SaveAsync();
            await transaction.CommitAsync();

            return invoiceNumber;
        }

        // =====================================================
        // 2. CHECK PAYMENT CLASS SESSION
        // =====================================================

        private async Task<ClassSession>
            GetOpenPaymentClassSession(Fee fee)
        {
            var enrollments = await _unitOfWork
                .GenericRepository<Enroll>()
                .GetAllAsync(
                    include: q => q.Include(x => x.ClassSession),
                    filter: x =>
                        x.StudentId == fee.StudentId &&
                        x.SubjectId == fee.SubjectId &&
                        x.SessionId == fee.SessionId &&
                        x.ClassSessionId != null &&
                        x.Status == EnrollStatus.Registered
                );

            var now = DateTime.Now;

            var validClasses = enrollments
                .Where(x =>
                    x.ClassSession != null &&
                    x.ClassSession.Status ==
                        ClassSessionStatus.PaymentOpen &&
                    x.ClassSession.PaymentStartDate.HasValue &&
                    x.ClassSession.PaymentEndDate.HasValue &&
                    now >= x.ClassSession.PaymentStartDate.Value &&
                    now <= x.ClassSession.PaymentEndDate.Value
                )
                .Select(x => x.ClassSession!)
                .GroupBy(x => x.Id)
                .Select(x => x.First())
                .ToList();

            if (validClasses.Count == 0)
            {
                throw new SePayValidationException(
                    "Không tìm thấy lớp đang trong thời gian thanh toán."
                );
            }

            if (validClasses.Count > 1)
            {
                throw new SePayValidationException(
                    "Sinh viên có nhiều lớp phù hợp. " +
                    "Vui lòng kiểm tra đăng ký."
                );
            }

            return validClasses[0];
        }

        // =====================================================
        // 3. GENERATE CHECKOUT HTML
        // =====================================================

        public async Task<string> GenerateCheckoutHtml(
            string orderInvoiceNumber)
        {
            var payment = await _unitOfWork
                .GenericRepository<SePayPayment>()
                .GetByIdAsync(
                    filter: x =>
                        x.OrderInvoiceNumber == orderInvoiceNumber
                );

            if (payment == null)
                throw new SePayValidationException("Không tìm thấy giao dịch SePay.");

            if (payment.Status != "Pending")
                throw new SePayValidationException(
                    "Giao dịch không còn ở trạng thái chờ thanh toán."
                );

            if (DateTime.Now - payment.CreatedAt >= TimeSpan.FromMinutes(15))
                throw new SePayValidationException("Hóa đơn đã hết hạn. Vui lòng tạo lại.");

            if (payment.Amount <= 0 ||
                payment.Amount != decimal.Truncate(payment.Amount))
            {
                throw new SePayValidationException(
                    "Số tiền thanh toán phải là số nguyên VND hợp lệ."
                );
            }

            if (string.IsNullOrWhiteSpace(_settings.MerchantId) ||
                string.IsNullOrWhiteSpace(_settings.SecretKey) ||
                string.IsNullOrWhiteSpace(_settings.CheckoutUrl))
            {
                throw new Exception(
                    "Cấu hình SePay chưa đầy đủ."
                );
            }

            // =================================================
            // TẠO CALLBACK URL CÓ KÈM MÃ HÓA ĐƠN
            // =================================================

            var successUrl = QueryHelpers.AddQueryString(
                _settings.ReturnUrl,
                new Dictionary<string, string?>
                {
                    ["order_invoice_number"] =
                        payment.OrderInvoiceNumber,
                    ["result"] = "success"
                });

            var errorUrl = QueryHelpers.AddQueryString(
                _settings.ReturnUrl,
                new Dictionary<string, string?>
                {
                    ["order_invoice_number"] =
                        payment.OrderInvoiceNumber,
                    ["result"] = "error"
                });

            var cancelUrl = QueryHelpers.AddQueryString(
                _settings.ReturnUrl,
                new Dictionary<string, string?>
                {
                    ["order_invoice_number"] =
                        payment.OrderInvoiceNumber,
                    ["result"] = "cancel"
                });

            // =================================================
            // CHECKOUT FIELDS
            // =================================================

            var fields = new Dictionary<string, string>
            {
                ["order_amount"] =
                    payment.Amount.ToString(
                        "0",
                        CultureInfo.InvariantCulture
                    ),

                ["merchant"] = _settings.MerchantId,

                ["currency"] = "VND",

                ["operation"] = "PURCHASE",

                ["order_description"] =
                    $"Thanh toan hoc phi {payment.FeeId}",

                ["order_invoice_number"] =
                    payment.OrderInvoiceNumber,

                ["success_url"] = successUrl,

                ["error_url"] = errorUrl,

                ["cancel_url"] = cancelUrl
            };

            // =================================================
            // TẠO CHỮ KÝ HMAC SHA256
            // Thứ tự trường phải đúng theo tài liệu SePay
            // =================================================

            var signatureFields = new[]
            {
                "order_amount",
                "merchant",
                "currency",
                "operation",
                "order_description",
                "order_invoice_number",
                "customer_id",
                "payment_method",
                "success_url",
                "error_url",
                "cancel_url"
            };

            var signatureData = string.Join(
                ",",
                signatureFields
                    .Where(fields.ContainsKey)
                    .Select(key => $"{key}={fields[key]}")
            );

            var signature = GenerateSignature(
                signatureData,
                _settings.SecretKey
            );

            fields["signature"] = signature;

            // =================================================
            // TẠO HTML FORM TỰ ĐỘNG POST SANG SEPAY
            // =================================================

            var html = new StringBuilder();

            html.AppendLine("<!DOCTYPE html>");
            html.AppendLine("<html>");
            html.AppendLine("<head>");
            html.AppendLine(
                "<meta charset='UTF-8'>"
            );
            html.AppendLine(
                "<title>SePay Checkout</title>"
            );
            html.AppendLine("</head>");
            html.AppendLine("<body>");

            html.AppendLine(
                $"<form id='sepayForm' method='POST' " +
                $"action='{System.Net.WebUtility.HtmlEncode(_settings.CheckoutUrl)}'>"
            );

            foreach (var field in fields)
            {
                html.AppendLine(
                    $"<input type='hidden' " +
                    $"name='{System.Net.WebUtility.HtmlEncode(field.Key)}' " +
                    $"value='{System.Net.WebUtility.HtmlEncode(field.Value)}' />"
                );
            }

            html.AppendLine("</form>");

            html.AppendLine(
                "<p>Đang chuyển đến cổng thanh toán SePay...</p>"
            );

            html.AppendLine(
                "<script>document.getElementById('sepayForm').submit();</script>"
            );

            html.AppendLine("</body>");
            html.AppendLine("</html>");

            return html.ToString();
        }

        // =====================================================
        // 4. GENERATE SIGNATURE
        // =====================================================

        private string GenerateSignature(
            string data,
            string secretKey)
        {
            using var hmac = new HMACSHA256(
                Encoding.UTF8.GetBytes(secretKey)
            );

            var hash = hmac.ComputeHash(
                Encoding.UTF8.GetBytes(data)
            );

            return Convert.ToBase64String(hash);
        }

        // =====================================================
        // 5. PROCESS RETURN
        // RETURN KHÔNG TỰ CẬP NHẬT PAID
        // =====================================================

        public async Task<(
            bool Success,
            int FeeId,
            string Message
        )> ProcessReturn(string orderInvoiceNumber)
        {
            if (string.IsNullOrWhiteSpace(orderInvoiceNumber))
            {
                return (
                    false,
                    0,
                    "Không nhận được mã hóa đơn."
                );
            }

            var payment = await _unitOfWork
                .GenericRepository<SePayPayment>()
                .GetByIdAsync(
                    filter: x =>
                        x.OrderInvoiceNumber == orderInvoiceNumber
                );

            if (payment == null)
            {
                return (
                    false,
                    0,
                    "Không tìm thấy giao dịch."
                );
            }

            if (payment.Status == "Paid")
            {
                return (
                    true,
                    payment.FeeId,
                    "Thanh toán thành công."
                );
            }

            return (
                false,
                payment.FeeId,
                "Đã quay lại từ SePay. " +
                "Hệ thống đang xác minh thanh toán. Nếu đã chuyển tiền, vui lòng không thanh toán lại."
            );
        }

        // =====================================================
        // 6. PROCESS IPN
        // =====================================================
        //
        // Nguyên tắc xử lý tiền:
        //  * IPN đã xác thực (secret + CAPTURED/APPROVED + đúng số tiền hóa đơn) nghĩa là
        //    cổng thanh toán ĐÃ thu tiền. Giao dịch luôn được GHI NHẬN, không bao giờ bị bỏ rơi
        //    (trước đây tiền đã thu nhưng bị từ chối và không để lại dấu vết).
        //  * Nếu học phí không thể áp dụng khoản này (đã Paid bằng giao dịch khác, đã Cancelled
        //    cùng lớp, hoặc số tiền học phí đã đổi) thì đánh dấu RefundPending và trả HTTP 200
        //    để SePay ngừng gửi lại; Admin xử lý hoàn tiền.
        //  * Các IPN đồng thời của cùng một học phí được tuần tự hóa bằng khóa hàng Fee.

        public async Task<(bool Success, string Message)> ProcessIpn(
            string requestBody,
            string? secretKey)
        {
            try
            {
                // ---------------------------------------------
                // XÁC THỰC IPN SECRET KEY
                // ---------------------------------------------

                if (string.IsNullOrWhiteSpace(secretKey))
                {
                    return (
                        false,
                        "Request không gửi header X-Secret-Key."
                    );
                }

                if (string.IsNullOrWhiteSpace(_settings.IpnSecretKey))
                {
                    return (
                        false,
                        "Ứng dụng chưa đọc được SePay:IpnSecretKey từ cấu hình."
                    );
                }

                var receivedKey =
                    Encoding.UTF8.GetBytes(secretKey);

                var configuredKey =
                    Encoding.UTF8.GetBytes(_settings.IpnSecretKey);

                if (receivedKey.Length != configuredKey.Length ||
                    !CryptographicOperations.FixedTimeEquals(
                        receivedKey,
                        configuredKey))
                {
                    return (
                        false,
                        "IPN Secret Key không hợp lệ."
                    );
                }

                // ---------------------------------------------
                // ĐỌC JSON
                // ---------------------------------------------

                using var document =
                    JsonDocument.Parse(requestBody);

                var root = document.RootElement;

                var notificationType =
                    GetString(root, "notification_type");

                if (!root.TryGetProperty(
                    "order",
                    out var order))
                {
                    return (
                        false,
                        "IPN không có thông tin order."
                    );
                }

                if (!root.TryGetProperty(
                    "transaction",
                    out var transaction))
                {
                    return (
                        false,
                        "IPN không có thông tin transaction."
                    );
                }

                var invoice =
                    GetString(order, "order_invoice_number");

                if (string.IsNullOrWhiteSpace(invoice))
                {
                    return (
                        false,
                        "Không tìm thấy mã hóa đơn trong IPN."
                    );
                }

                // ---------------------------------------------
                // TÌM GIAO DỊCH (đọc nhanh, chưa khóa)
                // để biết FeeId cần khóa
                // ---------------------------------------------

                var lookup = await _unitOfWork
                    .GenericRepository<SePayPayment>()
                    .GetByIdAsync(
                        filter: x =>
                            x.OrderInvoiceNumber == invoice
                    );

                if (lookup == null)
                {
                    return (
                        false,
                        "Không tìm thấy giao dịch SePay."
                    );
                }

                _logger.LogInformation(
                    "SePay IPN: type={Type}, invoice={Invoice}, status={Status}",
                    notificationType,
                    invoice,
                    lookup.Status);

                // ---------------------------------------------
                // TRANSACTION VOID
                // ---------------------------------------------

                if (notificationType == "TRANSACTION_VOID")
                {
                    return await ApplyVoid(
                        lookup.Id,
                        lookup.FeeId,
                        invoice);
                }

                // ---------------------------------------------
                // CHỈ XỬ LÝ ORDER_PAID
                // ---------------------------------------------

                if (notificationType != "ORDER_PAID")
                {
                    return (
                        false,
                        "Loại thông báo IPN không được hỗ trợ."
                    );
                }

                // ---------------------------------------------
                // IDEMPOTENT: IPN GỬI LẶP
                // ---------------------------------------------

                if (IsSettled(lookup.Status))
                {
                    return (
                        true,
                        "Giao dịch đã được xác nhận trước đó."
                    );
                }

                var orderStatus =
                    GetString(order, "order_status");

                var orderCurrency =
                    GetString(order, "order_currency");

                var transactionStatus =
                    GetString(transaction, "transaction_status");

                var transactionId =
                    GetString(transaction, "transaction_id");

                var paymentMethod =
                    GetString(transaction, "payment_method");

                var orderAmount =
                    GetDecimal(order, "order_amount");

                var transactionAmount =
                    GetDecimal(transaction, "transaction_amount");

                var sePayOrderId =
                    GetString(order, "order_id");

                // ---------------------------------------------
                // KIỂM TRA TRẠNG THÁI / SỐ TIỀN CỦA IPN
                // ---------------------------------------------

                if (orderStatus != "CAPTURED")
                {
                    return (
                        false,
                        "Đơn hàng chưa ở trạng thái CAPTURED."
                    );
                }

                if (transactionStatus != "APPROVED")
                {
                    return (
                        false,
                        "Giao dịch chưa được APPROVED."
                    );
                }

                if (orderCurrency != "VND")
                {
                    return (
                        false,
                        "Đơn hàng không sử dụng VND."
                    );
                }

                if (orderAmount != lookup.Amount ||
                    transactionAmount != lookup.Amount)
                {
                    return (
                        false,
                        "Số tiền IPN không khớp với giao dịch."
                    );
                }

                if (string.IsNullOrWhiteSpace(transactionId))
                {
                    return (
                        false,
                        "Thiếu mã giao dịch từ SePay."
                    );
                }

                return await ApplyPaid(
                    lookup.Id,
                    lookup.FeeId,
                    invoice,
                    sePayOrderId,
                    transactionId,
                    paymentMethod);
            }
            catch (JsonException)
            {
                return (
                    false,
                    "Dữ liệu IPN không phải JSON hợp lệ."
                );
            }
            catch (Exception ex)
            {
                // Không trả ex.Message ra bên ngoài; ghi log đầy đủ để điều tra.
                _logger.LogError(ex, "Lỗi xử lý SePay IPN.");

                return (
                    false,
                    "Lỗi xử lý IPN."
                );
            }
        }

        // =====================================================
        // 6.1 ÁP DỤNG ORDER_PAID
        // =====================================================

        private async Task<(bool Success, string Message)> ApplyPaid(
            int paymentId,
            int feeId,
            string invoice,
            string sePayOrderId,
            string transactionId,
            string paymentMethod)
        {
            await using var dbTransaction =
                await _unitOfWork.BeginTransactionAsync();

            // Khóa học phí TRƯỚC mọi truy vấn thường của transaction
            await _unitOfWork.LockFeeAsync(feeId);

            var payment = await _unitOfWork
                .GenericRepository<SePayPayment>()
                .GetByIdAsync(
                    filter: x => x.Id == paymentId,
                    disabledTracking: false);

            if (payment == null)
            {
                return (
                    false,
                    "Không tìm thấy giao dịch SePay."
                );
            }

            // IPN khác (đến trước) đã xử lý xong
            if (IsSettled(payment.Status))
            {
                return (
                    true,
                    "Giao dịch đã được xác nhận trước đó."
                );
            }

            // Pending: bình thường.
            // Expired: hóa đơn cũ bị thay bằng hóa đơn mới nhưng sinh viên vẫn kịp thanh toán
            // hóa đơn cũ -> tiền đã thu thật nên vẫn phải ghi nhận.
            if (payment.Status != "Pending" &&
                payment.Status != "Expired")
            {
                return (
                    false,
                    "Giao dịch không còn ở trạng thái chờ thanh toán."
                );
            }

            var fee = await _unitOfWork
                .GenericRepository<Fee>()
                .GetByIdAsync(
                    filter: x =>
                        x.Id == payment.FeeId &&
                        x.StudentId == payment.StudentId,
                    disabledTracking: false);

            var now = DateTime.Now;

            // Ghi nhận SỰ KIỆN thu tiền (luôn thực hiện)
            payment.SePayOrderId = sePayOrderId;
            payment.TransactionId = transactionId;
            payment.PaymentMethod = paymentMethod;
            payment.PaidAt = now;

            string? refundReason = null;

            if (fee == null)
            {
                refundReason = "Không tìm thấy học phí tương ứng.";
            }
            else if (fee.Status == "Cancelled")
            {
                refundReason = "Học phí đã bị hủy cùng lớp học phần.";
            }
            else if (fee.Status == "Paid")
            {
                refundReason = "Học phí đã được thanh toán bằng giao dịch khác.";
            }
            else if (fee.TotalAmount != payment.Amount)
            {
                refundReason = "Số tiền học phí đã thay đổi sau khi tạo hóa đơn.";
            }

            if (refundReason == null && fee != null)
            {
                var registrations = await _unitOfWork.GenericRepository<Enroll>()
                    .GetAllAsync(include: q => q.Include(x => x.ClassSession),
                        filter: x => x.StudentId == fee.StudentId &&
                            x.SubjectId == fee.SubjectId && x.SessionId == fee.SessionId &&
                            x.Status == EnrollStatus.Registered);
                if (!registrations.Any(x => x.ClassSession != null &&
                    x.ClassSession.Status == ClassSessionStatus.PaymentOpen &&
                    x.ClassSession.PaymentStartDate.HasValue &&
                    x.ClassSession.PaymentEndDate.HasValue &&
                    now >= x.ClassSession.PaymentStartDate.Value &&
                    now <= x.ClassSession.PaymentEndDate.Value))
                    refundReason = "Thanh toán đến sau thời hạn hoặc đăng ký không còn hiệu lực.";
            }

            if (refundReason == null && fee != null)
            {
                payment.Status = "Paid";

                fee.Status = "Paid";
                fee.PaymentMethod = "SEPAY";
                fee.TransactionId = transactionId;
                fee.PaidAt = now;
                fee.FundsStatus = "Held";

                await _unitOfWork.SaveAsync();
                await dbTransaction.CommitAsync();

                return (
                    true,
                    "Thanh toán SePay thành công. Học phí đã được cập nhật."
                );
            }

            // Tiền đã thu nhưng không áp dụng được cho học phí -> chờ hoàn tiền
            payment.Status = "RefundPending";

            if (fee != null &&
                fee.Status == "Cancelled" &&
                fee.FundsStatus == "NotReceived")
            {
                fee.FundsStatus = "RefundPending";
            }

            await _unitOfWork.SaveAsync();
            await dbTransaction.CommitAsync();

            _logger.LogError(
                "SePay IPN: ĐÃ THU TIỀN nhưng không áp dụng được cho học phí, cần hoàn tiền. " +
                "Invoice={Invoice}, TransactionId={TransactionId}, FeeId={FeeId}, Lý do: {Reason}",
                invoice,
                transactionId,
                feeId,
                refundReason);

            return (
                true,
                "Đã ghi nhận giao dịch nhưng không áp dụng được cho học phí " +
                $"({refundReason}). Giao dịch được đánh dấu chờ hoàn tiền."
            );
        }

        // =====================================================
        // 6.2 ÁP DỤNG TRANSACTION_VOID
        // =====================================================

        private async Task<(bool Success, string Message)> ApplyVoid(
            int paymentId,
            int feeId,
            string invoice)
        {
            await using var dbTransaction =
                await _unitOfWork.BeginTransactionAsync();

            await _unitOfWork.LockFeeAsync(feeId);

            var payment = await _unitOfWork
                .GenericRepository<SePayPayment>()
                .GetByIdAsync(
                    filter: x => x.Id == paymentId,
                    disabledTracking: false);

            if (payment == null)
            {
                return (
                    false,
                    "Không tìm thấy giao dịch SePay."
                );
            }

            if (payment.Status == "Voided" || payment.Status == "Refunded")
            {
                return (
                    true,
                    "Giao dịch đã bị hủy trước đó."
                );
            }

            var previousStatus = payment.Status;

            payment.Status = "Voided";

            // Trước đây: giao dịch đã Paid thì IPN VOID bị bỏ qua, học phí vẫn Paid dù tiền đã
            // bị cổng thanh toán hủy. Nay hoàn tác học phí nếu tiền còn ở trạng thái Held.
            if (previousStatus == "Paid")
            {
                var fee = await _unitOfWork
                    .GenericRepository<Fee>()
                    .GetByIdAsync(
                        filter: x =>
                            x.Id == payment.FeeId &&
                            x.StudentId == payment.StudentId,
                        disabledTracking: false);

                if (fee != null &&
                    fee.Status == "Paid" &&
                    fee.TransactionId == payment.TransactionId)
                {
                    if (fee.FundsStatus == "Held")
                    {
                        fee.Status = "Unpaid";
                        fee.FundsStatus = "NotReceived";
                        fee.PaymentMethod = null;
                        fee.TransactionId = null;
                        fee.PaidAt = null;

                        _logger.LogWarning(
                            "SePay VOID: đã hoàn tác học phí {FeeId} về Unpaid. Invoice={Invoice}",
                            fee.Id,
                            invoice);
                    }
                    else
                    {
                        _logger.LogError(
                            "SePay VOID: giao dịch đã Paid nhưng tiền học phí {FeeId} " +
                            "không còn ở trạng thái Held ({FundsStatus}). Cần đối soát thủ công. " +
                            "Invoice={Invoice}",
                            fee.Id,
                            fee.FundsStatus,
                            invoice);
                    }
                }
            }

            await _unitOfWork.SaveAsync();
            await dbTransaction.CommitAsync();

            return (
                true,
                "Giao dịch đã bị hủy."
            );
        }

        private static bool IsSettled(string status)
        {
            return status == "Paid" ||
                   status == "RefundPending" ||
                   status == "Refunded";
        }

        // =====================================================
        // 7. JSON HELPER
        // =====================================================

        private static string GetString(
            JsonElement element,
            string propertyName)
        {
            if (!element.TryGetProperty(
                propertyName,
                out var property))
            {
                return string.Empty;
            }

            if (property.ValueKind == JsonValueKind.String)
            {
                return property.GetString() ?? string.Empty;
            }

            if (property.ValueKind == JsonValueKind.Number)
            {
                return property.ToString();
            }

            return string.Empty;
        }

        private static decimal GetDecimal(
            JsonElement element,
            string propertyName)
        {
            if (!element.TryGetProperty(
                propertyName,
                out var property))
            {
                return 0;
            }

            if (property.ValueKind == JsonValueKind.Number &&
                property.TryGetDecimal(out var number))
            {
                return number;
            }

            if (property.ValueKind == JsonValueKind.String &&
                decimal.TryParse(
                    property.GetString(),
                    NumberStyles.Any,
                    CultureInfo.InvariantCulture,
                    out var stringNumber))
            {
                return stringNumber;
            }

            return 0;
        }
    }
}
