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

## Links

You can post links in markdown format, and these will either be displayed as a hyperlink that shows your text, or as a url, depending on the requirements of the network you're posting to.

```markdown
[Presence](https://instantiator.dev/presence)
```

You can also post raw links.

```markdown
https://instantiator.dev/presence
```

If a link's text is too long for a post, the text shown is shortened and ends with `…`. It still leads to the same address. The same happens to a raw `http` or `https` address that's too long for a post, even if it didn't respond when checked.

A network that shows the address in place of the text can't shorten it, so composing the thread fails.

## Images

You can post images in markdown format, and these will be displayed in the post that contains the text that they follow.

```markdown
![Presence icon](https://instantiator.dev/presence/images/icon.png)
```

A post holds a limited number of images (see [network constraints](network-constraints.md)). Any extra images move to the next post, or to a new one marked `(continued...)` if there isn't a next post.

### ALT text

Note that the text for a graphic (ie. in the example above, `Presence icon`) is provided as the ALT text, and it's required.

## Headings and other formatting

Other forms of formatting (headings, bold, italics, underline, strikethrough...) are ignored - these are not well supported across social networks.
