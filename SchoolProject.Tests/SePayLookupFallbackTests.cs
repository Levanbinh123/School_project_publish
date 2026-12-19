using System.Linq.Expressions;
using System.Net;
using System.Reflection;
using System.Text;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;
using SchoolProject.Models;
using SchoolProject.Repositories;
using SchoolProject.Servies;
using SchoolProject.Utilities;
using SchoolProject.ViewModels;
using Xunit;

namespace SchoolProject.Tests;

public class SePayLookupFallbackTests
{
    const string OldId = "PAY-OLD";
    const string NewId = "SEPAY-NEW";
    const string Invoice = "INV-A";
    const string Tx = "TX-123";
    const string Detail = """
        {"data":{"order_id":"SEPAY-NEW","order_invoice_number":"INV-A","order_status":"CAPTURED",
        "order_amount":"900000.00","order_currency":"VND","transactions":[
        {"transaction_id":"TX-123","transaction_type":"PAYMENT","transaction_status":"APPROVED",
        "transaction_amount":"900000.00","transaction_currency":"VND"}]}}
        """;
    private static string ListPage(string orderRows, bool hasMore = false) =>
        "{\"data\":[" + orderRows + "],\"meta\":{\"has_more\":" + (hasMore ? "true" : "false") + "}}";
    const string Exact = """{"order_invoice_number":"INV-A","order_id":"SEPAY-NEW"}""";
    const string Fuzzy = """{"order_invoice_number":"INV-AB","order_id":"OTHER"}""";
    private static HttpResponseMessage Ok(string s) => new(HttpStatusCode.OK) {
        Content = new StringContent(s, Encoding.UTF8, "application/json")
    };
    private static HttpResponseMessage Error(HttpStatusCode code) => new(code);

    public static async Task<(SePayVerificationViewModel Result, List<string> Calls, Fee Fee, SePayPayment Payment)>
        Run(Func<HttpRequestMessage, HttpResponseMessage> handler, string? savedId = OldId)
    {
        var fee = new Fee { Id = 1, StudentId = 2, TotalAmount = 900000, PaymentMethod = "SEPAY",
            TransactionId = Tx, Status = "Paid", FundsStatus = "Held", PaidAt = DateTime.Now };
        var payment = new SePayPayment { Id = 3, FeeId = 1, StudentId = 2, Amount = 900000,
            Status = "Paid", OrderInvoiceNumber = Invoice, SePayOrderId = savedId, TransactionId = Tx };
        var calls = new List<string>();
        using var client = new HttpClient(new Gateway(request => {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("pgapi-sandbox.sepay.vn", request.RequestUri!.Host);
            Assert.Equal("Basic", request.Headers.Authorization?.Scheme);
            calls.Add(request.RequestUri.PathAndQuery);
            return handler(request);
        }));
        var svc = new SePayVerificationService(client, new ReadOnlyUow(fee, payment),
            Options.Create(new SePaySettings { MerchantId = "mock", SecretKey = "mock",
                CheckoutUrl = "https://pay-sandbox.sepay.vn/v1/checkout/init" }));
        var result = await svc.VerifyAsync(1, 3, default);
        Assert.NotNull(result);
        Assert.Equal(savedId, payment.SePayOrderId); // never rewrite the local provider ID
        Assert.Equal("Paid", fee.Status);
        Assert.Equal("Paid", payment.Status);
        return (result!, calls, fee, payment);
    }

    [Fact]
    public async Task Direct404RecoversOnlyUniqueExactInvoiceThenExactIpnTransaction()
    {
        var x = await Run(r => r.RequestUri!.AbsolutePath switch {
            "/v1/order/detail/PAY-OLD" => Error(HttpStatusCode.NotFound),
            "/v1/order" => Ok(ListPage(Fuzzy + "," + Exact)),
            "/v1/order/detail/SEPAY-NEW" => Ok(Detail),
            _ => throw new Exception("Unexpected path")
        });
        Assert.Equal("Matched", x.Result.Status);
        Assert.Equal("InvoiceAfter404", x.Result.LookupMethod);
        Assert.Equal(OldId, x.Result.LocalOrderId);
        Assert.Equal(NewId, x.Result.RemoteOrderId);
        Assert.Equal(Tx, SettlementCodePolicy.VerifiedGatewayReference(x.Fee, x.Result));
        Assert.Equal(3, x.Calls.Count);
    }

    [Fact]
    public async Task RecoveryChecksAllBoundedPagesAndRejectsDuplicateInvoices()
    {
        var good = await Run(r => r.RequestUri!.AbsolutePath switch {
            "/v1/order/detail/PAY-OLD" => Error(HttpStatusCode.NotFound),
            "/v1/order" when r.RequestUri.Query.Contains("page=1&") => Ok(ListPage(Fuzzy, true)),
            "/v1/order" => Ok(ListPage(Exact)),
            _ => Ok(Detail)
        });
        Assert.Equal("Matched", good.Result.Status);
        Assert.Equal(4, good.Calls.Count);
        var duplicate = await Run(r => r.RequestUri!.AbsolutePath == "/v1/order/detail/PAY-OLD"
            ? Error(HttpStatusCode.NotFound) : Ok(ListPage(Exact, r.RequestUri.Query.Contains("page=1&"))));
        Assert.Equal("ReviewRequired", duplicate.Result.Status);
        Assert.Equal(3, duplicate.Calls.Count);
        var incomplete = await Run(r => r.RequestUri!.AbsolutePath == "/v1/order/detail/PAY-OLD"
            ? Error(HttpStatusCode.NotFound) : Ok(ListPage(Fuzzy, true)));
        Assert.Equal("ReviewRequired", incomplete.Result.Status);
        Assert.Equal(6, incomplete.Calls.Count);
    }

