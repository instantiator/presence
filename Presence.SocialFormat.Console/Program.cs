using CommandLine;
using Presence.Console;
using Presence.SocialFormat.Lib.Constants;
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

        [Option('n', "networks", Required = true, HelpText = "The social networks to format for, separated by commas, without spaces, eg. AT,Mastodon. Give each one once. They're listed below.", Separator = ',', Min = 1)]
        public IEnumerable<EnumName<SocialNetwork>> Network { get; set; } = [];

        [Option('i', "input-format", Max = 1, Required = false, HelpText = "The format of the input: MD (markdown) or JSON. Without this, the end of the file's name decides: .md or .json")]
        public IEnumerable<EnumName<ThreadCompositionRequestInputFormat>> InputFormat { get; set; } = [];

        [Option('t', "title", Max = 1, Required = false, HelpText = "A title, for networks that need one, such as a Discord forum. Without this, it's the input's own title, a heading at its start, or its first sentence.")]
        public IEnumerable<string> Title { get; set; } = [];

        [Option('o', "output-format", Max = 1, Required = false, HelpText = "The format of the output: JSON to post it, MD for markdown, or HR for a summary to read yourself. Without this, it's JSON.")]
        public IEnumerable<EnumName<OutputFormat>> OutputFormat { get; set; } = [];
    }

    /// <returns>0 if a thread was composed for every network, or 1 if anything failed.</returns>
    public static async Task<int> Main(string[] args)
    {
        return await ConfigOptions.RunAsync<Options>(args, HandleOptions, AllowedValues);
    }

    /// <summary>The values that some options accept, for the help.</summary>
    private static readonly string AllowedValues = $"""
        Allowed values, in capital letters or not:
          Input formats:   {Helpers.EnumAsCSV(typeof(ThreadCompositionRequestInputFormat))}
          Output formats:  {Helpers.EnumAsCSV(typeof(OutputFormat))}
          Social networks: {Helpers.EnumAsCSV(typeof(SocialNetwork))}

        """;

    private static async Task<int> HandleOptions(Options options)
    {
        try
        {
            var settings = options.ReadSettings();
            var inputPath = options.InputPath.SingleOrDefault();
            var inputFormat = options.InputFormat.SingleOrDefault()?.Value ?? ThreadCompositionRequestInputReader.DetectFormat(inputPath);
            if (inputFormat == null) { throw new ArgumentException($"Please specify the input format with -i. Use one of: {Helpers.EnumAsCSV(typeof(ThreadCompositionRequestInputFormat))}"); }
            var request = ThreadCompositionRequestInputReader.Decode(inputFormat.Value, inputPath);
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
        catch (Exception e)
        {
            System.Console.Error.WriteLine($"Error: {e.Message}");
            return 1;
        }
    }
}