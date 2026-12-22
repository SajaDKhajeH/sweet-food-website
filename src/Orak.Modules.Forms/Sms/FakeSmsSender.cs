using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Orak.SharedKernel.Configuration;
using Orak.SharedKernel.Messaging;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Text;

namespace Orak.Modules.Forms.Sms;

/// <summary>
/// Development/test sender: keeps the latest messages in memory and sends nothing. With
/// <see cref="SmsOptions.FakeFile"/> it also writes them to that file.
/// </summary>
public sealed class FakeSmsSender(IOptions<SmsOptions> options, ILogger<FakeSmsSender> logger) : ISmsSender, IDisposable
{
    private const int Capacity = 100;

    private readonly ConcurrentQueue<SmsMessage> _sent = new();
    private readonly SemaphoreSlim _file = new(1, 1);

    public IReadOnlyCollection<SmsMessage> Sent => _sent.ToArray();

    public void Dispose() => _file.Dispose();

    public async Task<Result> SendAsync(SmsMessage message, CancellationToken ct)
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

        if (options.Value.FakeFile is { Length: > 0 } path)
        {
            await WriteAsync(path, message, ct);
        }

        return Result.Success();
    }

    private async Task WriteAsync(string path, SmsMessage message, CancellationToken ct)
    {
        await _file.WaitAsync(ct);
        try
        {
            string?[] fields = [message.To, message.Template, message.Code, message.Value, message.Name];
            await File.AppendAllLinesAsync(path, [string.Join(" | ", fields.Where(f => f is not null))], ct);
        }
        finally
        {
            _file.Release();
        }
    }
}
