namespace Hm.Messaging;

/// <summary>Configures shared concurrency and admission strategy for one Core instance.</summary>
/// <remarks>The registration boundary copies and validates both values, normalizing concurrency. Later mutations of this object
/// do not change fixed configuration. Zero normalizes to one, values above 32 normalize to 32, and
/// negatives are rejected during registration with <see cref="Microsoft.Extensions.Options.OptionsValidationException" />.
/// Undefined scheduling strategies are rejected with the same options validation exception.
/// The limit does not guarantee the capacity of individual providers. The internal scheduler uses these options; the registered IMessaging service does not perform sending.</remarks>
/// <example>
/// <code>
/// using Hm.Messaging;
/// var options = new MessagingOptions { MaxConcurrentSends = 10 };
/// </code>
/// </example>
public sealed class MessagingOptions
{
    /// <summary>Gets or sets the requested maximum number of simultaneous sends.</summary>
    /// <value>One by default. Registration accepts one through 32, normalizes zero and higher positive
    /// values, and rejects negatives. Assignment itself does not validate or change a running Core instance.</value>
    public int MaxConcurrentSends { get; set; } = 1;

    /// <summary>Gets or sets the requested admission strategy shared by one Core instance.</summary>
    /// <value>RoundRobin by default. Only defined enum values are accepted during registration.</value>
    /// <remarks>Sequential preserves FIFO call order with concurrency inside a call. RoundRobin shares
    /// turns across calls. Neither guarantees operation completion order. Later changes to this options
    /// object do not update fixed configuration. Dynamic RoundRobin-to-Sequential changes suspend new
    /// admission until admitted work terminates, then resume calls in original arrival order. Sequential-to-RoundRobin
    /// changes resume admission immediately. The latest valid strategy wins without cancelling operations.</remarks>
    public SchedulingStrategy SchedulingStrategy { get; set; } = SchedulingStrategy.RoundRobin;
}
