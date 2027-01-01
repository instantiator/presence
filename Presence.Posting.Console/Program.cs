using System.Text.Json;
using CommandLine;
using Presence.Console;
using Presence.Posting.Lib.Connections;
using Presence.Posting.Lib.DTO;
using Presence.SocialFormat.Lib.Config;
using Presence.SocialFormat.Lib.DTO;
using Presence.SocialFormat.Lib.IO;

namespace Presence.Posting.Console;

internal sealed class Program
{
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    public sealed class Options : ConfigOptions
    {
        [Option('f', "input-file", Max = 1, Required = false, HelpText = "The formatted thread: a file of JSON from Presence.SocialFormat.Console. Without this, the tool reads stdin.")]
        public override IEnumerable<string> InputPath { get; set; } = [];

        [Option('p', "allow-partial", Max = 1, Required = false, HelpText = "true or false. By itself, it means true. Post to the accounts that can connect, even if others can't. Without this, nothing is posted unless they all can.")]
        public IEnumerable<bool> AllowPartial { get; set; } = [];
    }

    /// <returns>0 if every account was posted to, or 1 if anything failed.</returns>
    public static async Task<int> Main(string[] args)
    {
        return await ConfigOptions.RunAsync<Options>([.. AddMissingTrue(args)], HandleOptions, Validate);
    }

    /// <summary>Adds <c>true</c> after <c>--allow-partial</c> if it's by itself, as the parser needs a value.</summary>
    private static IEnumerable<string> AddMissingTrue(string[] args)
    {
        foreach (var (index, arg) in args.Index())
        {
            yield return arg;
            var isAllowPartial = arg.ToLowerInvariant() is "-p" or "--allow-partial";
            if (isAllowPartial && (index == args.Length - 1 || args[index + 1].StartsWith('-'))) { yield return "true"; }
        }
    }

    private static async Task<int> HandleOptions(Options options)
    {
        var settings = options.ReadSettings();
        var threads = ReadThreads(options.InputPath.SingleOrDefault());
        settings.AddFromThread(threads.Settings);
        WarnOfUnusedAccounts(settings);

        var response = await PostThreads(settings, threads, options.AllowPartial.SingleOrDefault());
        return response.FullSuccess ? 0 : 1;
    }

    /// <summary>Checks the configuration, and the formatted thread if there is one. Nothing is sent to any network.</summary>
    /// <returns>0 if nothing is wrong, or 1 if anything is. NB. Beyond placeholders, the form of a credential is only checked when connecting.</returns>
    private static Task<int> Validate(Options options)
    {
        var settings = options.ReadSettings();
        var threads = options.HasInput ? ReadThreads(options.InputPath.SingleOrDefault()) : null;
        settings.AddFromThread(threads?.Settings);
        WarnOfUnusedAccounts(settings);

        var placeholders = settings.FindPlaceholders();
        foreach (var placeholder in placeholders) { System.Console.Error.WriteLine($"Error: {placeholder}"); }

        // NB. none of these connect, so there's nothing to disconnect. This throws if anything else is wrong, so that it's listed too
        var connections = ConnectionFactory.CreateConnections(settings.All);
        if (placeholders.Count > 0) { return Task.FromResult(1); }

        var isValid = true;
        foreach (var connection in connections)
        {
            var name = $"{connection.Prefix} {connection.Network}";
            if (threads != null && threads.ThreadFor(connection.Prefix, connection.Network) == null)
            {
                System.Console.Error.WriteLine($"Error: {name}: {ThreadPoster.NoThread(connection)}");
                isValid = false;
                continue;
            }

            var warnings = threads == null ? [] : ThreadPoster.FindUnusedSettings(connection, threads, settings);
            foreach (var warning in warnings) { System.Console.Error.WriteLine($"{warning.Severity}: {name}: {warning.Message}"); }
            System.Console.WriteLine($"Valid: {name}");
        }
        System.Console.WriteLine(threads == null ? "No thread was given, so only the configuration was checked." : "Valid: the thread");
        return Task.FromResult(isValid ? 0 : 1);
    }

    private static void WarnOfUnusedAccounts(AccountSettings settings)
    {
        foreach (var account in settings.UnusedAccounts)
        {
            System.Console.Error.WriteLine($"Warning: {account} is in the JSON configuration, but {AccountSettings.AccountsName} doesn't list it. Nothing will be posted to it.");
        }
    }

    /// <summary>
    /// Reads the formatted threads, all of which must have been composed successfully.
    /// </summary>
    private static ThreadCompositionResponse ReadThreads(string? inputPath)
    {
        var threads = ThreadCompositionResponseInputReader.Decode(inputPath);
        var problems = threads.ListThreads()
            .Where(thread => !thread.Thread.Success)
            .Select(thread => $"{thread.Name}: {thread.Thread.ExceptionMessage}")
            .ToList();

        return problems.Count == 0
            ? threads
            : throw new InvalidDataException($"Nothing was posted, because the thread couldn't be composed for {string.Join("; ", problems)}");
    }

    /// <summary>
    /// Posts to the accounts, and prints a summary.
    /// </summary>
    private static async Task<ThreadPostingResponse> PostThreads(AccountSettings settings, ThreadCompositionResponse threads, bool allowPartial)
    {
        using var cancellation = new CancellationTokenSource();
        System.Console.CancelKeyPress += (_, pressed) =>
        {
            // The first Ctrl+C stops posting, and still prints the summary. A second one ends the program.
            pressed.Cancel = !cancellation.IsCancellationRequested;
            cancellation.Cancel();
        };

        var connections = ConnectionFactory.CreateConnections(settings.All);
        try
        {
            var response = Summarise(await ThreadPoster.PostToAllAsync(connections, threads, settings, allowPartial, cancellation.Token));
            System.Console.WriteLine(JsonSerializer.Serialize(response, Indented));
            return response;
        }
        finally
        {
            foreach (var connection in connections)
            {
                await connection.DisposeAsync();
            }
        }
    }

    /// <summary>
    /// Groups the results by account, and then by network.
    /// </summary>
    private static ThreadPostingResponse Summarise(IEnumerable<ThreadPostSummary> summaries) => new()
    {
        Summaries = summaries
            .GroupBy(summary => summary.AccountPrefix)
            .ToDictionary(account => account.Key, account => account.ToDictionary(summary => summary.Network))
    };
}
