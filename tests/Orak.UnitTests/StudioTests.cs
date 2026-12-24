using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Orak.IntegrationTests.Infrastructure;
using Orak.Modules.Studio.Automation;
using Orak.Modules.Studio.Domain;
using Orak.Modules.Studio.Services;
using Orak.SharedKernel.Configuration;

namespace Orak.UnitTests;

public sealed class StudioTests
{
    private static readonly string[] Hosts = ["negavid.com"];

    [Fact]
    [Trait("Feature", "F-STU-03")]
    public void Film_ThatBrowsersPlay_SaysHowLongItIs()
    {
        var info = Mp4Info.Read(new MemoryStream(TestFilms.Mp4(seconds: 185))).ShouldNotBeNull();

        (info.DurationSeconds, info.IsPlayable).ShouldBe((185, true));
        info.VideoFormats.ShouldBe(["avc1"]);
    }

    [Theory]
    [Trait("Feature", "F-STU-03")]
    [InlineData("hvc1")]
    [InlineData("av01")]
    public void Film_OfAnotherCodec_IsNotPlayable(string format) =>
        Mp4Info.Read(new MemoryStream(TestFilms.Mp4(format: format))).ShouldNotBeNull().IsPlayable.ShouldBeFalse();

    [Fact]
    [Trait("Feature", "F-STU-03")]
    public void Film_OtherOrBrokenFile_IsRefused()
    {
        var film = TestFilms.Mp4();
        var deep = Enumerable.Range(0, 40).Aggregate(Array.Empty<byte>(), (inner, _) => TestFilms.Box("trak", inner));

        byte[][] files =
        [
            [],
            "<html><script>alert(1)</script></html>"u8.ToArray(),
            [0x89, 0x50, 0x4e, 0x47, .. new byte[100]],
            film[..60],
            film[20..],
            [.. film[..20], .. TestFilms.Box("moov", deep)],
            // Says that it is longer than it is.
            [.. film[..20], 0x7f, 0xff, 0xff, 0xff, .. film[24..]],
        ];
        foreach (var (file, index) in files.Select((f, i) => (f, i)))
        {
            (Mp4Info.Read(new MemoryStream(file))?.IsPlayable ?? false).ShouldBeFalse($"file {index}");
        }
    }

    [Theory]
    [Trait("Feature", "F-STU-07")]
    [InlineData("https://negavid.com/embed/abc", "https://negavid.com/embed/abc")]
    [InlineData("https://player.negavid.com/v/1?text={mobile}", "https://player.negavid.com/v/1?text={mobile}")]
    [InlineData("<div><iframe width=\"100%\" src=\"https://player.negavid.com/v/1?a=1&amp;b=2\" allowfullscreen></iframe></div>", "https://player.negavid.com/v/1?a=1&b=2")]
    [InlineData("http://negavid.com/embed/abc", null)]
    [InlineData("https://negavid.com.example.org/embed", null)]
    [InlineData("https://notnegavid.com/embed", null)]
    [InlineData("https://negavid.com:8443/embed", null)]
    [InlineData("https://user@example.org/negavid.com", null)]
    [InlineData("javascript:alert(1)", null)]
    [InlineData("<script src=\"https://negavid.com/x.js\"></script>", null)]
    [InlineData(null, null)]
    public void Player_IsTakenFromTheAllowedServiceOnly(string? typed, string? expected) =>
        EmbedAddress.Read(typed, Hosts).ShouldBe(expected);

    [Fact]
    [Trait("Feature", "F-STU-07")]
    public void Player_GetsTheNumberOfTheCustomer() =>
        EmbedAddress.For("https://negavid.com/v/1?text={mobile}", "09121234567").ShouldBe("https://negavid.com/v/1?text=09121234567");

    [Theory]
    [Trait("Feature", "F-STU-04")]
    [InlineData(StudioRequestStatus.New, StudioRequestStatus.InProgress, true)]
    [InlineData(StudioRequestStatus.New, StudioRequestStatus.SamplesSent, false)]
    [InlineData(StudioRequestStatus.InProgress, StudioRequestStatus.New, false)]
    [InlineData(StudioRequestStatus.SamplesSent, StudioRequestStatus.InProgress, true)]
    [InlineData(StudioRequestStatus.SamplesSent, StudioRequestStatus.Won, true)]
    [InlineData(StudioRequestStatus.Won, StudioRequestStatus.InProgress, true)]
    [InlineData(StudioRequestStatus.Won, StudioRequestStatus.Lost, false)]
    [InlineData(StudioRequestStatus.Spam, StudioRequestStatus.New, true)]
    [InlineData(StudioRequestStatus.Spam, StudioRequestStatus.Won, false)]
    public void Request_MovesAsTheTableSays(StudioRequestStatus from, StudioRequestStatus to, bool may) =>
        StudioRequest.CanMove(from, to).ShouldBe(may);

