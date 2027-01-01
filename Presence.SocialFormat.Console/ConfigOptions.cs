using System.Collections;
using System.Reflection;
using System.Text.RegularExpressions;
using CommandLine;
using CommandLine.Text;
using DotEnv.Core;
using Presence.SocialFormat.Lib.Config;

namespace Presence.Console;

/// <summary>
/// The options for configuration, which are the same for both tools.
///
/// Each option is a list, even if it takes one value. That's the only kind that the parser refuses without a value.
///
/// NB. This file is part of both: the posting tool's project links to it.
/// </summary>
internal abstract class ConfigOptions
{
    /// <summary>Put this before the options to check them, and do nothing else.</summary>
    private const string ValidateVerb = "validate";

    private static readonly string[] Repeatable = ["json-path", "j, json-config", "json-parameter"];

    /// <summary>The file to read, if it isn't stdin. Each tool describes this option for itself.</summary>
    public abstract IEnumerable<string> InputPath { get; set; }

    [Option('e', "env-file", Max = 1, Required = false, HelpText = "A file of variables to use for configuration, eg. .env. It overrides JSON, and variables that are already set override it.")]
    public IEnumerable<string> EnvPath { get; set; } = [];

    [Option("json-path", Required = false, HelpText = "A JSON file of accounts and their settings. Repeat this to combine several: later ones win.")]
    public IEnumerable<string> JsonPaths { get; set; } = [];

    [Option('j', "json-config", Required = false, HelpText = "JSON, in the same form as a file for --json-path, which it overrides. Repeat this to combine several: later ones win. Don't put credentials here, as other programs can see them.")]
    public IEnumerable<string> JsonConfig { get; set; } = [];

    [Option("json-parameter", Required = false, HelpText = "One setting, which overrides all others, eg. --json-parameter '$.NEWS.Mastodon.MaxLength: 500'. If its value is null, the setting is cleared. Repeat this to give several: later ones win. Don't put credentials here.")]
    public IEnumerable<string> JsonParameters { get; set; } = [];

    /// <summary>Everything that isn't part of an option, which is always a mistake.</summary>
    [Value(0, Hidden = true)]
    public IEnumerable<string> ExtraWords { get; set; } = [];

    /// <summary>Whether there's anything to read. A blank <c>stdin</c> doesn't count, as some systems always provide one.</summary>
    public bool HasInput => InputPath.Any() || (System.Console.IsInputRedirected && System.Console.In.Peek() != -1);

    /// <summary>Describes an option that the tool can't run without, or returns null if it has them all. They're not needed to validate.</summary>
    protected virtual string? FindMissing() => null;

    /// <summary>
    /// Reads the command line, and runs the tool. This prints any errors, or the help if that's what was asked for.
    /// </summary>
    /// <param name="args">The command line.</param>
    /// <param name="run">Runs the tool, and returns its exit code.</param>
    /// <param name="validate">Checks the input and configuration, without using the network, and returns the exit code.</param>
    /// <param name="helpFooter">Anything to add after the list of options in the help.</param>
    /// <returns>The exit code.</returns>
    public static async Task<int> RunAsync<T>(string[] args, Func<T, Task<int>> run, Func<T, Task<int>> validate, string helpFooter = "") where T : ConfigOptions
    {
        var onlyValidate = ValidateVerb.Equals(args.FirstOrDefault(), StringComparison.OrdinalIgnoreCase);
        if (onlyValidate) { args = args[1..]; }

        // The parser lets every option be repeated, or none, so this finds those that shouldn't be
        using var strict = new Parser(with => with.CaseSensitive = false);
        var repeated = strict.ParseArguments<T>(args).Errors.OfType<RepeatedOptionError>().FirstOrDefault(error => !Repeatable.Contains(error.NameInfo.NameText));
        if (repeated != null)
        {
            System.Console.Error.WriteLine($"Error: Option '{repeated.NameInfo.NameText}' can only be given once.");
            return 1;
        }

        using var parser = new Parser(with =>
        {
            with.AutoHelp = true;
            with.AutoVersion = true;
            with.CaseSensitive = false;
            with.AllowMultiInstance = true;
        });
        var result = parser.ParseArguments<T>(args);
        if (result.Errors.IsHelp() || result.Errors.IsVersion())
        {
            System.Console.WriteLine(HelpText.AutoBuild(result, parser.Settings.MaximumDisplayWidth));
            if (result.Errors.IsHelp()) { System.Console.Write(helpFooter + ValidateHelp); }
            return 0;
        }

        if ((FindMistake(result) ?? (onlyValidate ? null : result.Value.FindMissing())) is { } mistake)
        {
            System.Console.Error.WriteLine($"Error: {mistake}");
            System.Console.Error.WriteLine("To see every option, use --help");
            return 1;
        }

        try
        {
            return await (onlyValidate ? validate : run)(result.Value);
        }
        catch (Exception e)
        {
            // Some have a line for each problem
            foreach (var problem in e.Message.Split('\n')) { System.Console.Error.WriteLine($"Error: {problem}"); }
            return 1;
        }
    }

