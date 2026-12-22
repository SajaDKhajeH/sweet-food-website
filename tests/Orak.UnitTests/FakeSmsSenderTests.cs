using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Orak.Modules.Forms.Sms;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Messaging;

namespace Orak.UnitTests;

[Trait("Feature", "F-FND-10")]
public sealed class FakeSmsSenderTests
{
    [Fact]
    public async Task SendAsync_PersianText_IsCapturedUnchanged()
    {
        var sender = new FakeSmsSender(Options.Create(new SmsOptions()), new RecordingLogger());
        var message = new SmsMessage("09121234567", "orak-x", "CK-1", Name: "پارچه\u200Cسرا");

        var result = await sender.SendAsync(message, TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        sender.Sent.ShouldHaveSingleItem().ShouldBe(message);
    }

    [Fact]
    public async Task SendAsync_Logs_NeverContainBodyOrFullMobile()
    {
        var logger = new RecordingLogger();

        await new FakeSmsSender(Options.Create(new SmsOptions()), logger).SendAsync(new SmsMessage("09121234567", "orak-x", "482913"), TestContext.Current.CancellationToken);

        var line = logger.Lines.ShouldHaveSingleItem();
        line.ShouldContain("0912***4567");
        line.ShouldNotContain("482913");
    }

    [Fact]
    [Trait("Feature", "F-IDN-09")]
    public async Task SendAsync_WithAFile_AppendsEachMessage()
    {
        var path = Path.Combine(Directory.CreateTempSubdirectory("orak-test-").FullName, "sms.txt");
        using var sender = new FakeSmsSender(Options.Create(new SmsOptions { FakeFile = path }), new RecordingLogger());

        await sender.SendAsync(new SmsMessage("09121234567", "orak-reset-code", "482913"), TestContext.Current.CancellationToken);
        await sender.SendAsync(new SmsMessage("09121234567", "orak-x", "1", Name: "Sara A"), TestContext.Current.CancellationToken);

        (await File.ReadAllLinesAsync(path, TestContext.Current.CancellationToken)).ShouldBe(
            ["09121234567 | orak-reset-code | 482913", "09121234567 | orak-x | 1 | Sara A"]);
    }

    private sealed class RecordingLogger : ILogger<FakeSmsSender>
    {
        public List<string> Lines { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Lines.Add(formatter(state, exception));
    }
}
