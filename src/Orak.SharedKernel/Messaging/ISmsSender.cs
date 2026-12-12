using Orak.SharedKernel.Results;

namespace Orak.SharedKernel.Messaging;

/// <summary>Provider-neutral SMS gateway (ADR-0013). Expected delivery failures are returned, not thrown.</summary>
public interface ISmsSender
{
    Task<Result> SendAsync(SmsMessage message, CancellationToken ct);
}