    private static string ValidateHelp => $"""
        To only check the input and configuration, without using the network, put {ValidateVerb} first:
          {Assembly.GetExecutingAssembly().GetName().Name} {ValidateVerb} --json-path presence.json

        """;

    /// <summary>Describes what's wrong with the command line, or returns null if nothing is. NB. This never shows a value that could be secret.</summary>
    private static string? FindMistake<T>(ParserResult<T> result) where T : ConfigOptions
    {
        // One mistake can cause others, eg. the value of a misspelt option looks like part of the option before it
        if (result.Errors.FirstOrDefault() is { } error) { return Describe<T>(error); }
        if (result.Value.EnvPath.Any(string.IsNullOrWhiteSpace)) { return "Option 'e, env-file' needs a value."; }
        if (result.Value.InputPath.Any(string.IsNullOrWhiteSpace)) { return "Option 'f, input-file' needs a value."; }

        var extra = result.Value.ExtraWords.Select(word => Regex.IsMatch(word, @"^[\w./\-]+$") ? word : "(not shown, in case it's secret)").ToList();
        return extra.Count == 0
            ? null
            : $"This isn't part of an option: {string.Join(" ", extra)}. Put a value in quotes if it has spaces, and name a file with -f.";
    }

    private static string Describe<T>(Error error) => error switch
    {
        BadFormatConversionError { NameInfo: var name } => $"Option '{name.NameText}' isn't valid. Use one of: {string.Join(", ", AllowedValues<T>(name))}",
        MissingValueOptionError { NameInfo: var name } => $"Option '{name.NameText}' needs a value.",
        // The parser can't read these after =, eg. if they begin with a space or have several lines
        BadFormatTokenError { Token: var token } => $"{NameOnly(token)} has no value, or one that can't follow =. Put a space before the value instead.",
        UnknownOptionError { Token: var token } => $"{NameOnly(token)} isn't recognised.",
        _ => SentenceBuilder.Create().FormatError(error)
    };

    /// <summary>Describes an option by its name, without a value that was joined to it.</summary>
    private static string NameOnly(string token)
        => Regex.Match(token, @"^-*([\w-]+)") is { Success: true } match ? $"Option '{match.Groups[1].Value}'" : "An option";

    /// <summary>The values that an option accepts, if it only accepts some.</summary>
    private static string[] AllowedValues<T>(NameInfo name)
    {
        var option = typeof(T).GetProperties().First(property => property.GetCustomAttribute<OptionAttribute>()?.LongName == name.LongName);
        var type = option.PropertyType.GetGenericArguments().Single();
        return type == typeof(bool) ? ["true", "false"] : Enum.GetNames(type.GetGenericArguments().Single());
    }

    /// <summary>Reads and combines the configuration from the options and the environment.</summary>
    public AccountSettings ReadSettings()
    {
        var variables = Environment.GetEnvironmentVariables();
        var envFile = new Hashtable();
        if (EnvPath.SingleOrDefault() is { } envPath)
        {
            LoadEnvFile(envPath);
            foreach (DictionaryEntry loaded in Environment.GetEnvironmentVariables())
            {
                if (string.IsNullOrWhiteSpace((string?)variables[loaded.Key])) { envFile[loaded.Key] = loaded.Value; }
            }
        }
        return new AccountSettings(variables, envFile, JsonPaths, JsonConfig, JsonParameters);
    }

    /// <summary>Adds the file's variables to the environment, except for those already there. A blank one doesn't count.</summary>
    private static void LoadEnvFile(string path)
    {
        try
        {
            // DotEnv's own EnvLoader misreads relative paths, and names without an extension
            var content = File.ReadAllText(path);
            foreach (DictionaryEntry variable in Environment.GetEnvironmentVariables())
            {
                // DotEnv won't replace a blank. Others are kept, as the file can refer to them, eg. ${NAME}
                var isBlank = string.IsNullOrWhiteSpace((string?)variable.Value);
                if (isBlank && Regex.IsMatch(content, $@"\b{Regex.Escape((string)variable.Key)}\s*=")) { Environment.SetEnvironmentVariable((string)variable.Key, null); }
            }
            new EnvParser().Parse(content);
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
}
