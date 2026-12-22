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

        // The values are never logged: one may be a one-time code.
        logger.LogInformation("Fake SMS {Template} to {Mobile}", message.Template, LogRedaction.MaskMobiles(message.To));

        return Task.FromResult(Result.Success());
    }
}
