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
        [Option('f', "input-file", Required = false, HelpText = "The file to format. Without this, the tool reads stdin, and needs --input-format.")]
        public string? InputPath { get; set; }

        [Option('n', "networks", Required = true, HelpText = "The social networks to format for, separated by commas, without spaces, eg. AT,Mastodon. Give each one once. They're listed below.", Separator = ',', Min = 1)]
        public IEnumerable<SocialNetwork> Network { get; set; } = [];

        [Option('i', "input-format", Required = false, Default = null, HelpText = "The format of the input: MD (markdown) or JSON. Without this, the end of the file's name decides: .md or .json")]
        public ThreadCompositionRequestInputFormat? InputFormat { get; set; }

        [Option('t', "title", Required = false, HelpText = "A title, for networks that need one, such as a Discord forum. Without this, it's the input's own title, a heading at its start, or its first sentence.")]
        public string? Title { get; set; }

        [Option('o', "output-format", Required = false, Default = OutputFormat.JSON, HelpText = "The format of the output: JSON to post it, MD for markdown, or HR for a summary to read yourself.")]
        public OutputFormat OutputFormat { get; set; } = OutputFormat.JSON;
    }

    /// <returns>0 if a thread was composed for every network, or 1 if anything failed.</returns>
    public static async Task<int> Main(string[] args)
    {
        return await ConfigOptions.RunAsync<Options>(args, HandleOptions, HandleErrors);
    }

    private static int HandleErrors(IEnumerable<Error> errors)
    {
        System.Console.Error.WriteLine("Allowed values, with capital letters as shown:");
        System.Console.Error.WriteLine("  Input formats:   " + Helpers.EnumAsCSV(typeof(ThreadCompositionRequestInputFormat)));
        System.Console.Error.WriteLine("  Output formats:  " + Helpers.EnumAsCSV(typeof(OutputFormat)));
        System.Console.Error.WriteLine("  Social networks: " + Helpers.EnumAsCSV(typeof(SocialNetwork)));
        return errors.IsHelp() || errors.IsVersion() ? 0 : 1;
    }

    private static async Task<int> HandleOptions(Options options)
    {
        try
        {
            var settings = options.ReadSettings();
            var inputFormat = options.InputFormat ?? ThreadCompositionRequestInputReader.DetectFormat(options.InputPath);
            if (inputFormat == null) { throw new ArgumentException($"Please specify the input format with -i. Use one of: {Helpers.EnumAsCSV(typeof(ThreadCompositionRequestInputFormat))}"); }
            var request = ThreadCompositionRequestInputReader.Decode(inputFormat.Value, options.InputPath);
            if (!string.IsNullOrWhiteSpace(options.Title)) { request.Title = options.Title; }
            if (inputFormat == ThreadCompositionRequestInputFormat.MD) { await request.CheckLinksAsync(); }
            var composers = options.Network.Select(ComposerFactory.ForNetwork);
            var response = new ThreadBuilder(composers).WithRequest(request).WithSettings(settings).Build();
            System.Console.WriteLine(ThreadCompositionResponseOutputWriter.Encode(options.OutputFormat, response));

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