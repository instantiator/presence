# Create threads with markdown

A heavily simplified markdown-a-like format can be used to represent thread content, which can be interpreted by the reader.

Draft your content using simple markdown links, images, and text.

Examples are in the `SampleData/` directory.

## Text and post breaks

```markdown
Here is some text that will be used to create posts. It can run on for as long as you like, and it will be wrapped into a thread of posts.

Leaving a gap between text will force a 'break' - ie. it will start a new post in the thread.
```

Several blank lines in a row count as one break, and blank lines at the start or end are ignored. A thread never contains a blank post.

A word too long to fit a post by itself (including a long passage written without spaces) is split across posts, without breaking up a visible character such as an emoji.

## Titles

Some networks need a title for each thread, such as a [Discord forum](networks/setup-discord.md#post-to-a-forum). Others ignore it.

Give it in a block at the very start of the file, between two lines of `---`:

```markdown
---
title: Version 2 is out
---

We've been working on this for months.
```

This block is called front matter. It's never posted, and only `title` is used. The title has to be on one line, or nothing is formatted and you get an error. It can be in quotes.

Presence uses the first of these that it finds:

1. The `--title` option of [`Presence.SocialFormat.Console`](../cli/presence-social-format-console.md), or the `title` input of the [`format-thread` action](../gha/format-and-post-with-gha.md)
2. The `title` in the front matter
3. A `# heading`, if it's the first thing in the text
4. The first sentence, or the description of the image if the first post is only an image

A heading that's used as the title is still posted as text, on every network. If you also post to networks without titles, use front matter instead.

The first sentence can end too early, eg. after `Dr.`, so give a title if yours has an abbreviation like that.

## Links

You can post links in markdown format. Where a network can link text, your text becomes the link. Otherwise, eg. on Mastodon, the address follows your text: `Presence (https://instantiator.dev/presence)`.

```markdown
[Presence](https://instantiator.dev/presence)
```

You can also post a web address by itself. It must start with `http://` or `https://`.

```markdown
https://instantiator.dev/presence
```

If a link's text is too long for a post, the text shown is shortened and ends with `…`. It still leads to the same address. The same happens to an address by itself.

Some networks count the whole address towards a post's limit, as [Slack](network-constraints.md#how-slack-counts-characters) and [Discord](network-constraints.md#how-discord-counts-characters) do. If the address doesn't fit in a post by itself, composing the thread fails.

Punctuation next to a link stays next to it, and isn't part of the link:

```markdown
Read the [guide](https://instantiator.dev/presence), (or visit https://instantiator.dev).
```

### Broken links

`Presence.SocialFormat.Console` checks each `[text](address)` link and image before it formats the thread. It stops with an error if the page doesn't exist, or if the site can't be reached.

An address by itself is always a link, and isn't checked.

## Tags

Start a word with `#` to make it a tag. Tags can have letters from any language, numbers, `_` and `-`.

```markdown
Coffee is served #café #日本
```

Tags are taken out of the text, and added to the end of the first post or of every post, depending on the network. To choose, set [`TagsOnAllPosts`](configuration.md#tagsonallposts).

## Images

You can post images in markdown format, and these will be displayed in the post that contains the text that they follow.

```markdown
![Presence icon](https://instantiator.dev/presence/images/icon.png)
```

A post holds a limited number of images (see [network constraints](network-constraints.md)). Any extra images move to the next post, or to a new one marked `(continued...)` if there isn't a next post.

### ALT text

Note that the text for a graphic (ie. in the example above, `Presence icon`) is provided as the ALT text, and it's required.

## Headings and other formatting

Other forms of formatting (headings, bold, italics, underline, strikethrough...) are not supported, and are posted just as you typed them (though a `# heading` at the top can also be [the title](#titles)) - these are not well supported across social networks.
