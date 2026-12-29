namespace Presence.Console.Tests;

/// <summary>Input that several tests share.</summary>
internal static class Samples
{
    /// <summary>Markdown with more tags than fit in a post to Bluesky, so its thread can't be composed.</summary>
    public static readonly string TooManyTags = "Hello world " + string.Join(" ", Enumerable.Range(1000, 60).Select(number => $"#tag{number}"));
}