    [Fact]
    public async Task RecoveryCannotMatchWithoutExactTransactionInvoiceAmountAndStatus()
    {
        foreach (var (body, status) in new[] {
            (Detail.Replace("\"transaction_id\":\"TX-123\",", ""), "Mismatch"),
            (Detail.Replace(Tx, "WRONG-TX"), "Mismatch"),
            (Detail.Replace("900000.00", "1.00"), "Mismatch"),
            (Detail.Replace(Invoice, "WRONG"), "Mismatch"),
            (Detail.Replace("\"order_id\":\"SEPAY-NEW\"", "\"order_id\":\"OTHER\""), "Mismatch"),
            (Detail.Replace("CAPTURED", "CANCELLED"), "NotPaid"),
            (Detail.Replace("APPROVED", "VOIDED"), "ReviewRequired")
        })
        {
            var x = await Run(r => r.RequestUri!.AbsolutePath switch {
                "/v1/order/detail/PAY-OLD" => Error(HttpStatusCode.NotFound),
                "/v1/order" => Ok(ListPage(Exact)),
                _ => Ok(body)
            });
            Assert.Equal(status, x.Result.Status);
            Assert.Null(SettlementCodePolicy.VerifiedGatewayReference(x.Fee, x.Result));
        }
        var noOrder = await Run(r => r.RequestUri!.AbsolutePath == "/v1/order/detail/PAY-OLD"
            ? Error(HttpStatusCode.NotFound) : Ok(ListPage(Fuzzy)));
        Assert.Equal("NotFound", noOrder.Result.Status);
        Assert.Equal(2, noOrder.Calls.Count);
        var brokenFallback = await Run(r => Error(r.RequestUri!.AbsolutePath == "/v1/order/detail/PAY-OLD"
            ? HttpStatusCode.NotFound : HttpStatusCode.ServiceUnavailable));
        Assert.Equal("ReviewRequired", brokenFallback.Result.Status);
    }

    [Fact]
    public async Task NoFallbackOnAuthenticationErrorOrDirectMismatch()
    {
        var unauthorized = await Run(_ => Error(HttpStatusCode.Unauthorized));
        Assert.Equal("Unavailable", unauthorized.Result.Status);
        Assert.Equal(1, unauthorized.Calls.Count);
        var directMismatch = await Run(_ => Ok(Detail.Replace(NewId, OldId).Replace(Tx, "WRONG")));
        Assert.Equal("Mismatch", directMismatch.Result.Status);
        Assert.Equal(1, directMismatch.Calls.Count);
        var direct = await Run(_ => Ok(Detail.Replace(NewId, OldId)));
        Assert.Equal("Matched", direct.Result.Status);
        Assert.Equal("OrderId", direct.Result.LookupMethod);
        Assert.Equal(1, direct.Calls.Count);
        var missing = await Run(r => r.RequestUri!.AbsolutePath == "/v1/order"
            ? Ok(ListPage(Exact)) : Ok(Detail), null);
        Assert.Equal("Matched", missing.Result.Status);
        Assert.Equal("Invoice", missing.Result.LookupMethod);
        Assert.Equal(2, missing.Calls.Count);
    }

    public class ReadOnlyRepo<T> : DispatchProxy where T : class
    {
        public T? Data;
        protected override object? Invoke(MethodInfo? m, object?[]? args)
        {
            if (m!.Name != "GetByIdAsync") throw new InvalidOperationException("Unexpected repository action");
            var filter = (Expression<Func<T, bool>>?)args![0];
            return Task.FromResult(Data != null && (filter == null || filter.Compile()(Data)) ? Data : null);
        }
    }
    private sealed class ReadOnlyUow(Fee fee, SePayPayment payment) : IUnitOfWork
    {
        public IGenericRepository<T> GenericRepository<T>() where T : class
        {
            var r = DispatchProxy.Create<IGenericRepository<T>, ReadOnlyRepo<T>>();
            ((ReadOnlyRepo<T>)(object)r).Data =
                typeof(T) == typeof(Fee) ? (T)(object)fee : typeof(T) == typeof(SePayPayment) ? (T)(object)payment : null;
            return r;
        }
        public void Save() => throw new Exception("Unexpected mutation");
        public Task<int> SaveAsync(CancellationToken c = default) => throw new Exception("Unexpected mutation");
        public Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken c = default, System.Data.IsolationLevel? i = null) => throw new Exception("Unexpected transaction");
        public Task LockClassSessionAsync(int i, CancellationToken c = default) => throw new Exception("Unexpected lock");
        public Task LockStudentAsync(int i, CancellationToken c = default) => throw new Exception("Unexpected lock");
        public Task LockFeeAsync(int i, CancellationToken c = default) => throw new Exception("Unexpected lock");
    }
    private sealed class Gateway(Func<HttpRequestMessage, HttpResponseMessage> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken c)
            => Task.FromResult(handler(request));
    }
}
