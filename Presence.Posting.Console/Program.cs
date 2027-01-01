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
        return await ConfigOptions.RunAsync<Options>([.. AddMissingTrue(args)], HandleOptions);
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
        try
        {
            var settings = options.ReadSettings();
            var threads = ReadThreads(options.InputPath.SingleOrDefault());
            settings.AddFromThread(threads.Settings);
            foreach (var account in settings.UnusedAccounts)
            {
                System.Console.Error.WriteLine($"Warning: {account} is in the JSON configuration, but {AccountSettings.AccountsName} doesn't list it. Nothing will be posted to it.");
            }

            var response = await PostThreads(settings, threads, options.AllowPartial.SingleOrDefault());
            return response.FullSuccess ? 0 : 1;
        }
        catch (Exception e)
        {
            System.Console.Error.WriteLine($"Error: {e.Message}");
            return 1;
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
