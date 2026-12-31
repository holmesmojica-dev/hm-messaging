namespace Hm.Messaging.Internal;

/// <summary>Captures one operation's result or original faults; its position correlates with the input operation.</summary>
internal sealed class OperationOutcome<TResult>
{
    private OperationOutcome(TResult result, IReadOnlyList<Exception> exceptions)
    {
        Result = result;
        Exceptions = exceptions;
    }

    internal bool IsSuccessful => Exceptions.Count == 0;

    internal TResult Result => IsSuccessful ? field : throw new InvalidOperationException("A failed operation has no successful result.");
    internal IReadOnlyList<Exception> Exceptions { get; }

    internal static OperationOutcome<TResult> Succeeded(TResult result)
    {
        return new OperationOutcome<TResult>(result, []);
    }

    internal static OperationOutcome<TResult> Failed(IEnumerable<Exception> exceptions)
    {
        ArgumentNullException.ThrowIfNull(exceptions);
        Exception[] snapshot = [.. exceptions];
        return snapshot.Length == 0 || snapshot.Any(exception => exception is null)
            ? throw new ArgumentException("A failure must contain at least one non-null exception.", nameof(exceptions))
            : new OperationOutcome<TResult>(default!, Array.AsReadOnly(snapshot));
    }
}
