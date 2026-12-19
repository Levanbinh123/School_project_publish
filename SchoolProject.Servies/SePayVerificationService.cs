using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SchoolProject.Models;
using SchoolProject.Repositories;
using SchoolProject.Utilities;
using SchoolProject.ViewModels;

namespace SchoolProject.Servies;

// Read-only server-side REST calls to the exact SePay Payment Gateway hosts.
public sealed class SePayVerificationService(HttpClient http, IUnitOfWork uow, IOptions<SePaySettings> options)
{
    private const int MaxResponseBytes = 512 * 1024;
    public static (string Host, string Environment)? ResolveEndpoint(string checkoutUrl)
    {
        if (!Uri.TryCreate(checkoutUrl, UriKind.Absolute, out var uri) || uri.Scheme != "https" ||
            !uri.IsDefaultPort || !string.IsNullOrEmpty(uri.UserInfo)) return null;
        return uri.Host.ToLowerInvariant() switch
        {
            "pay.sepay.vn" => ("https://pgapi.sepay.vn", "Production"),
            "pay-sandbox.sepay.vn" => ("https://pgapi-sandbox.sepay.vn", "Sandbox"),
            _ => null
        };
    }

    private static bool ValidOrderId(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= 120 &&
        value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    // A fresh check immediately before confirmation, never during a locked DB transaction.
    public async Task<SePayVerificationViewModel?> VerifyForSettlementAsync(int feeId, CancellationToken cancellationToken)
    {
        var fee = await uow.GenericRepository<Fee>().GetByIdAsync(f => f.Id == feeId);
        if (fee == null || fee.PaymentMethod != "SEPAY" || !TuitionPolicy.CanReconcile(fee))
            return null; // Existing confirmation policy handles these cases.
        var payments = await uow.GenericRepository<SePayPayment>().Query()
            .Where(p => p.FeeId == feeId && p.StudentId == fee.StudentId &&
                p.Status == "Paid" && p.TransactionId == fee.TransactionId)
            .Select(p => p.Id).Take(2).ToListAsync(cancellationToken);
        if (payments.Count != 1) return null; // Existing internal review rejects ambiguity.
        return await VerifyAsync(feeId, payments[0], cancellationToken);
    }

    public async Task<SePayVerificationViewModel?> VerifyAsync(int feeId, int paymentId, CancellationToken cancellationToken)
    {
        var fee = await uow.GenericRepository<Fee>().GetByIdAsync(f => f.Id == feeId);
        if (fee == null) return null;
        var payment = await uow.GenericRepository<SePayPayment>().GetByIdAsync(p =>
            p.Id == paymentId && p.FeeId == feeId && p.StudentId == fee.StudentId);
        if (payment == null) return null;
        var settings = options.Value;
        var endpoint = ResolveEndpoint(settings.CheckoutUrl);
        var result = SePayGatewayReviewPolicy.Initial(fee, payment, endpoint?.Environment ?? "Chưa cấu hình");
        if (endpoint == null || string.IsNullOrWhiteSpace(settings.MerchantId) || string.IsNullOrWhiteSpace(settings.SecretKey))
            return result with { Message = "Chưa cấu hình Merchant ID, Secret Key hoặc Checkout URL SePay hợp lệ." };

        // Do not hold database locks while waiting on SePay. The endpoint is a read-only check, not a payment transition.
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(TimeSpan.FromSeconds(12));
        var auth = Convert.ToBase64String(Encoding.UTF8.GetBytes(settings.MerchantId + ":" + settings.SecretKey));
        async Task<JsonDocument> Fetch(string path)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, endpoint.Value.Host + path);
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", auth);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cts.Token);
            if (!response.IsSuccessStatusCode)
                throw new HttpRequestException("SePay HTTP error", null, response.StatusCode);
            if (response.Content.Headers.ContentLength > MaxResponseBytes)
                throw new JsonException("SePay response too large");
            using var stream = await response.Content.ReadAsStreamAsync(cts.Token);
            using var buffer = new MemoryStream();
            var chunk = new byte[8192];
            int read;
            while ((read = await stream.ReadAsync(chunk.AsMemory(), cts.Token)) > 0)
            {
                if (buffer.Length + read > MaxResponseBytes) throw new JsonException("SePay response too large");
                buffer.Write(chunk, 0, read);
            }
            return JsonDocument.Parse(buffer.ToArray(), new JsonDocumentOptions { MaxDepth = 32 });
        }
        async Task<SePayVerificationViewModel> ReadDetail(string orderId, bool recoveredAfter404)
        {
            using var detail = await Fetch("/v1/order/detail/" + Uri.EscapeDataString(orderId));
            if (!detail.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object)
                return result with { Status = recoveredAfter404 ? "ReviewRequired" : "Inconclusive",
                    Message = "SePay trả dữ liệu chi tiết không hợp lệ." };
            var check = SePayGatewayReviewPolicy.Compare(fee, payment, endpoint.Value.Environment,
                orderId, data, recoveredAfter404) with { LookupMethod = result.LookupMethod };
            return recoveredAfter404 && check.RemoteOrderId == payment.SePayOrderId
                ? check with { Message = "Đã tìm lại theo mã hóa đơn. " + check.Message } : check;
        }
        try
        {
            bool recoveredAfter404 = false;
            var orderId = payment.SePayOrderId;
            if (!string.IsNullOrWhiteSpace(orderId))
            {
                result = result with { LookupMethod = "OrderId" };
                if (!ValidOrderId(orderId))
                    return result with { Status = "Inconclusive", Message = "Mã đơn SePay chưa hợp lệ." };
                try
                {
                    // A successful detail response, even a mismatch, is never replaced by a different order.
                    return await ReadDetail(orderId, false);
                }
                catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
                {
                    recoveredAfter404 = true;
                }
            }

            // Only on a missing ID or an explicit HTTP 404, look up the exact invoice.
            // Inspect bounded pages to prove uniqueness, not a fuzzy first hit.
            result = result with { LookupMethod = recoveredAfter404 ? "InvoiceAfter404" : "Invoice" };
            if (string.IsNullOrWhiteSpace(payment.OrderInvoiceNumber) || payment.OrderInvoiceNumber.Length > 200 ||
                payment.OrderInvoiceNumber.Any(char.IsControl))
                return result with { Status = recoveredAfter404 ? "ReviewRequired" : "Inconclusive",
                    Message = "Không có mã hóa đơn nội bộ hợp lệ để tra cứu." };

            string? foundOrderId = null;
            int matchCount = 0;
            bool complete = false;
            const int maxPages = 5;
            for (int page = 1; page <= maxPages; page++)
            {
                using var list = await Fetch("/v1/order?per_page=50&page=" + page.ToString(System.Globalization.CultureInfo.InvariantCulture) +
                    "&q=" + Uri.EscapeDataString(payment.OrderInvoiceNumber));
                var root = list.RootElement;
                if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("data", out var orders) ||
                    orders.ValueKind != JsonValueKind.Array || !root.TryGetProperty("meta", out var meta) ||
                    meta.ValueKind != JsonValueKind.Object || !meta.TryGetProperty("has_more", out var more) ||
                    (more.ValueKind != JsonValueKind.False && more.ValueKind != JsonValueKind.True))
                    return result with { Status = recoveredAfter404 ? "ReviewRequired" : "Inconclusive",
                        Message = "Danh sách đơn chưa đầy đủ hoặc phản hồi không hợp lệ." };
                foreach (var order in orders.EnumerateArray())
                {
                    if (SePayGatewayReviewPolicy.Text(order, "order_invoice_number") != payment.OrderInvoiceNumber) continue;
                    if (++matchCount > 1)
                        return result with { Status = "ReviewRequired", Message = "Có nhiều đơn cùng mã hóa đơn; không thể xác nhận đối soát." };
                    foundOrderId = SePayGatewayReviewPolicy.Text(order, "order_id");
                }
                if (!more.GetBoolean()) { complete = true; break; }
            }
            if (!complete)
                return result with { Status = "ReviewRequired", Message = "Chưa kiểm tra được toàn bộ danh sách đơn; không thể xác nhận một kết quả duy nhất." };
            if (matchCount == 0)
                return result with { Status = "NotFound", Message = recoveredAfter404
                    ? "SePay không tìm thấy cả mã đơn đã lưu lẫn mã hóa đơn nội bộ trong môi trường này. Kiểm tra Merchant ID và dữ liệu Sandbox/Production."
                    : "Không tìm thấy đơn SePay khớp mã hóa đơn nội bộ." };
            if (!ValidOrderId(foundOrderId))
                return result with { Status = "ReviewRequired", Message = "Tìm thấy hóa đơn nhưng mã đơn SePay chưa hợp lệ." };

