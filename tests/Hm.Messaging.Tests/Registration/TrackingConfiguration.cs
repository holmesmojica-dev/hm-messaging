using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Primitives;

namespace Hm.Messaging.Tests.Registration;

// Observes real token registrations without changing the production monitoring contract.
internal sealed class TrackingConfiguration(IConfiguration configuration) : IConfiguration
{
    private int activeSubscriptions;
    private int registrations;
    internal Action? OnSubscribe { get; set; }
    internal Action? BeforeRead { get; set; }
    internal int ActiveSubscriptions => Volatile.Read(ref activeSubscriptions);
    internal int Registrations => Volatile.Read(ref registrations);

    private void Registered()
    {
        _ = Interlocked.Increment(ref activeSubscriptions);
        _ = Interlocked.Increment(ref registrations);
    }

    private void Completed()
    {
        _ = Interlocked.Decrement(ref activeSubscriptions);
    }

    public string? this[string key]
    {
        get { BeforeRead?.Invoke(); return configuration[key]; }
        set => configuration[key] = value;
    }

    public IEnumerable<IConfigurationSection> GetChildren()
    {
        return configuration.GetChildren();
    }

    public IConfigurationSection GetSection(string key)
    {
        return configuration.GetSection(key);
    }

    public IChangeToken GetReloadToken()
    {
        return new TrackedToken(configuration.GetReloadToken(), this);
    }

    private sealed class TrackedToken(IChangeToken token, TrackingConfiguration owner) : IChangeToken
    {
        public bool HasChanged => token.HasChanged;
        public bool ActiveChangeCallbacks => token.ActiveChangeCallbacks;

        public IDisposable RegisterChangeCallback(Action<object?> callback, object? state)
        {
            var registration = new Registration(owner);
            try
            {
                registration.Attach(token.RegisterChangeCallback(value =>
                {
                    registration.Complete();
                    callback(value);
                }, state));
                Action? onSubscribe = owner.OnSubscribe;
                owner.OnSubscribe = null;
                onSubscribe?.Invoke();
                return registration;
            }
            catch { registration.Dispose(); throw; }
        }
    }

    private sealed class Registration : IDisposable
    {
        private readonly TrackingConfiguration owner;
        private IDisposable? registration;
        private int active = 1;
        private int disposed;

        internal Registration(TrackingConfiguration owner)
        {
            this.owner = owner;
            owner.Registered();
        }

        internal void Complete()
        {
            if (Interlocked.Exchange(ref active, 0) == 1) { owner.Completed(); }
        }

        internal void Attach(IDisposable subscription)
        {
            _ = Interlocked.Exchange(ref registration, subscription);
            if (Volatile.Read(ref disposed) != 0) { Interlocked.Exchange(ref registration, null)?.Dispose(); }
        }

        public void Dispose()
        {
            _ = Interlocked.Exchange(ref disposed, 1);
            Complete();
            Interlocked.Exchange(ref registration, null)?.Dispose();
        }
    }
}
