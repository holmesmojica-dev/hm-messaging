namespace Hm.Messaging;

/// <summary>Determines how shared capacity is admitted across logical scheduling calls.</summary>
/// <remarks>Strategies control admission, not operation completion order. Internal scheduling is implemented;
/// public sending orchestration remains unavailable through the built-in <see cref="IMessaging" />.</remarks>
public enum SchedulingStrategy
{
    /// <summary>Gives eligible calls turns while using available global capacity, without cross-call execution ordering.</summary>
    RoundRobin = 0,

    /// <summary>Runs calls in arrival order, allowing concurrency within one call and waiting for all its operations before the next.</summary>
    Sequential = 1
}
