using Orak.SharedKernel.Entities;
using Orak.SharedKernel.Results;
using Orak.SharedKernel.Tenancy;

namespace Orak.Modules.Platform.Domain;

/// <summary>The one current subscription of a tenant. Transitions: DOMAIN-MODEL.md §3.1.</summary>
internal sealed class Subscription : Entity, IPlatformOwned
{
    private Subscription()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid PlanId { get; private set; }

    public SubscriptionStatus Status { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset? TrialEndsAt { get; private set; }

    public DateTimeOffset CurrentPeriodStart { get; private set; }

    public DateTimeOffset CurrentPeriodEnd { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    internal static Subscription StartTrial(
        Guid tenantId,
        Guid planId,
        DateTimeOffset startedAt,
        DateTimeOffset trialEndsAt,
        DateTimeOffset currentPeriodStart,
        DateTimeOffset currentPeriodEnd) => new()
        {
            TenantId = tenantId,
            PlanId = planId,
            Status = SubscriptionStatus.Trialing,
            StartedAt = startedAt,
            TrialEndsAt = trialEndsAt,
            CurrentPeriodStart = currentPeriodStart,
            CurrentPeriodEnd = currentPeriodEnd,
        };

    /// <summary>Payment, renewal or reactivation.</summary>
    internal Result Activate()
    {
        var result = MoveTo(
            SubscriptionStatus.Active,
            SubscriptionStatus.Trialing,
            SubscriptionStatus.PastDue,
            SubscriptionStatus.Expired,
            SubscriptionStatus.Cancelled);

        if (result.IsSuccess)
        {
            CancelledAt = null;
        }

        return result;
    }

    internal Result MarkPastDue() => MoveTo(SubscriptionStatus.PastDue, SubscriptionStatus.Active);

    internal Result Expire() =>
        MoveTo(SubscriptionStatus.Expired, SubscriptionStatus.Trialing, SubscriptionStatus.PastDue);

    internal Result Cancel(DateTimeOffset now)
    {
        var result = MoveTo(SubscriptionStatus.Cancelled, SubscriptionStatus.Trialing, SubscriptionStatus.Active);

        if (result.IsSuccess)
        {
            CancelledAt = now;
        }

        return result;
    }

    private Result MoveTo(SubscriptionStatus target, params ReadOnlySpan<SubscriptionStatus> allowedFrom)
    {
        if (!allowedFrom.Contains(Status))
        {
            return Result.Failure(PlatformErrors.SubscriptionInvalidTransition);
        }

        Status = target;
        return Result.Success();
    }
}
