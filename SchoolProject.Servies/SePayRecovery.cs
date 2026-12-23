
using Microsoft.Extensions.Logging;
using System.Text;
using System.Text.Json;
using SchoolProject.Models;
using static SchoolProject.Servies.SePayGatewayReviewPolicy;

namespace SchoolProject.Servies;
namespace SchoolProject.Servies;

public partial class SePayService
{
    public static (string Order, string Reference, string Method)? MatchRecovery(
        Fee fee, SePayPayment payment, JsonElement data)
    {
        var order = Text(data, "order_id");
        if (string.IsNullOrWhiteSpace(order) || payment.Status is not ("Pending" or "Expired")
            || fee.Id != payment.FeeId || fee.StudentId != payment.StudentId
            || !string.IsNullOrEmpty(payment.TransactionId)
            || Compare(fee, payment, "Recovery", order, data).Status != "NotRecorded")
            return null;
        // Compare has ruled out voids, refunds and multiple approved payments.
        var tx = data.GetProperty("transactions").EnumerateArray()
            .Single(x => Text(x,"transaction_status") == "APPROVED" && Text(x,"transaction_type") == "PAYMENT");
        var reference = Text(tx, "transaction_id");
        if (string.IsNullOrWhiteSpace(reference))
        {
            if (!Guid.TryParse(Text(tx, "id"), out var uuid) || uuid == Guid.Empty) return null;
            reference = "UUID:" + uuid.ToString("D");
        }
        return (order, reference, Text(tx, "payment_method") ?? "UNKNOWN");
    }

    public async Task RecoverAsync(int id, HttpClient client, CancellationToken ct)
    {
        var endpoint = SePayVerificationService.ResolveEndpoint(_settings.CheckoutUrl);
        if (endpoint == null || string.IsNullOrWhiteSpace(_settings.MerchantId)
            || string.IsNullOrWhiteSpace(_settings.SecretKey))
            throw new InvalidOperationException("Missing SePay configuration");
        var p = await _unitOfWork.GenericRepository<SePayPayment>().GetByIdAsync(filter: x => x.Id == id);
        if (p == null || p.Status is not ("Pending" or "Expired")
            || !p.OrderInvoiceNumber.StartsWith($"SPF{p.FeeId}_", StringComparison.Ordinal)) return;
        var fee = await _unitOfWork.GenericRepository<Fee>().GetByIdAsync(filter: x => x.Id == p.FeeId);
        if (fee == null) return;
        using var req = new HttpRequestMessage(HttpMethod.Get, endpoint.Value.Host +
            "/v1/order/detail/" + Uri.EscapeDataString(p.OrderInvoiceNumber));
        req.Headers.Authorization = new("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(
            _settings.MerchantId + ":" + _settings.SecretKey)));
        using var response = await client.SendAsync(req, ct);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return;
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(ct));
        var data = json.RootElement.GetProperty("data");
        if (MatchRecovery(fee, p, data) is not { } match)
        {
            if (Text(data,"order_status") == "CAPTURED")
                _logger.LogWarning("SePay recovery requires review for payment {Id}", id);
            return;
        }
        ct.ThrowIfCancellationRequested();
        var result = await ApplyPaid(p.Id, p.FeeId, p.OrderInvoiceNumber, match.Order, match.Reference, match.Method);
        _logger.LogInformation("SePay recovery payment {Id}: {Outcome}", id, result.Message);
    }
}
