using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Primitives;

namespace Hm.Messaging.Tests.Registration;

internal sealed class JsonConfigurationFixture : IDisposable
{
    internal const string Section = "Application:Messaging";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);
    private readonly string parent = Path.Combine(Path.GetTempPath(), "HmMessagingJsonTests");
    private readonly string directory;
    private readonly PhysicalFileProvider physicalFiles;
    private readonly ObservedFileProvider observedFiles;
    private readonly Channel<string?> completed = Channel.CreateUnbounded<string?>();
    internal IConfigurationRoot Root { get; }
    internal IConfiguration Configuration => Root.GetSection(Section);
    internal IChangeToken NextFileToken => observedFiles.LastToken!;

    internal JsonConfigurationFixture()
    {
        directory = Path.Combine(parent, Guid.NewGuid().ToString("N"));
        _ = Directory.CreateDirectory(directory);
        _ = Write("10");
        physicalFiles = new PhysicalFileProvider(directory) { UsePollingFileWatcher = false, UseActivePolling = false };
        observedFiles = new ObservedFileProvider(physicalFiles, RecordCompletedReload);
        Root = new ConfigurationBuilder().Add(new JsonConfigurationSource
        {
            FileProvider = observedFiles,
            Path = "appsettings.json",
            Optional = false,
            ReloadOnChange = true,
            ReloadDelay = 0
        }).Build();
    }

    internal string Write(string? value, bool includeOption = true)
    {
        string revision = Guid.NewGuid().ToString("N");
        var options = new Dictionary<string, object?>();
        if (includeOption) { options[nameof(MessagingOptions.MaxConcurrentSends)] = value; }
        var document = new Dictionary<string, object?>
        {
            ["Application"] = new Dictionary<string, object?> { ["Messaging"] = options },
            ["Revision"] = revision
        };
        string staged = Path.Combine(directory, $"{revision}.tmp");
        File.WriteAllText(staged, JsonSerializer.Serialize(document), new UTF8Encoding(false));
        File.Move(staged, Path.Combine(directory, "appsettings.json"), overwrite: true);
        return revision;
    }

    internal async Task WaitForReloadAsync(string revision, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);
        while (await completed.Reader.ReadAsync(timeout.Token) != revision) { }
    }

    private void RecordCompletedReload()
    {
        _ = completed.Writer.TryWrite(Root["Revision"]);
    }

    public void Dispose()
    {
        ((IDisposable)Root).Dispose();
        physicalFiles.Dispose();
        string resolved = Path.GetFullPath(directory);
        if (!resolved.StartsWith(Path.GetFullPath(parent) + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Refusing cleanup outside the test fixture directory.");
        }
        Directory.Delete(resolved, recursive: true);
    }

    // Observe completion outside Microsoft's entire file-provider callback, not merely JSON parsing.
    // This test-only wrapper preserves the real physical watcher, JSON parser, and reload pipeline.
    private sealed class ObservedFileProvider(IFileProvider provider, Action afterNotification) : IFileProvider
    {
        private IChangeToken? lastToken;
        internal IChangeToken? LastToken => Volatile.Read(ref lastToken);
        public IDirectoryContents GetDirectoryContents(string subpath)
        {
            return provider.GetDirectoryContents(subpath);
        }

        public IFileInfo GetFileInfo(string subpath)
        {
            return provider.GetFileInfo(subpath);
        }

        public IChangeToken Watch(string filter)
        {
            IChangeToken token = provider.Watch(filter);
            Volatile.Write(ref lastToken, token);
            return new ObservedToken(token, afterNotification);
        }
    }

    private sealed class ObservedToken(IChangeToken token, Action afterNotification) : IChangeToken
    {
        public bool HasChanged => token.HasChanged;
        public bool ActiveChangeCallbacks => token.ActiveChangeCallbacks;
        public IDisposable RegisterChangeCallback(Action<object?> callback, object? state)
        {
            return token.RegisterChangeCallback(value =>
            {
                try { callback(value); }
                finally { afterNotification(); }
            }, state);
        }
    }
}
