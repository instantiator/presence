namespace Presence.SocialFormat.Console;

/// <summary>
/// A value that's given by its name, in any case.
///
/// The parser creates this from text. It can also read an enum by itself, but then accepts its numbers too, eg. 1 for AT.
/// </summary>
/// <param name="name">The name, as it was written.</param>
/// <exception cref="InvalidOperationException">There's no such name. The parser turns this into an error for the option.</exception>
internal sealed class EnumName<T>(string name) where T : struct, Enum
{
    /// <summary>The value with that name.</summary>
    public T Value { get; } = Enum.GetValues<T>().First(value => name.Trim().Equals($"{value}", StringComparison.OrdinalIgnoreCase));
}
