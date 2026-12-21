using Microsoft.Extensions.DependencyInjection;

namespace Hm.Messaging.Internal;

internal sealed class MessagingBuilder(IServiceCollection services) : IMessagingBuilder
{
    public IServiceCollection Services { get; } = services;
}
