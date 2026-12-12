using Orak.Modules.Platform.Domain;
using Orak.SharedKernel.Results;
using static Orak.Modules.Platform.Domain.SubscriptionStatus;

namespace Orak.UnitTests;

[Trait("Feature", "F-PLT-01")]
public sealed class SubscriptionTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 12, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset CancelTime = Start.AddDays(3);

    // DOMAIN-MODEL.md §3.1. Nothing returns to Trialing.
    private static readonly HashSet<(SubscriptionStatus From, SubscriptionStatus To)> Allowed =
    [
        (Trialing, Active), (Trialing, Expired), (Trialing, Cancelled),
        (Active, PastDue), (Active, Cancelled),
        (PastDue, Active), (PastDue, Expired),
        (Expired, Active),
        (Cancelled, Active),
    ];

    public static TheoryData<SubscriptionStatus, SubscriptionStatus> EveryPair()
    {
        var pairs = new TheoryData<SubscriptionStatus, SubscriptionStatus>();
        foreach (var from in Enum.GetValues<SubscriptionStatus>())
        {
            foreach (var to in Enum.GetValues<SubscriptionStatus>().Where(s => s != Trialing))
            {
                pairs.Add(from, to);
            }
        }

        return pairs;
    }

    private static Subscription NewTrial() => Subscription.StartTrial(
        Guid.CreateVersion7(), Guid.CreateVersion7(), Start, Start.AddDays(1), Start, Start.AddDays(2));

    private static Result Move(Subscription subscription, SubscriptionStatus to) => to switch
    {
        Active => subscription.Activate(),
        PastDue => subscription.MarkPastDue(),
        Expired => subscription.Expire(),
        Cancelled => subscription.Cancel(CancelTime),
        _ => throw new ArgumentOutOfRangeException(nameof(to)),
    };

    private static Subscription In(SubscriptionStatus status)
    {
        var subscription = NewTrial();
        SubscriptionStatus[] path = status switch
        {
            Trialing => [],
            PastDue => [Active, PastDue],
            _ => [status],
        };

        foreach (var step in path)
        {
            Move(subscription, step).IsSuccess.ShouldBeTrue();
        }

        subscription.Status.ShouldBe(status);
        return subscription;
    }

    [Fact]
    public void StartTrial_Dates_AreThoseOfTheCaller()
    {
        var subscription = NewTrial();

        subscription.Status.ShouldBe(Trialing);
        subscription.StartedAt.ShouldBe(Start);
        subscription.TrialEndsAt.ShouldBe(Start.AddDays(1));
        subscription.CurrentPeriodStart.ShouldBe(Start);
        subscription.CurrentPeriodEnd.ShouldBe(Start.AddDays(2));
        subscription.CancelledAt.ShouldBeNull();
    }

    [Theory]
    [MemberData(nameof(EveryPair))]
    public void Transition_FollowsTheDomainModel(SubscriptionStatus from, SubscriptionStatus to)
    {
        var subscription = In(from);
        var cancelledAt = subscription.CancelledAt;

        var result = Move(subscription, to);

        if (Allowed.Contains((from, to)))
        {
            result.IsSuccess.ShouldBeTrue();
            subscription.Status.ShouldBe(to);
            subscription.CancelledAt.ShouldBe(to == Cancelled ? CancelTime : null);
        }
        else
        {
            result.Error.ShouldNotBeNull().Code.ShouldBe("platform.subscription.invalid_transition");
            subscription.Status.ShouldBe(from);
            subscription.CancelledAt.ShouldBe(cancelledAt);
        }

        subscription.CurrentPeriodEnd.ShouldBe(Start.AddDays(2));
    }

    [Fact]
    public void CancelThenActivate_SetsAndClearsCancelledAt()
    {
        var subscription = In(Active);

        subscription.Cancel(CancelTime).IsSuccess.ShouldBeTrue();
        subscription.CancelledAt.ShouldBe(CancelTime);
        subscription.Activate().IsSuccess.ShouldBeTrue();

        subscription.CancelledAt.ShouldBeNull();
    }
}
