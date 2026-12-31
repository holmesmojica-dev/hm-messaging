using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Primitives;

namespace Hm.Messaging.Internal;

internal sealed class MessagingConfigurationMonitor : IDisposable
{
    private readonly Lock sync = new();
    private readonly IConfiguration configuration;
    private readonly Action<IReadOnlyList<ConfigurationChangeResult>>? callback;
    private readonly Queue<IReadOnlyList<ConfigurationChangeResult>> pending = new();
    private long version;
    private readonly string optionPath;
    private readonly IDisposable subscription;
    private string? lastObservedValue;
    private int currentEffectiveValue;
    private string? lastObservedStrategy;
    private bool lastObservedStrategyPresent;
    private SchedulingStrategy currentStrategy;
    private readonly string strategyPath;
    private readonly bool initialized;
    private bool draining;
    private bool disposed;

    internal MessagingConfigurationMonitor(IConfiguration configuration, Action<IReadOnlyList<ConfigurationChangeResult>>? callback)
    {
        this.configuration = configuration;
        this.callback = callback;
        optionPath = MessagingConfiguration.OptionPath(configuration);
        strategyPath = MessagingConfiguration.OptionPath(configuration, MessagingConfiguration.StrategyKey);
        subscription = ChangeToken.OnChange(
            () => new ReloadToken(configuration.GetReloadToken(), Drain), Observe);
        try
        {
            while (true)
            {
                long baselineVersion = Volatile.Read(ref version);
                // Consumer-supplied IConfiguration getters run outside internal locks.
                string? baseline = configuration[MessagingConfiguration.Key];
                (string? strategy, bool strategyPresent) = MessagingConfiguration.ReadStrategy(configuration);
                lock (sync)
                {
                    // A notification during either read requires a fresh, silent baseline.
                    if (baselineVersion != version) { continue; }
                    (_, int effective, _) = MessagingConfiguration.InitialValue(baseline, optionPath);
                    currentStrategy = MessagingConfiguration.InitialStrategy(strategy, strategyPresent, strategyPath);
                    lastObservedStrategy = strategy;
                    lastObservedStrategyPresent = strategyPresent;
                    Scheduler = new SendScheduler(effective, currentStrategy);
                    lastObservedValue = baseline;
                    currentEffectiveValue = effective;
                    initialized = true;
                    break;
                }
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
            if (disposed) { return; }
            version++;
            if (!initialized) { return; }
        }
        // ChangeToken.OnChange rearms only after observation; consumer getters need no Core lock.
        string? requestedLimit = configuration[MessagingConfiguration.Key];
        (string? requestedStrategy, bool strategyPresent) = MessagingConfiguration.ReadStrategy(configuration);
        lock (sync)
        {
            if (disposed) { return; }
            var results = new List<ConfigurationChangeResult>(2);
            int previous = currentEffectiveValue;
            SchedulingStrategy previousStrategy = currentStrategy;
            ObserveLimit(requestedLimit, results);
            ObserveStrategy(requestedStrategy, strategyPresent, results);
            if (currentEffectiveValue != previous || currentStrategy != previousStrategy)
            {
                Scheduler.UpdateConfiguration(currentEffectiveValue, currentStrategy);
            }
            if (callback is not null && results.Count != 0) { pending.Enqueue(results.AsReadOnly()); }
        }
    }

    private void ObserveLimit(string? requested, List<ConfigurationChangeResult> results)
    {
        if (string.Equals(requested, lastObservedValue, StringComparison.Ordinal)) { return; }
        lastObservedValue = requested;
        string previous = MessagingConfiguration.Text(currentEffectiveValue);
        (ConfigurationChangeStatus status, int? value, string? reason) = MessagingConfiguration.Evaluate(requested);
        if (value is int effective) { currentEffectiveValue = effective; }
        results.Add(new ConfigurationChangeResult(optionPath, previous, requested,
            MessagingConfiguration.Text(currentEffectiveValue), status, reason));
    }

    private void ObserveStrategy(string? requested, bool present, List<ConfigurationChangeResult> results)
    {
        if (present == lastObservedStrategyPresent && string.Equals(requested, lastObservedStrategy, StringComparison.Ordinal)) { return; }
        lastObservedStrategy = requested;
        lastObservedStrategyPresent = present;
        string previous = currentStrategy.ToString();
        (ConfigurationChangeStatus status, SchedulingStrategy? value, string? reason) = MessagingConfiguration.EvaluateStrategy(requested);
        if (value is SchedulingStrategy effective) { currentStrategy = effective; }
        results.Add(new ConfigurationChangeResult(strategyPath, previous, requested, currentStrategy.ToString(), status, reason));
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
            while (TryTake(out IReadOnlyList<ConfigurationChangeResult>? result))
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

    private bool TryTake(out IReadOnlyList<ConfigurationChangeResult>? result)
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
