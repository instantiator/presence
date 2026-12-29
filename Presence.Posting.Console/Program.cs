using System.Text.Json;
using System.Text.RegularExpressions;
using CommandLine;
using DotEnv.Core;
using Presence.Posting.Lib.Connections;
using Presence.Posting.Lib.Constants;
using Presence.Posting.Lib.DTO;
using Presence.SocialFormat.Lib.DTO;
using Presence.SocialFormat.Lib.IO;
using Presence.SocialFormat.Lib.Networks;

namespace Presence.Posting.Console;

internal sealed class Program
{
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    public sealed class Options
    {
        [Option('f', "input-file", Required = false, HelpText = "Path to input file containing a thread composition response (leave blank to use stdin).")]
        public string? InputPath { get; set; }

        [Option('e', "env-file", Required = false, HelpText = "Path to a file containing environment variables to use for connections.", SetName = "config")]
        public string? EnvPath { get; set; }

        [Option('j', "json-config", Required = false, HelpText = "JSON configuration string, defining accounts and account credentials.", SetName = "config")]
        public string? JsonConfig { get; set; }

        [Option('p', "allow-partial", Required = false, HelpText = "Post to the accounts that can connect, even if others can't. (By default, nothing is posted unless every account can connect.)")]
        public bool AllowPartial { get; set; }
    }

    /// <returns>0 if every account was posted to, or 1 if anything failed.</returns>
    public static async Task<int> Main(string[] args)
    {
        var parser = new Parser((with) =>
        {
            with.AutoHelp = true;
            with.AutoVersion = true;
            with.CaseSensitive = false;
            with.HelpWriter = System.Console.Error;
        });

        return await parser
            .ParseArguments<Options>(args)
            .MapResult(HandleOptions, errors => Task.FromResult(errors.IsHelp() || errors.IsVersion() ? 0 : 1));
    }

    private static async Task<int> HandleOptions(Options options)
    {
        try
        {
            LoadConfig(options);
            var threads = ReadThreads(options.InputPath);
            var response = await PostThreads(threads, options.AllowPartial);
            return response.FullSuccess ? 0 : 1;
        }
        catch (Exception e)
        {
            System.Console.Error.WriteLine($"Error: {e.Message}");
            return 1;
        }
    }

    /// <summary>
    /// Adds any configuration given in the options to the environment.
    /// </summary>
    private static void LoadConfig(Options options)
    {
        if (options.EnvPath != null)
        {
            LoadEnvFile(options.EnvPath);
        }
        if (options.JsonConfig != null)
        {
            Environment.SetEnvironmentVariable(ConfigKeys.JsonDataEnvKey, options.JsonConfig);
        }
    }

    private static void LoadEnvFile(string path)
    {
        try
        {
            // DotEnv's own EnvLoader misreads relative paths, and names without an extension
            new EnvParser().Parse(File.ReadAllText(path));
        }
        catch (FileNotFoundException e)
        {
            throw new FileNotFoundException($"Environment file not found: {path}", path, e);
        }
        catch (ParserException e)
        {
            // The original error quotes the file, which holds credentials, so only the positions are kept
            var positions = Regex.Matches(e.Message, @"line \d+, col \d+").Select(match => match.Value);
            throw new InvalidDataException($"Environment file isn't valid: {path}. Each line should be: NAME=\"value\". Check: {string.Join("; ", positions)}");
        }
    }

    /// <summary>
    /// Reads the thread for each network, all of which must have been composed successfully.
    /// </summary>
    private static Dictionary<SocialNetwork, ComposedThread> ReadThreads(string? inputPath)
    {
        var threads = ThreadCompositionResponseInputReader.Decode(inputPath).Threads;
        var problems = threads
            .Where(thread => !thread.Value.Success)
            .Select(thread => $"{thread.Key}: {thread.Value.ExceptionMessage}")
            .ToList();

        return problems.Count == 0
            ? threads
            : throw new InvalidDataException($"Nothing was posted, because the thread couldn't be composed for {string.Join("; ", problems)}");
    }

    /// <summary>
    /// Posts to the accounts, and prints a summary.
    /// </summary>
    private static async Task<ThreadPostingResponse> PostThreads(Dictionary<SocialNetwork, ComposedThread> threads, bool allowPartial)
    {
        using var cancellation = new CancellationTokenSource();
        System.Console.CancelKeyPress += (_, pressed) =>
        {
            // The first Ctrl+C stops posting, and still prints the summary. A second one ends the program.
            pressed.Cancel = !cancellation.IsCancellationRequested;
            cancellation.Cancel();
        };

        var connections = ConnectionFactory.CreateConnections(Environment.GetEnvironmentVariables());
        try
        {
            var response = Summarise(await ThreadPoster.PostToAllAsync(connections, threads, allowPartial, cancellation.Token));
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
