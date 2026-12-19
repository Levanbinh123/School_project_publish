using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using SchoolProject.Models;
using SchoolProject.Servies;
using SchoolProject.Web.Services;
using Xunit;

namespace SchoolProject.Tests;

public class SchoolEmailTests
{
    [Theory]
    [InlineData("Paid", "Held", true)]
    [InlineData("Paid", "Transferred", true)]
    [InlineData("Cancelled", "RefundPending", true)]
    [InlineData("Unpaid", "NotReceived", false)]
    [InlineData("Paid", "Refunded", false)]
    public void CancellationOnlyCreatesRefundObligationForReceivedMoney(string feeStatus, string fundsStatus, bool expected)
        => Assert.Equal(expected, SchoolEmailQueue.IsRefundPendingAfterCancellation(
            new Fee { Status = feeStatus, FundsStatus = fundsStatus }));

    [Theory]
    [InlineData("sv@example.test", true)]
    [InlineData("no-email", false)]
    [InlineData("Name <sv@example.test>", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void UsesSinglePlainEmailAddress(string? email, bool expected)
        => Assert.Equal(expected, SchoolEmailQueue.IsValidEmail(email));

    private static IConfiguration Config(bool enabled) => new ConfigurationBuilder().AddInMemoryCollection(
        new Dictionary<string, string?>
        {
            ["SchoolEmail:ApiKey"] = enabled ? "fake-test-key" : "",
            ["SchoolEmail:From"] = enabled ? "School <school@example.test>" : ""
        }).Build();

    private sealed class Handler(Func<HttpRequestMessage, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => respond(request);
    }

    [Fact]
    public void EmptyConfigurationDoesNotEnableSending()
    {
        using var client = new HttpClient(new Handler(_ => throw new Exception("Must not call")));
        Assert.False(new SchoolEmailDelivery(client, Config(false)).IsConfigured);
    }

    [Fact]
    public async Task RealProviderContractUsesPrivateSingleRecipientAndIdempotencyKey()
    {
        var notification = new SchoolEmailNotification
        {
            RecipientEmail = "sv@example.test", Subject = "Hủy lớp", Body = "Test", Attempts = 1
        };
        using var client = new HttpClient(new Handler(async request =>
        {
            Assert.Equal("https://api.resend.com/emails", request.RequestUri!.ToString());
            Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
            Assert.Equal($"school-email/{notification.Id}/1", Assert.Single(request.Headers.GetValues("Idempotency-Key")));
            using var payload = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            Assert.Equal("sv@example.test", payload.RootElement.GetProperty("to")[0].GetString());
            Assert.Equal(1, payload.RootElement.GetProperty("to").GetArrayLength());
            return new HttpResponseMessage(HttpStatusCode.OK)
            { Content = new StringContent("{\"id\":\"test-provider-id\"}", Encoding.UTF8, "application/json") };
        }));
        var result = await new SchoolEmailDelivery(client, Config(true)).SendAsync(notification, default);
        Assert.Equal("Sent", result.Status);
        Assert.Equal("test-provider-id", result.ProviderId);
    }

    [Theory]
    [InlineData(400, "Failed")]
    [InlineData(403, "Failed")]
    [InlineData(429, "Failed")]
    [InlineData(408, "Unknown")]
    [InlineData(409, "Unknown")]
    [InlineData(500, "Unknown")]
    public async Task OnlyUnambiguousRejectionsCanBeRetried(int status, string expected)
    {
        using var client = new HttpClient(new Handler(_ => Task.FromResult(new HttpResponseMessage((HttpStatusCode)status))));
        var result = await new SchoolEmailDelivery(client, Config(true))
            .SendAsync(new SchoolEmailNotification { RecipientEmail = "sv@example.test", Attempts = 1 }, default);
        Assert.Equal(expected, result.Status);
    }
}
