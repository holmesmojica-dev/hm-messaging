using Microsoft.Extensions.DependencyInjection;

namespace Hm.Messaging;

/// <summary>Enables fluent registration of providers and their dependencies using native .NET DI.</summary>
/// <remarks>Provider packages expose AddMessaging{ProviderName} extension methods accepting and returning
/// the same builder. Register each configured IMessagingProvider as a singleton through Services.
/// Multiple instances of the same type are supported when their provider identities differ.
/// This contract introduces neither a separate container nor a provider registry.</remarks>
/// <example>
/// <code>
/// using System;
/// using Hm.Messaging;
/// using Microsoft.Extensions.DependencyInjection;
///
/// namespace BuilderExamples;
/// public static class ProviderExtensions
/// {
///     public static IMessagingBuilder AddMessagingExample(this IMessagingBuilder builder,
///         Func&lt;IServiceProvider, IMessagingProvider&gt; createProvider)
///     {
///         builder.Services.AddSingleton(createProvider);
///         return builder;
///     }
/// }
/// </code>
/// </example>
/// <seealso cref="IMessagingProvider" />
public interface IMessagingBuilder
{
    /// <summary>Gets the original service collection for provider and dependency registrations.</summary>
    /// <value>The native service collection supplied by the consumer; no container has been built.</value>
    IServiceCollection Services { get; }
}
