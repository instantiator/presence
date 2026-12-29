using Presence.SocialFormat.Lib.Networks;
using Presence.SocialFormat.Lib.Thread.Composition;

namespace Presence.SocialFormat.Lib.Tests.Composition.Helpers;

/// <summary>Composers with posts of 100 characters and tags on every post, which differ in where they put the number.</summary>
public static class TestThreadComposer
{
    public static IThreadComposer Simple() => WithCounter(prefix: false, suffix: true);

    public static IThreadComposer SimpleWithCounterPrefix() => WithCounter(prefix: true, suffix: false);

    public static IThreadComposer SimpleWithoutCounters() => WithCounter(prefix: false, suffix: false);

    private static SimpleThreadComposer WithCounter(bool prefix, bool suffix) => new(
        SocialNetwork.Console,
        SimpleThreadComposer.SimpleThreadCompositionRules with { PostCounterPrefix = prefix, PostCounterSuffix = suffix });
}
