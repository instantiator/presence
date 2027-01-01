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

    /// <summary>Settings at the very start of the markdown, between two lines of <c>---</c>.</summary>
    private static readonly Regex FrontMatter = new(@"^---[ \t]*\r?\n(.*\n)*?---[ \t]*(\r?\n|$)");

    /// <summary>The title in front matter, with or without quotes.</summary>
    private static readonly Regex FrontMatterTitle = new(@"^title[ \t]*:[ \t]*(?<quote>[""']?)(?<title>.*?)\k<quote>[ \t]*\r?$", RegexOptions.Multiline | RegexOptions.IgnoreCase);

    /// <summary>A title in front matter that continues on the next line, or uses YAML's <c>&gt;</c> or <c>|</c> to say that it will.</summary>
    private static readonly Regex LongFrontMatterTitle = new(@"^title[ \t]*:[ \t]*([|>][-+\d]*[ \t]*\r?$|.*\n[ \t]+\S)", RegexOptions.Multiline | RegexOptions.IgnoreCase);

    /// <summary>A main heading, if nothing comes before it.</summary>
    private static readonly Regex OpeningHeading = new(@"^\s*#[ \t]+(?<title>.+)");

    /// <summary>
    /// Reads a thread's title, message and tags.
    /// <list type="bullet">
    /// <item>The title is from the front matter, or else a <c># heading</c> at the top, which also stays in the message.</item>
    /// <item>Front matter isn't part of the message.</item>
    /// <item>A blank line starts a new post.</item>
    /// <item><c>#tag</c> adds a tag to the thread, wherever it's written.</item>
    /// <item><c>[text](address)</c> is a link, and so is a web address by itself.</item>
    /// <item><c>![description](address)</c> is an image. The address can be a file, eg. <c>file:images/icon.png</c>.</item>
    /// <item>Anything else is text, including markdown such as <c>**bold**</c>.</item>
    /// </list>
    /// </summary>
    /// <param name="text">The markdown. If it's empty, so is the request.</param>
    /// <exception cref="FormatException">The title in the front matter is on more than one line.</exception>
    public ThreadCompositionRequest ToRequest(string text)
    {
        // standard input can begin with a byte order mark, which would hide the front matter
        text = text.TrimStart('\uFEFF');
        var frontMatter = FrontMatter.Match(text).Value;
        var content = text[frontMatter.Length..];
        var snippets = content.Split('\n').SelectMany(ToSnippets).ToList();
        return new ThreadCompositionRequest
        {
            Title = FindTitle(frontMatter, content),
            Message = snippets.Where(s => s.SnippetType != SnippetType.Tag).ToList(),
            Tags = snippets.Where(s => s.SnippetType == SnippetType.Tag).ToList()
        };
    }

    /// <returns>The title, or null if neither place has one.</returns>
    private static string? FindTitle(string frontMatter, string content)
    {
        if (LongFrontMatterTitle.IsMatch(frontMatter)) { throw new FormatException("The title in the front matter has to be on one line, eg. title: Version 2 is out"); }

        var title = FrontMatterTitle.Match(frontMatter).Groups["title"].Value;
        if (!string.IsNullOrWhiteSpace(title)) { return title; }

        var heading = OpeningHeading.Match(content);
        return heading.Success ? LinkOrImage.Replace(heading.Groups["title"].Value, "${text}") : null;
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
