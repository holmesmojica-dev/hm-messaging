namespace Hm.Messaging;

/// <summary>Describes a reusable message payload and the channel for which it is intended.</summary>
/// <remarks>
/// Consumers implement channel-specific data outside Core. Concrete payloads must be immutable,
/// including their referenced state, and safe to reuse across requests. A get-only interface property
/// alone cannot enforce these responsibilities. This contract defines no transport or sending behavior.
/// The payload identifies its communication channel and carries channel-specific information. Transport
/// and provider instance selection belong to <see cref="MessageRequest" />, so the same immutable payload
/// can be reused with different addressing criteria.
/// </remarks>
/// <example>
/// <code>
/// using System;
/// using Hm.Messaging;
///
/// namespace ConsumerExamples;
///
/// public sealed class SamplePayload : IMessagePayload
/// {
///     public SamplePayload(ChannelId channelId)
///     {
///         ArgumentNullException.ThrowIfNull(channelId);
///         ChannelId = channelId;
///     }
///
///     public ChannelId ChannelId { get; }
/// }
/// </code>
/// </example>
/// <seealso cref="MessageRequest.Payload" />
public interface IMessagePayload
{
    /// <summary>Gets the channel associated with this payload.</summary>
    /// <value>A non-null channel identifier that remains unchanged throughout the payload's lifetime.</value>
    ChannelId ChannelId { get; }
}
