using Microsoft.Extensions.Logging;
using Orak.Modules.Forms.Sms;
using Orak.SharedKernel.Messaging;

namespace Orak.UnitTests;

[Trait("Feature", "F-FND-10")]
public sealed class FakeSmsSenderTests
{
    [Fact]
    public async Task SendAsync_PersianText_IsCapturedUnchanged()
    {
        var sender = new FakeSmsSender(new RecordingLogger());
        var message = new SmsMessage("09121234567", "orak-x", "CK-1", Name: "پارچه\u200Cسرا");

        var result = await sender.SendAsync(message, TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        sender.Sent.ShouldHaveSingleItem().ShouldBe(message);
    }

    [Fact]
    public async Task SendAsync_Logs_NeverContainBodyOrFullMobile()
    {
        var logger = new RecordingLogger();

        await new FakeSmsSender(logger).SendAsync(new SmsMessage("09121234567", "orak-x", "482913"), TestContext.Current.CancellationToken);

        var line = logger.Lines.ShouldHaveSingleItem();
        line.ShouldContain("0912***4567");
        line.ShouldNotContain("482913");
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
