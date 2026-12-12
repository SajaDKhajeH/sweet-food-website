using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Orak.SharedKernel.Messaging;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Forms.Sms;

/// <summary>Development/test sender: keeps the latest messages in memory and sends nothing.</summary>
public sealed class FakeSmsSender(ILogger<FakeSmsSender> logger) : ISmsSender
{
    private const int Capacity = 100;

    private readonly ConcurrentQueue<SmsMessage> _sent = new();

    public IReadOnlyCollection<SmsMessage> Sent => _sent.ToArray();

    public Task<Result> SendAsync(SmsMessage message, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(message);
        ct.ThrowIfCancellationRequested();

        _sent.Enqueue(message);
        while (_sent.Count > Capacity)
        {
            _sent.TryDequeue(out _);
        }

        // The body is never logged: it may carry a one-time code.
        logger.LogInformation(
            "Fake SMS to {Mobile} ({Length} characters)",
            LogRedaction.MaskMobiles(message.To),
            message.Text.Length);

        return Task.FromResult(Result.Success());
    }
}
