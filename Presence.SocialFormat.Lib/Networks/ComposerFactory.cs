using System.Collections.Frozen;
using Presence.SocialFormat.Lib.Thread.Composition;

namespace Presence.SocialFormat.Lib.Networks;

/// <summary>
/// Creates the <see cref="IThreadComposer"/> for a social network.
///
/// Composers are found by reflection, so this doesn't need to change when a network is added.
/// </summary>
public class ComposerFactory
{
    private static readonly FrozenDictionary<SocialNetwork, Type> ComposerTypes = typeof(ComposerFactory).Assembly
        .GetTypes()
        .Where(IsNetworkComposer)
        .ToFrozenDictionary(type => Create(type).Identity.Network);

    /// <summary>
    /// The social networks that threads can be composed for.
    /// </summary>
    public static IReadOnlyCollection<SocialNetwork> SupportedNetworks => ComposerTypes.Keys;

    /// <summary>
    /// Creates a new composer for a network, with its default rules.
    /// </summary>
    /// <exception cref="NotSupportedException">There is no composer for the network.</exception>
    public static IThreadComposer ForNetwork(SocialNetwork network)
        => ComposerTypes.TryGetValue(network, out var type)
            ? Create(type)
            : throw new NotSupportedException($"No composer implemented for network: {network}");

    /// <summary>
    /// Whether a type composes threads for one particular network.
    ///
    /// NB. <see cref="SimpleThreadComposer"/> doesn't: it's the base for those that do, and works with any network.
    /// </summary>
    private static bool IsNetworkComposer(Type type)
        => type.IsAssignableTo(typeof(IThreadComposer)) && !type.IsAbstract && type != typeof(SimpleThreadComposer);

    /// <summary>
    /// Creates a composer, using the default value of each constructor parameter.
    /// </summary>
    private static IThreadComposer Create(Type composerType)
    {
        var constructor = composerType.GetConstructors().Single();
        var defaults = constructor.GetParameters().Select(parameter => parameter.DefaultValue).ToArray();
        return (IThreadComposer)constructor.Invoke(defaults);
    }
}
