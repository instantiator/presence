using CommandLine;
using Presence.SocialFormat.Lib.Constants;
using Presence.SocialFormat.Lib.IO;
using Presence.SocialFormat.Lib.Networks;
using Presence.SocialFormat.Lib.Thread.Builder;

namespace Presence.SocialFormat.Console;

internal sealed class Program
{
    public sealed class Options
    {
        [Option('f', "input-file", Required = false, HelpText = "Path to input file containing a composition request (leave blank to use stdin).")]
        public string? InputPath { get; set; }

        [Option('n', "networks", Required = true, HelpText = "Social networks to generate for, a comma-separated list without whitespace.", Separator = ',', Min = 1)]
        public IEnumerable<SocialNetwork> Network { get; set; } = [];

        [Option('i', "input-format", Required = false, Default = null, HelpText = $"Specify the input format. (Leave blank to detect from the input filename extension.)")]
        public ThreadCompositionRequestInputFormat? InputFormat { get; set; }

        [Option('t', "title", Required = false, HelpText = "A title, for networks that need one, such as a Discord forum. (Leave blank to use the title or heading in the markdown, or else the first sentence.)")]
        public string? Title { get; set; }

        [Option('o', "output-format", Required = false, Default = OutputFormat.JSON, HelpText = $"Set the output format.")]
        public OutputFormat OutputFormat { get; set; } = OutputFormat.JSON;
    }

    /// <returns>0 if a thread was composed for every network, or 1 if anything failed.</returns>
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
            .MapResult(HandleOptions, errors => Task.FromResult(HandleErrors(errors)));
    }

    private static int HandleErrors(IEnumerable<Error> errors)
    {
        System.Console.Error.WriteLine("Supported constants:");
        System.Console.Error.WriteLine("  Input formats:   " + Helpers.EnumAsCSV(typeof(ThreadCompositionRequestInputFormat)));
        System.Console.Error.WriteLine("  Output formats:  " + Helpers.EnumAsCSV(typeof(OutputFormat)));
        System.Console.Error.WriteLine("  Social networks: " + Helpers.EnumAsCSV(typeof(SocialNetwork)));
        return errors.IsHelp() || errors.IsVersion() ? 0 : 1;
    }

    private static async Task<int> HandleOptions(Options options)
    {
        try
        {
            var inputFormat = options.InputFormat ?? ThreadCompositionRequestInputReader.DetectFormat(options.InputPath);
            if (inputFormat == null) { throw new ArgumentException($"Please specify the input format with -i. Use one of: {Helpers.EnumAsCSV(typeof(ThreadCompositionRequestInputFormat))}"); }
            var request = ThreadCompositionRequestInputReader.Decode(inputFormat.Value, options.InputPath);
            if (!string.IsNullOrWhiteSpace(options.Title)) { request.Title = options.Title; }
            if (inputFormat == ThreadCompositionRequestInputFormat.MD) { await request.CheckLinksAsync(); }
            var composers = options.Network.Select(ComposerFactory.ForNetwork);
            var response = new ThreadBuilder(composers).WithRequest(request).Build();
            System.Console.WriteLine(ThreadCompositionResponseOutputWriter.Encode(options.OutputFormat, response));

            foreach (var (network, thread) in response.Threads.Where(t => !t.Value.Success))
            {
                System.Console.Error.WriteLine($"Error: The thread for {network} couldn't be composed: {thread.ExceptionMessage}");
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