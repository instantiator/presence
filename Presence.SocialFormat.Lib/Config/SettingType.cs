using System.Globalization;
using Presence.SocialFormat.Lib.Networks;

namespace Presence.SocialFormat.Lib.Config;

/// <summary>A setting that an account can have. <see cref="SettingTypes"/> lists them all.</summary>
/// <param name="Name">Its name, eg. <c>MaxLength</c>.</param>
/// <param name="Networks">The networks whose accounts can have it.</param>
public sealed record SettingType(string Name, params SocialNetwork[] Networks)
{
    /// <summary>
    /// What it's for, shown by editors as people write their configuration.
    ///
    /// NB. Leave out the default, and whether it's required, as they're added from <see cref="Default"/> and the network's account.
    /// </summary>
    public required string Description { get; init; }

    /// <summary>What happens on each network if it isn't given, eg. <c>false</c>. Null if there's nothing to say.</summary>
    public Func<SocialNetwork, string>? Default { get; init; }

    /// <summary>The only values that it can have, in any case. Empty if there's no such list.</summary>
    public IReadOnlyList<string> Values { get; init; } = [];

    /// <summary>
    /// Whether it says how to sign in to the network, so that it's never written in a formatted thread.
    ///
    /// The others say how threads look and are posted, so they go with the thread.
    /// </summary>
    public bool IsCredential { get; init; }

    /// <summary>Whether it only changes how threads are formatted. If so, the posting tool warns if its value isn't the one that a thread was formatted with.</summary>
    public bool IsForFormatting { get; init; }

    /// <summary>Checks a value. A blank one is fine, as it counts as not given.</summary>
    /// <returns>What to use instead, without repeating the value as it may be secret. Null if there's nothing wrong.</returns>
    public string? FindProblem(SocialNetwork network, string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) { return null; }
        if (Name == SettingTypes.MaxLength) { return FindLengthProblem(network, value.Trim()); }
        return Values.Count == 0 || Values.Contains(value.Trim(), StringComparer.OrdinalIgnoreCase)
            ? null
            : $"Use one of: {string.Join(", ", Values)}";
    }

    private static string? FindLengthProblem(SocialNetwork network, string value)
    {
        var limit = SettingTypes.LongestPost(network);
        if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var length) && length >= 1 && length <= (limit ?? int.MaxValue)) { return null; }
        return limit == null ? "Use a whole number, eg. 500" : $"Use a whole number, up to {limit}";
    }
}
