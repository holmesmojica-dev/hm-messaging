namespace Hm.Messaging.Internal;

/// <summary>Shares capacity and configurable admission across logical calls and result types.</summary>
/// <remarks>Admission reserves capacity under the state lock. One-shot dispatch prevents delegates
/// from running on the configuration update's caller stack, which may hold the configuration monitor lock.
/// Completion order is independent of admission order. Each call captures its originating ExecutionContext;
/// context-neutral dispatch restores that context outside locks and respects suppressed flow. Faulted
/// operation tasks contribute all original inner exceptions once; await's representative exception is not
/// added again. Native context restoration also preserves AsyncLocal isolation across async continuations.</remarks>
internal sealed class SendScheduler(int initialLimit, SchedulingStrategy initialStrategy = SchedulingStrategy.RoundRobin)
{
    private readonly Lock sync = new();
    private readonly LinkedList<Call> ready = new();
    private readonly LinkedList<Call> calls = new();
    private SchedulingStrategy strategy = initialStrategy;
    private bool draining;
    private int occupied;
    private int limit = initialLimit;

    internal SchedulingStrategy Strategy { get { lock (sync) { return strategy; } } }
    internal int Limit { get { lock (sync) { return limit; } } }
    // Includes admitted reservations, even before their asynchronous dispatch begins.
    internal int OccupiedCount { get { lock (sync) { return occupied; } } }

    internal Task<IReadOnlyList<OperationOutcome<TResult>>> ScheduleAsync<TResult>(
        IEnumerable<Func<CancellationToken, Task<TResult>>> operations, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operations);
        var context = ExecutionContext.Capture();
        Func<CancellationToken, Task<TResult>>[] snapshot = [.. operations];
        if (snapshot.Any(operation => operation is null))
        {
            throw new ArgumentException("Operations cannot contain null elements.", nameof(operations));
        }
        var call = new Call<TResult>(this, snapshot, context, cancellationToken);
        CancellationTokenRegistration registration = cancellationToken.UnsafeRegister(_ => Cancel(call), null);
        lock (sync)
        {
            call.Registration = registration;
            if (call.Finished) { _ = registration.Unregister(); }
            else if (cancellationToken.IsCancellationRequested) { CancelPending(call); }
            else if (snapshot.Length == 0) { Finish(call); }
            else { call.ArrivalNode = calls.AddLast(call); call.Node = ready.AddLast(call); }
            Admit();
        }
        return call.Completion.Task;
    }

    internal void UpdateLimit(int value)
    {
        lock (sync)
        {
            limit = value;
            Admit();
        }
    }

    internal void UpdateConfiguration(int value, SchedulingStrategy schedulingStrategy)
    {
        lock (sync)
        {
            limit = value;
            if (strategy != schedulingStrategy)
            {
                strategy = schedulingStrategy;
                draining = strategy == SchedulingStrategy.Sequential && occupied != 0;
            }
            Admit();
        }
    }

    private Call? NextCall()
    {
        if (draining)
        {
            if (occupied != 0) { return null; }
            draining = false;
        }
        Call? candidate = strategy == SchedulingStrategy.Sequential ? calls.First?.Value : ready.First?.Value;
        return candidate is not null && candidate.Next < candidate.Count ? candidate : null;
    }

    private void RemoveReady(Call call)
    {
        if (call.Node is not { } node) { return; }
        ready.Remove(node);
        call.Node = null;
    }

    private void Admit()
    {
        while (occupied < limit && NextCall() is { } call)
        {
            RemoveReady(call);
            if (call.Token.IsCancellationRequested) { CancelPending(call); continue; }
            int index = call.Next++;
            occupied++;
            call.Active++;
            _ = call.Reserved.Add(index);
            if (call.Next < call.Count)
            {
                call.Node = strategy == SchedulingStrategy.Sequential ? ready.AddFirst(call) : ready.AddLast(call);
            }
            call.Dispatch(index);
        }
    }

    private void Cancel(Call call)
    {
        lock (sync)
        {
            if (call.Finished) { return; }
            CancelPending(call);
            Admit();
        }
    }

    private void CancelPending(Call call)
    {
        RemoveReady(call);
        call.Cancelled = true;
        call.Next = call.Count;
        occupied -= call.Reserved.Count;
        call.Active -= call.Reserved.Count;
        call.Reserved.Clear();
        if (call.Active == 0) { Finish(call); }
    }

    private static void Finish(Call call)
    {
        call.Owner.RemoveReady(call);
        if (call.ArrivalNode is { } node) { call.Owner.calls.Remove(node); call.ArrivalNode = null; }
        call.Finished = true;
        // Unregister never waits for a cancellation callback that needs sync.
        _ = call.Registration.Unregister();
        call.Complete();
    }

    private abstract class Call(SendScheduler owner, int count, CancellationToken token)
    {
        internal readonly SendScheduler Owner = owner;
        internal readonly int Count = count;
        internal readonly CancellationToken Token = token;
        internal readonly HashSet<int> Reserved = [];
        internal LinkedListNode<Call>? Node;
        internal LinkedListNode<Call>? ArrivalNode;
        internal CancellationTokenRegistration Registration;
        internal int Next;
        internal int Active;
        internal bool Cancelled;
        internal bool Finished;
        internal abstract void Dispatch(int index);
        internal abstract void Complete();
    }

    private sealed class Call<TResult>(SendScheduler owner,
        Func<CancellationToken, Task<TResult>>[] operations, ExecutionContext? context, CancellationToken token) : Call(owner, operations.Length, token)
    {
        private readonly OperationOutcome<TResult>[] results = new OperationOutcome<TResult>[operations.Length];
        internal readonly TaskCompletionSource<IReadOnlyList<OperationOutcome<TResult>>> Completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

        internal override void Dispatch(int index)
        {
            // Never capture the admitting call/reload/cancellation context under the lock.
            _ = ThreadPool.UnsafeQueueUserWorkItem(operationIndex =>
            {
                if (context is null) { _ = RunAsync(operationIndex); }
                else { ExecutionContext.Run(context, state => { _ = RunAsync(operationIndex); }, null); }
            }, index, preferLocal: false);
        }

        private async Task RunAsync(int index)
        {
            lock (Owner.sync)
            {
                if (!Reserved.Contains(index)) { return; }
                if (Token.IsCancellationRequested)
                {
                    Owner.CancelPending(this);
                    Owner.Admit();
                    return;
                }
                // The successful cancellation check commits start under sync. Cancellation after
                // that decision signals the original token but cannot release this slot early.
                _ = Reserved.Remove(index);
            }
            Task<TResult>? operation = null;
            try
            {
                operation = operations[index](Token);
                results[index] = OperationOutcome<TResult>.Succeeded(await operation.ConfigureAwait(false));
            }
            catch (Exception exception)
            {
                results[index] = OperationOutcome<TResult>.Failed(operation is { IsFaulted: true }
                    ? operation.Exception.InnerExceptions : [exception]);
            }
            finally
            {
                lock (Owner.sync)
                {
                    Active--;
                    Owner.occupied--;
                    if (Token.IsCancellationRequested) { Owner.CancelPending(this); }
                    else if (Active == 0 && Next == Count) { Finish(this); }
                    Owner.Admit();
                }
            }
        }

        internal override void Complete()
        {
            if (Token.IsCancellationRequested || Cancelled)
            {
                _ = Completion.TrySetCanceled(Token);
                return;
            }
            _ = Completion.TrySetResult(Array.AsReadOnly(results));
        }
    }
}