    [Fact]
    [Trait("Feature", "F-STU-06")]
    public async Task Automation_GetsTheRequestAndSaysItsNumber()
    {
        var handler = new Handler(() => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"data":{"id":4711}}""") });

        var answer = await Send(handler);

        answer.ShouldBe(new AutomationAnswer(true, "4711"));
        var (address, key, body) = handler.Requests.ShouldHaveSingleItem();
        (address, key).ShouldBe(("https://api.example.test/api/site/leads", "secret"));
        var sent = JsonDocument.Parse(body).RootElement;
        sent.EnumerateObject().Select(p => p.Name).ShouldBe(
            ["id", "referenceCode", "kind", "source", "fullName", "mobile", "service", "eventDate", "city", "message", "createdAt"]);
        sent.GetProperty("mobile").GetString().ShouldBe("09121234567");
    }

    [Theory]
    [Trait("Feature", "F-STU-06")]
    [InlineData(HttpStatusCode.InternalServerError, false)]
    [InlineData(HttpStatusCode.Unauthorized, false)]
    [InlineData(HttpStatusCode.Redirect, false)]
    [InlineData(HttpStatusCode.NoContent, true)]
    public async Task Automation_AnswerDecidesWhetherItIsTried_Again(HttpStatusCode status, bool isTaken) =>
        (await Send(new Handler(() => new HttpResponseMessage(status)))).ShouldBe(new AutomationAnswer(isTaken));

    [Fact]
    [Trait("Feature", "F-STU-06")]
    public async Task Automation_Away_IsTriedAgain() =>
        (await Send(new Handler(() => throw new HttpRequestException("away")))).IsTaken.ShouldBeFalse();

    [Fact]
    [Trait("Feature", "F-STU-08")]
    public async Task Booking_IsAskedForWithTheKey()
    {
        var handler = new Handler(() => Json("""{"success":true,"data":{"url":"https://book.example.test"}}"""));

        (await AskForBooking(handler)).ShouldBe(new BookingAnswer(true, "https://book.example.test"));

        handler.Requests.ShouldHaveSingleItem().ShouldBe(("https://api.example.test/api/site/booking-address", "secret", string.Empty));
    }

    [Theory]
    [Trait("Feature", "F-STU-08")]
    [InlineData("""{"success":true,"data":{"url":null}}""", true)]
    [InlineData("""{"success":true,"data":{}}""", false)]
    [InlineData("""{"success":true,"data":null}""", false)]
    [InlineData("""{"data":{"url":"http://book.example.test"}}""", false)]
    [InlineData("""{"data":{"url":"javascript:alert(1)"}}""", false)]
    [InlineData("""{"data":{"url":7}}""", false)]
    [InlineData("""[]""", false)]
    [InlineData("""<html>""", false)]
    public async Task Booking_WithoutAnAddress_IsKnownOnlyWhenTheSystemSaysSo(string body, bool isKnown) =>
        (await AskForBooking(new Handler(() => Json(body)))).ShouldBe(new BookingAnswer(isKnown));

    [Theory]
    [Trait("Feature", "F-STU-08")]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.Redirect)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task Booking_Refused_SaysNothing(HttpStatusCode status) =>
        (await AskForBooking(new Handler(() => new HttpResponseMessage(status) { Content = Json("""{"data":{"url":null}}""").Content })))
            .ShouldBe(new BookingAnswer(false));

    [Fact]
    [Trait("Feature", "F-STU-08")]
    public async Task Booking_Away_SaysNothing() =>
        (await AskForBooking(new Handler(() => throw new HttpRequestException("away")))).ShouldBe(new BookingAnswer(false));

    private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static Task<BookingAnswer> AskForBooking(Handler handler) => System(handler).GetBookingAsync("secret", TestContext.Current.CancellationToken);

    private static HttpAutomationSystem System(Handler handler) =>
        new(
            HttpAutomationSystem.CreateClient(handler),
            Options.Create(new StudioOptions { AutomationAddress = "https://api.example.test/" }),
            NullLogger<HttpAutomationSystem>.Instance);

    private static Task<AutomationAnswer> Send(Handler handler) =>
        System(handler).SendAsync(
            "secret",
            new AutomationLead(Guid.CreateVersion7(), "ST-1", "Samples", "Site", "Sara", "09121234567", "Wedding", null, null, null, DateTimeOffset.UnixEpoch),
            TestContext.Current.CancellationToken);

    private sealed class Handler(Func<HttpResponseMessage> answer) : HttpMessageHandler
    {
        public List<(string Address, string Key, string Body)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add((
                request.RequestUri!.AbsoluteUri, request.Headers.GetValues("x-api-key").Single(),
                request.Content is { } content ? await content.ReadAsStringAsync(cancellationToken) : string.Empty));
            return answer();
        }
    }
}
