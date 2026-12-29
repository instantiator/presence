using Presence.SocialFormat.Lib.Post;

namespace Presence.SocialFormat.Lib.Thread.Composition;

/// <summary>Writes the number that marks a post's place in its thread. Implement this for a style of your own.</summary>
public interface ICounterCreator
{
    /// <summary>Writes the number of a post, eg. <c>1.</c> or <c>/1</c>.</summary>
    /// <param name="index">The post's position in the thread, from 0. The length of the thread isn't known yet.</param>
    /// <param name="threadRules">Say where the number goes, among other things.</param>
    /// <param name="postRules">How each post is written. The number counts towards the length of the post.</param>
    string CreatePostCounter(int index, ThreadCompositionRules threadRules, PostRenderRules postRules);
}
