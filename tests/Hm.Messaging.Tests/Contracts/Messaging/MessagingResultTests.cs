using Xunit;

namespace Hm.Messaging.Tests.Contracts.Messaging;

public sealed class MessagingResultTests
{
    public static TheoryData<MessageStatus, MessageStatus> NonAcceptedPairs
    {
        get
        {
            MessageStatus[] failures = [MessageStatus.ValidationFailed, MessageStatus.SendFailed,
                MessageStatus.NotAttempted, MessageStatus.UnexpectedFailure];
            var pairs = new TheoryData<MessageStatus, MessageStatus>();
            foreach (MessageStatus first in failures)
            {
                foreach (MessageStatus second in failures) { pairs.Add(first, second); }
            }

            return pairs;
        }
    }

    [Theory]
    [InlineData(MessageStatus.Accepted, MessagingStatus.Success)]
    [InlineData(MessageStatus.ValidationFailed, MessagingStatus.Failure)]
    [InlineData(MessageStatus.SendFailed, MessagingStatus.Failure)]
    [InlineData(MessageStatus.NotAttempted, MessagingStatus.Failure)]
    [InlineData(MessageStatus.UnexpectedFailure, MessagingStatus.Failure)]
    public void OneResultHasAnAggregateStatusConsistentWithItsAcceptance(MessageStatus individual, MessagingStatus expected)
    {
        MessageResult result = ResultSamples.Outcome(individual);

        var aggregate = MessagingResult.Create([result]);

        Assert.Equal(expected, aggregate.Status);
        Assert.Same(result, Assert.Single(aggregate.Results));
    }

    [Fact]
    public void AllAcceptedResultsProduceSuccess()
    {
        MessageResult first = ResultSamples.Outcome(MessageStatus.Accepted);
        MessageResult second = ResultSamples.Outcome(MessageStatus.Accepted);

        var aggregate = MessagingResult.Create([first, second]);

        Assert.Equal(MessagingStatus.Success, aggregate.Status);
        Assert.Equal(2, aggregate.Results.Count);
    }

    [Theory]
    [InlineData(MessageStatus.ValidationFailed)]
    [InlineData(MessageStatus.SendFailed)]
    [InlineData(MessageStatus.NotAttempted)]
    [InlineData(MessageStatus.UnexpectedFailure)]
    public void AcceptanceMixedWithEveryFailureCategoryProducesPartialSuccessInEitherOrder(MessageStatus status)
    {
        MessageResult accepted = ResultSamples.Outcome(MessageStatus.Accepted);
        MessageResult failed = ResultSamples.Outcome(status);

        Assert.Equal(MessagingStatus.PartialSuccess, MessagingResult.Create([accepted, failed]).Status);
        Assert.Equal(MessagingStatus.PartialSuccess, MessagingResult.Create([failed, accepted]).Status);
    }

    [Theory]
    [MemberData(nameof(NonAcceptedPairs))]
    public void EveryPairWithoutAcceptanceProducesFailure(MessageStatus first, MessageStatus second)
    {
        var aggregate = MessagingResult.Create([ResultSamples.Outcome(first), ResultSamples.Outcome(second)]);

        Assert.Equal(MessagingStatus.Failure, aggregate.Status);
    }

    [Fact]
    public void SeveralProviderOutcomesCanPreserveTheSameRequestIdAndSeparateErrors()
    {
        (MessageRequest request, ProviderInfo provider) = ResultSamples.Context();
        var otherProvider = new ProviderInfo(ProviderId.Create(), provider.ChannelId, TransportId.Create("secondary"));
        var accepted = MessageResult.Accepted(request, provider);
        MessageError first = ResultSamples.Error();
        var second = new MessageError(CoreErrorCodeCatalog.UnexpectedFailure, "Another validation problem.");
        var rejected = MessageResult.ValidationFailed(request, otherProvider, [first, second]);

        var aggregate = MessagingResult.Create([accepted, rejected]);

        Assert.Equal(MessagingStatus.PartialSuccess, aggregate.Status);
        Assert.Equal(accepted.RequestId, rejected.RequestId);
        Assert.Empty(aggregate.Results[0].Errors);
        Assert.Collection(aggregate.Results[1].Errors, error => Assert.Same(first, error), error => Assert.Same(second, error));
    }

