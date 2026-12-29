using System.Collections.Frozen;
using System.Reflection;
using Presence.SocialFormat.Lib.Thread.Composition;

namespace Presence.SocialFormat.Lib.Networks;

/// <summary>
/// Discovers and creates <see cref="IThreadComposer"/> instances for supported social networks.
/// </summary>
public class ComposerFactory
{
    private static readonly FrozenDictionary<SocialNetwork, Func<IThreadComposer>> Composers = DiscoverComposers();

    /// <summary>
    /// Social networks with a discovered <see cref="IThreadComposer"/> implementation.
    /// </summary>
    public static IReadOnlyCollection<SocialNetwork> SupportedNetworks => Composers.Keys;

    /// <summary>
    /// Creates a new <see cref="IThreadComposer"/> for <paramref name="network"/>.
    /// </summary>
    public static IThreadComposer ForNetwork(SocialNetwork network)
        => Composers.TryGetValue(network, out var create)
            ? create()
            : throw new NotSupportedException($"No composer implemented for network: {network}");

    private static FrozenDictionary<SocialNetwork, Func<IThreadComposer>> DiscoverComposers()
    {
        var factories = new Dictionary<SocialNetwork, Func<IThreadComposer>>();

        foreach (var type in typeof(ComposerFactory).Assembly.GetTypes())
        {
            if (type.IsAbstract || type.IsInterface || type == typeof(SimpleThreadComposer))
            {
                continue;
            }

            if (!typeof(IThreadComposer).IsAssignableFrom(type))
            {
                continue;
            }

            var ctor = type
                .GetConstructors(BindingFlags.Public | BindingFlags.Instance)
                .FirstOrDefault(c => c.GetParameters().All(p => p.IsOptional));

            if (ctor is null)
            {
                continue;
            }

            var defaultArgs = ctor
                .GetParameters()
                .Select(p => p.HasDefaultValue ? p.DefaultValue : null)
                .ToArray();

            var probe = (IThreadComposer)ctor.Invoke(defaultArgs);
            factories[probe.Identity.Network] = () => (IThreadComposer)ctor.Invoke(defaultArgs);
        }

        return factories.ToFrozenDictionary();
    }
}