            return await ReadDetail(foundOrderId!, recoveredAfter404);
        }
        catch (HttpRequestException ex)
        {
            if (result.LookupMethod == "InvoiceAfter404" && ex.StatusCode != HttpStatusCode.NotFound)
                return result with { Status = "ReviewRequired", Message = "Mã đơn đã lưu không tìm thấy; tra cứu lại theo hóa đơn chưa hoàn tất. Kiểm tra SePay và thử lại." };
            return ex.StatusCode switch {
                HttpStatusCode.NotFound => result with { Status = "NotFound", Message =
                    result.LookupMethod == "InvoiceAfter404"
                    ? "Đã thử tìm theo mã đơn và mã hóa đơn nhưng SePay vẫn báo không tìm thấy. Kiểm tra đúng môi trường và Merchant ID."
                    : "SePay không tìm thấy đơn trong môi trường này." },
                HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => result with { Message = "SePay từ chối quyền truy cập. Kiểm tra Merchant ID, Secret Key và môi trường." },
                HttpStatusCode.TooManyRequests => result with { Message = "SePay giới hạn lượt tra cứu. Chờ rồi thử lại." },
                _ => result with { Message = "Không truy cập được Cổng thanh toán SePay. Thử lại hoặc kiểm tra thủ công." }
            };
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return result with { Status = result.LookupMethod == "InvoiceAfter404" ? "ReviewRequired" : "Unavailable",
                Message = "SePay phản hồi quá lâu. Thử lại hoặc kiểm tra thủ công." };
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or IOException)
        {
            return result with { Status = result.LookupMethod == "InvoiceAfter404" ? "ReviewRequired" : "Inconclusive",
                Message = "Dữ liệu SePay chưa đọc được hoặc không đúng định dạng." };
        }
    }
}
