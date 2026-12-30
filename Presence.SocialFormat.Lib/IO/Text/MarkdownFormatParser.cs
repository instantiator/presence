using System.Text.RegularExpressions;
using Presence.SocialFormat.Lib.Constants;
using Presence.SocialFormat.Lib.DTO;
using Presence.SocialFormat.Lib.Helpers;
using Presence.SocialFormat.Lib.Post;

namespace Presence.SocialFormat.Lib.IO.Text;

/// <summary>
/// Reads threads written in simplified markdown.
///
/// NB. This never uses the network. To find broken links, call <see cref="ThreadCompositionRequest.CheckLinksAsync"/> on the result.
/// </summary>
public class MarkdownFormatParser : IFormatParser
{
    private static readonly Regex LinkOrImage = new($"(?<image>!)?{RegexConstants.MdLinkRegex}");

    /// <summary>A tag, a web address, an opening bracket or quote before a web address, or else anything up to the next space.</summary>
    private static readonly Regex Word = new($@"{RegexConstants.TagRegex}|{RegexConstants.WebAddressRegex}|[(\[<'""‘“*]+(?=(?i:https?)://)|\S[^ ]*");

    /// <summary>
    /// Reads a thread's message and its tags.
    /// <list type="bullet">
    /// <item>A blank line starts a new post.</item>
    /// <item><c>#tag</c> adds a tag to the thread, wherever it's written.</item>
    /// <item><c>[text](address)</c> is a link, and so is a web address by itself.</item>
    /// <item><c>![description](address)</c> is an image. The address can be a file, eg. <c>file:images/icon.png</c>.</item>
    /// <item>Anything else is text, including markdown such as <c>**bold**</c>.</item>
    /// </list>
    /// </summary>
    /// <param name="text">The markdown. If it's empty, so is the request.</param>
    public ThreadCompositionRequest ToRequest(string text)
    {
        var snippets = text.Split('\n').SelectMany(ToSnippets).ToList();
        return new ThreadCompositionRequest
        {
            Message = snippets.Where(s => s.SnippetType != SnippetType.Tag).ToList(),
            Tags = snippets.Where(s => s.SnippetType == SnippetType.Tag).ToList()
        };
    }

    /// <summary>
    /// Reads one line, as a snippet for each word, tag, link and image.
    /// </summary>
    private static List<SocialSnippet> ToSnippets(string str)
    {
        if (string.IsNullOrWhiteSpace(str)) { return [new SocialSnippet { SnippetType = SnippetType.Break }]; }

        var line = str.Trim();
        var snippets = new List<SocialSnippet>();
        var position = 0;
        foreach (var link in LinkOrImage.Matches(line).Where(match => match.Groups["uri"].Value.ToUri() != null))
        {
            AddWords(snippets, line, position, link.Index);
            Add(snippets, line, link.Index, ToLinkOrImage(link));
            position = link.Index + link.Length;
        }
        AddWords(snippets, line, position, line.Length);
        return snippets;
    }

    /// <summary>
    /// Adds the words in part of a line that has no markdown links.
    /// </summary>
    private static void AddWords(List<SocialSnippet> snippets, string line, int start, int end)
    {
        foreach (Match word in Word.Matches(line[start..end]))
        {
            Add(snippets, line, start + word.Index, ToWord(word));
        }
    }

    /// <summary>
    /// Adds the snippet found at an index in a line, noting if it touches the one before.
    ///
    /// NB. Tags and images are taken out of the text, so nothing is joined to them, and a tag is joined to nothing.
    /// </summary>
    private static void Add(List<SocialSnippet> snippets, string line, int index, SocialSnippet snippet)
    {
        snippet.NoSpaceBefore = snippet.SnippetType != SnippetType.Tag
            && snippets.LastOrDefault()?.SnippetType is SnippetType.Text or SnippetType.Link
            && !char.IsWhiteSpace(line[index - 1]);
        snippets.Add(snippet);
    }

    private static SocialSnippet ToLinkOrImage(Match match) => new(
        match.Groups["text"].Value,
        match.Groups["image"].Success ? SnippetType.Image : SnippetType.Link,
        match.Groups["uri"].Value);

    private static SocialSnippet ToWord(Match match)
    {
        if (match.Groups["tag"].Success) { return new SocialSnippet(match.Groups["tag"].Value, SnippetType.Tag); }

        return match.Groups["address"].Success && match.Value.ToUri() != null
            ? new SocialSnippet(match.Value, SnippetType.Link, match.Value)
            : new SocialSnippet(match.Value);
    }
}
