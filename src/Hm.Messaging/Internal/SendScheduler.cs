namespace Hm.Messaging.Internal;

// Milestone 2.4 supplies only the synchronized configuration boundary. Admission, release,
// cancellation and Round Robin execution belong to the scheduling milestone.
internal sealed class SendScheduler(int initialLimit)
{
    private readonly Lock sync = new();

    internal int Limit
    {
        get { lock (sync) { return field; } }

        private set;
    } = initialLimit;

    internal void UpdateLimit(int value)
    {
        lock (sync) { Limit = value; }
    }
}
