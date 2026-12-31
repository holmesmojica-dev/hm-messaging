namespace Hm.Messaging;

/// <summary>Describes how Core processed an observed configuration value.</summary>
/// <seealso cref="ConfigurationChangeResult" />
public enum ConfigurationChangeStatus
{
    /// <summary>The requested value was accepted without adjustment, possibly retaining the same effective limit.</summary>
    Accepted,

    /// <summary>Zero was adjusted to one or a positive integer above 32 was adjusted to 32.</summary>
    Normalized,

    /// <summary>The requested value was invalid or missing; the last valid effective option value was retained.</summary>
    Rejected
}
