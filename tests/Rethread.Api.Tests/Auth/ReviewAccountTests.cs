using System.Net;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Rethread.Api.Auth;
using Rethread.Api.Tests.Infrastructure;

namespace Rethread.Api.Tests.Auth;

/// <summary>The sign-in app-store reviewers use, and the wall between their pickups and real ones.</summary>
public sealed class ReviewAccountTests(PostgresServer server)
{
    private const string Customer = "+94790000001";
    private const string Collector = "+94790000002";
    private const string Code = "864209";

    // No fixed code, as in Production: everyone else gets a random one by SMS.
    private static readonly Dictionary<string, string> Settings = new() { ["Otp:ReviewCode"] = Code, ["Otp:FixedCode"] = "" };

    private sealed class RecordingSms : ISmsSender
    {
        public List<string> Sent { get; } = [];

        public Task SendAsync(string mobile, string text, CancellationToken ct)
        {
            Sent.Add(mobile);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task A_reviewer_signs_in_with_the_review_code_and_no_text_is_sent()
    {
        await using var api = await TestApi.StartAsync(server, Settings);
        var sms = new RecordingSms();
        await using var app = api.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<ISmsSender>(sms)));
        var client = app.CreateClient();

        async Task<HttpResponseMessage> TryAsync(string mobile)
        {
            var challenge = await client.PostJsonAsync("/api/v1/auth/otp/request", new { channel = "sms", destination = mobile });
            return await client.PostAsJsonAsync("/api/v1/auth/otp/verify", new { requestId = challenge.Str("requestId"), code = Code });
        }

        Assert.Equal(HttpStatusCode.OK, (await TryAsync(Customer)).StatusCode);
        Assert.Empty(sms.Sent);

        // The review code opens nobody else's account.
        await (await TryAsync(SignIn.NadeeshaMobile)).ErrorAsync(HttpStatusCode.BadRequest, "OTP_INVALID");
        Assert.Equal([SignIn.NadeeshaMobile], sms.Sent);
    }

    [Theory]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("abcdef")]
    public async Task Without_a_six_digit_review_code_the_numbers_are_ordinary(string code)
    {
        await using var api = await TestApi.StartAsync(server, new Dictionary<string, string> { ["Otp:ReviewCode"] = code });
        var sms = new RecordingSms();
        await using var app = api.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<ISmsSender>(sms)));
        await app.CreateClient().PostJsonAsync("/api/v1/auth/otp/request", new { channel = "sms", destination = Customer });
        Assert.Equal([Customer], sms.Sent);
    }

    [Fact]
    public async Task Reviewers_and_real_people_never_meet()
    {
        await using var api = await TestApi.StartAsync(server);
        var ruwan = await api.CollectorAsync();
        var board = (await ruwan.GetJsonAsync("/api/v1/collector/jobs")).GetProperty("items").EnumerateArray().Select(j => j.Str("id")).ToList();
        Assert.True(board.Count > 1);

        // One of those pickups becomes the reviewer's, and another collector becomes the reviewer.
        await api.CustomerAsync(Customer);
        await api.DbAsync(async db =>
        {
            var reviewer = await db.Customers.Where(c => c.Mobile == Customer).Select(c => c.Id).SingleAsync();
            await db.Pickups.Where(p => p.Id == board[0]).ExecuteUpdateAsync(s => s.SetProperty(p => p.CustomerId, reviewer));
            var ruwanRow = await db.Collectors.AsNoTracking().SingleAsync(c => c.Code == SignIn.RuwanCode);
            await db.Collectors.Where(c => c.Code == "COL-0515").ExecuteUpdateAsync(s => s
                .SetProperty(c => c.Mobile, Collector)
                .SetProperty(c => c.Latitude, ruwanRow.Latitude)
                .SetProperty(c => c.Longitude, ruwanRow.Longitude));
        });
        var review = await api.CollectorAsync("COL-0515", Collector);

        async Task<List<string>> IdsAsync(HttpClient client) =>
            (await client.GetJsonAsync("/api/v1/collector/jobs?radiusKm=25")).GetProperty("items").EnumerateArray().Select(j => j.Str("id")).ToList();
        Assert.Equal([board[0]], await IdsAsync(review));
        Assert.DoesNotContain(board[0], await IdsAsync(ruwan));

        await (await ruwan.GetAsync($"/api/v1/collector/jobs/{board[0]}")).ErrorAsync(HttpStatusCode.NotFound, "JOB_NOT_FOUND");
        await (await ruwan.PostAsync($"/api/v1/collector/jobs/{board[0]}/accept", null)).ErrorAsync(HttpStatusCode.NotFound, "JOB_NOT_FOUND");
        await (await review.GetAsync($"/api/v1/collector/jobs/{board[1]}")).ErrorAsync(HttpStatusCode.NotFound, "JOB_NOT_FOUND");
        await (await review.PostAsync($"/api/v1/collector/jobs/{board[1]}/accept", null)).ErrorAsync(HttpStatusCode.NotFound, "JOB_NOT_FOUND");
        Assert.Equal(HttpStatusCode.OK, (await review.PostAsync($"/api/v1/collector/jobs/{board[0]}/accept", null)).StatusCode);
    }
}
