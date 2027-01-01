using System.Text.RegularExpressions;
using Presence.SocialFormat.Lib.Networks;

namespace Presence.SocialFormat.Lib.Config;

/// <summary>The parts of a setting's long name, eg. <c>NEWS_Mastodon_MaxLength</c>.</summary>
internal sealed record SettingName(string Account, SocialNetwork Network, string Setting)
{
    private static readonly Regex LongName = new($"^(.+)_({string.Join('|', Enum.GetNames<SocialNetwork>())})_(.+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>Begins the long name of every setting for an account on a network.</summary>
    public static string Start(string account, SocialNetwork network) => $"{account}_{network}_";

    /// <summary>Finds the parts of a long name. Null if it isn't one, as with most variables.</summary>
    public static SettingName? Parse(string name)
        => LongName.Match(name) is { Success: true } match
            ? new(match.Groups[1].Value, Enum.Parse<SocialNetwork>(match.Groups[2].Value, ignoreCase: true), match.Groups[3].Value)
            : null;
}
