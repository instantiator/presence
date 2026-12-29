using System.Diagnostics.CodeAnalysis;

namespace Presence.SocialFormat.Lib.Helpers;

/// <summary>Checks on text.</summary>
public static class StringExtension
{
    /// <summary>Checks that text isn't null, empty or only spaces.</summary>
    /// <param name="text">The text to check.</param>
    /// <param name="name">What the text is, to begin the error message.</param>
    /// <exception cref="ArgumentException">There is no text.</exception>
    public static void RequireText([NotNull] this string? text, string? name = null)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException($"{name ?? "string"} cannot be empty or null.");
        }
    }
}