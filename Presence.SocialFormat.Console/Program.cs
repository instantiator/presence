using CommandLine;
using Presence.Console;
using Presence.SocialFormat.Lib.Constants;
using Presence.SocialFormat.Lib.DTO;
using Presence.SocialFormat.Lib.IO;
using Presence.SocialFormat.Lib.Networks;
using Presence.SocialFormat.Lib.Thread.Builder;

namespace Presence.SocialFormat.Console;

internal sealed class Program
{
    public sealed class Options : ConfigOptions
    {
        [Option('f', "input-file", Max = 1, Required = false, HelpText = "The file to format. Without this, the tool reads stdin, and needs --input-format.")]
        public override IEnumerable<string> InputPath { get; set; } = [];

        [Option('n', "networks", Required = false, HelpText = "Required, unless you only validate. The social networks to format for, separated by commas, without spaces, eg. AT,Mastodon. Give each one once. They're listed below.", Separator = ',', Min = 1)]
        public IEnumerable<EnumName<SocialNetwork>> Network { get; set; } = [];

        [Option('i', "input-format", Max = 1, Required = false, HelpText = "The format of the input: MD (markdown) or JSON. Without this, the end of the file's name decides: .md or .json")]
        public IEnumerable<EnumName<ThreadCompositionRequestInputFormat>> InputFormat { get; set; } = [];

        [Option('t', "title", Max = 1, Required = false, HelpText = "A title, for networks that need one, such as a Discord forum. Without this, it's the input's own title, a heading at its start, or its first sentence.")]
        public IEnumerable<string> Title { get; set; } = [];

        [Option('o', "output-format", Max = 1, Required = false, HelpText = "The format of the output: JSON to post it, MD for markdown, or HR for a summary to read yourself. Without this, it's JSON.")]
        public IEnumerable<EnumName<OutputFormat>> OutputFormat { get; set; } = [];

        protected override string? FindMissing() => Network.Any() ? null : "Required option 'n, networks' is missing.";

        /// <summary>Reads the text to format.</summary>
        public (ThreadCompositionRequest Request, ThreadCompositionRequestInputFormat Format) ReadRequest()
        {
            var path = InputPath.SingleOrDefault();
            var format = InputFormat.SingleOrDefault()?.Value
                ?? ThreadCompositionRequestInputReader.DetectFormat(path)
                ?? throw new ArgumentException($"Please specify the input format with -i. Use one of: {Helpers.EnumAsCSV(typeof(ThreadCompositionRequestInputFormat))}");
            return (ThreadCompositionRequestInputReader.Decode(format, path), format);
        }
    }

    /// <returns>0 if a thread was composed for every network, or 1 if anything failed.</returns>
    public static async Task<int> Main(string[] args)
    {
        return await ConfigOptions.RunAsync<Options>(args, HandleOptions, Validate, AllowedValues);
    }

    /// <summary>The values that some options accept, for the help.</summary>
    private static readonly string AllowedValues = $"""
        Allowed values, in capital letters or not:
          Input formats:   {Helpers.EnumAsCSV(typeof(ThreadCompositionRequestInputFormat))}
          Output formats:  {Helpers.EnumAsCSV(typeof(OutputFormat))}
          Social networks: {Helpers.EnumAsCSV(typeof(SocialNetwork))}

        """;

    /// <summary>Checks the input and configuration, if they were given. NB. It doesn't check links, as that uses the network.</summary>
    /// <returns>0, as anything wrong is an exception.</returns>
    private static Task<int> Validate(Options options)
    {
        var settings = options.ReadSettings();
        if (settings.Accounts.Count == 0 && !options.HasInput)
        {
            throw new ArgumentException("There's nothing to check. Give a thread, eg. with -f, or configuration, eg. with --json-path.");
        }

        foreach (var account in settings.Accounts)
        {
            // This throws if one isn't valid. Those in JSON have been checked already, but variables haven't
            foreach (var network in Enum.GetValues<SocialNetwork>()) { settings.ForThread(account, network); }
            System.Console.WriteLine($"Valid: settings for {account}");
        }
        if (settings.Accounts.Count > 0) { System.Console.WriteLine("This tool doesn't need credentials, so it can't say if any are missing. To check them, validate with the posting tool."); }

        if (options.HasInput)
        {
            options.ReadRequest();
            System.Console.WriteLine("Valid: the thread");
        }
        return Task.FromResult(0);
    }

    private static async Task<int> HandleOptions(Options options)
    {
        var settings = options.ReadSettings();
        var (request, inputFormat) = options.ReadRequest();
        if (options.Title.SingleOrDefault() is { } title && !string.IsNullOrWhiteSpace(title)) { request.Title = title; }
        if (inputFormat == ThreadCompositionRequestInputFormat.MD) { await request.CheckLinksAsync(); }
        var composers = options.Network.Select(network => ComposerFactory.ForNetwork(network.Value));
        var response = new ThreadBuilder(composers).WithRequest(request).WithSettings(settings).Build();
        var outputFormat = options.OutputFormat.SingleOrDefault()?.Value ?? OutputFormat.JSON;
        System.Console.WriteLine(ThreadCompositionResponseOutputWriter.Encode(outputFormat, response));

        foreach (var (name, thread) in response.ListThreads().Where(t => !t.Thread.Success))
        {
            System.Console.Error.WriteLine($"Error: The thread for {name} couldn't be composed: {thread.ExceptionMessage}");
        }
        return response.FullSuccess ? 0 : 1;
    }
}
