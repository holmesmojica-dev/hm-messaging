using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Primitives;

namespace Hm.Messaging.Internal;

internal sealed class MessagingConfigurationMonitor : IDisposable
{
    private readonly Lock sync = new();
    private readonly IConfiguration configuration;
    private readonly Action<ConfigurationChangeResult>? callback;
    private readonly Queue<ConfigurationChangeResult> pending = new();
    private readonly string optionPath;
    private readonly IDisposable subscription;
    private string? lastObservedValue;
    private int currentEffectiveValue;
    private readonly bool initialized;
    private bool draining;
    private bool disposed;

    internal MessagingConfigurationMonitor(IConfiguration configuration, Action<ConfigurationChangeResult>? callback)
    {
        this.configuration = configuration;
        this.callback = callback;
        optionPath = MessagingConfiguration.OptionPath(configuration);
        subscription = ChangeToken.OnChange(
            () => new ReloadToken(configuration.GetReloadToken(), Drain), Observe);
        try
        {
            lock (sync)
            {
                // Registration validated an earlier value. This read is the independent,
                // silent initialization baseline; notifications racing it observe state afterwards.
                string? baseline = configuration[MessagingConfiguration.Key];
                (_, int effective, _) = MessagingConfiguration.InitialValue(baseline, optionPath);
                Scheduler = new SendScheduler(effective);
                lastObservedValue = baseline;
                currentEffectiveValue = effective;
                initialized = true;
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    internal SendScheduler Scheduler { get; }

    private void Observe()
    {
        lock (sync)
        {
            if (disposed || !initialized) { return; }

            string? requested = configuration[MessagingConfiguration.Key];
            if (string.Equals(requested, lastObservedValue, StringComparison.Ordinal)) { return; }

            lastObservedValue = requested;
            int previous = currentEffectiveValue;
            (ConfigurationChangeStatus status, int? value, string? reason) = MessagingConfiguration.Evaluate(requested);
            if (value is int effective && effective != previous)
            {
                Scheduler.UpdateLimit(effective);
                currentEffectiveValue = effective;
            }

            if (callback is not null)
            {
                pending.Enqueue(new ConfigurationChangeResult(optionPath, previous, requested,
                    currentEffectiveValue, status, reason));
            }
        }
    }

    private void Drain()
    {
        lock (sync)
        {
            if (disposed || !initialized || draining || pending.Count == 0) { return; }
            draining = true;
        }

        try
        {
            while (TryTake(out ConfigurationChangeResult? result))
            {
                MessagingConfiguration.Notify(callback!, result!);
            }
        }
        catch
        {
            lock (sync)
            {
                pending.Clear();
                draining = false;
            }
            throw;
        }
    }

    private bool TryTake(out ConfigurationChangeResult? result)
    {
        lock (sync)
        {
            // Claiming a notification and disposing the monitor are mutually exclusive.
            // A claimed callback may finish after Dispose; consumer code never runs under this lock.
            if (disposed || !pending.TryDequeue(out result))
            {
                result = null;
                draining = false;
                return false;
            }
            return true;
        }
    }

    public void Dispose()
    {
        lock (sync)
        {
            if (disposed) { return; }
            disposed = true;
            pending.Clear();
        }
        subscription.Dispose();
    }

    // ChangeToken.OnChange re-registers after Observe returns. Drain only after that
    // re-registration so a slow consumer does not block Core's root-token observations. An upstream
    // synchronous file-provider notification chain can still defer loading and delivering later values.
    private sealed class ReloadToken(IChangeToken token, Action drain) : IChangeToken
    {
        public bool HasChanged => token.HasChanged;
        public bool ActiveChangeCallbacks => token.ActiveChangeCallbacks;

        public IDisposable RegisterChangeCallback(Action<object?> callback, object? state)
        {
            return token.RegisterChangeCallback(value =>
            {
                callback(value);
                drain();
            }, state);
        }
    }
}
