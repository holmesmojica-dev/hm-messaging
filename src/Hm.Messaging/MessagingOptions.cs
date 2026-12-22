namespace Hm.Messaging;

/// <summary>Configures the concurrency limit shared by one Core instance.</summary>
/// <remarks>The registration boundary copies and normalizes this value. Later mutations of this object
/// do not change fixed configuration. Zero normalizes to one, values above 32 normalize to 32, and
/// negatives are rejected during registration with <see cref="Microsoft.Extensions.Options.OptionsValidationException" />.
/// The limit does not guarantee the capacity of individual providers. Internal scheduling is implemented; public sending orchestration remains deferred.</remarks>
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
}