    [Fact]
    public void AggregateRetainsAllStatusesOrderAndRepeatedResults()
    {
        MessageResult[] source = [ResultSamples.Outcome(MessageStatus.Accepted),
            ResultSamples.Outcome(MessageStatus.ValidationFailed), ResultSamples.Outcome(MessageStatus.SendFailed),
            ResultSamples.Outcome(MessageStatus.NotAttempted), ResultSamples.Outcome(MessageStatus.UnexpectedFailure)];
        MessageResult[] repeated = [.. source, source[0]];

        var aggregate = MessagingResult.Create(repeated);

        Assert.Equal(MessagingStatus.PartialSuccess, aggregate.Status);
        Assert.Equal(6, aggregate.Results.Count);
        for (int index = 0; index < repeated.Length; index++) { Assert.Same(repeated[index], aggregate.Results[index]); }
    }

    [Fact]
    public void AggregateRejectsNullEmptyAndNullElementSequences()
    {
        Assert.Equal("results", Assert.Throws<ArgumentNullException>(() => MessagingResult.Create(null!)).ParamName);
        Assert.Equal("results", Assert.Throws<ArgumentException>(() => MessagingResult.Create([])).ParamName);
        Assert.Equal("results", Assert.Throws<ArgumentException>(() => MessagingResult.Create([null!, ResultSamples.Outcome(MessageStatus.Accepted)])).ParamName);
        Assert.Equal("results", Assert.Throws<ArgumentException>(() => MessagingResult.Create([ResultSamples.Outcome(MessageStatus.Accepted), null!])).ParamName);
    }

    [Fact]
    public void SourceArrayMutationCannotChangeTheAggregateOrItsStatus()
    {
        MessageResult accepted = ResultSamples.Outcome(MessageStatus.Accepted);
        MessageResult[] source = [accepted];
        var aggregate = MessagingResult.Create(source);

        source[0] = ResultSamples.Outcome(MessageStatus.SendFailed);

        Assert.Same(accepted, Assert.Single(aggregate.Results));
        Assert.Equal(MessagingStatus.Success, aggregate.Status);
    }

    [Fact]
    public void SourceListMutationAndCollectionCastsCannotChangeTheAggregate()
    {
        MessageResult failure = ResultSamples.Outcome(MessageStatus.NotAttempted);
        var source = new List<MessageResult> { failure };
        var aggregate = MessagingResult.Create(source);
        source.Clear();
        source.Add(ResultSamples.Outcome(MessageStatus.Accepted));
        IList<MessageResult> results = Assert.IsType<IList<MessageResult>>(aggregate.Results, exactMatch: false);

        _ = Assert.Throws<NotSupportedException>(() => results[0] = source[0]);
        _ = Assert.Throws<NotSupportedException>(() => results.Add(source[0]));
        _ = Assert.Throws<NotSupportedException>(results.Clear);
        Assert.Same(failure, Assert.Single(aggregate.Results));
        Assert.Equal(MessagingStatus.Failure, aggregate.Status);
    }

    [Fact]
    public void AggregateEnumeratesOnceAndDoesNotReplaceInputEnumerationExceptions()
    {
        int enumerations = 0;
        MessageResult original = ResultSamples.Outcome(MessageStatus.Accepted);
        IEnumerable<MessageResult> Once()
        {
            yield return ++enumerations != 1 ? throw new InvalidOperationException("Sequence was replayed.") : original;
        }
        var aggregate = MessagingResult.Create(Once());
        var cause = new InvalidOperationException("Enumeration failed.");
        IEnumerable<MessageResult> Broken()
        {
            yield return original;
            throw cause;
        }

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => MessagingResult.Create(Broken()));

        Assert.Same(original, Assert.Single(aggregate.Results));
        Assert.Equal(1, enumerations);
        Assert.Same(cause, exception);
    }
}
