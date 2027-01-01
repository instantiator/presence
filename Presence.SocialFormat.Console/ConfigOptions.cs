using System.Collections;
using System.Text.RegularExpressions;
using CommandLine;
using DotEnv.Core;
using Presence.SocialFormat.Lib.Config;

namespace Presence.Console;

/// <summary>
/// The options for configuration, which are the same for both tools.
///
/// NB. This file is part of both: the posting tool's project links to it.
/// </summary>
internal abstract class ConfigOptions
{
    private static readonly string[] Repeatable = ["json-path", "j, json-config", "json-parameter"];

    [Option('e', "env-file", Required = false, HelpText = "A file of variables to use for configuration, eg. .env. It overrides JSON, and variables that are already set override it.")]
    public string? EnvPath { get; set; }

    [Option("json-path", Required = false, HelpText = "A JSON file of accounts and their settings. Repeat this to combine several: later ones win.")]
    public IEnumerable<string> JsonPaths { get; set; } = [];

    [Option('j', "json-config", Required = false, HelpText = "JSON, in the same form as a file for --json-path, which it overrides. Repeat this to combine several: later ones win. Don't put credentials here, as other programs can see them.")]
    public IEnumerable<string> JsonConfig { get; set; } = [];

    [Option("json-parameter", Required = false, HelpText = "One setting, which overrides all others, eg. --json-parameter '$.NEWS.Mastodon.MaxLength: 500'. Repeat this to give several: later ones win. Don't put credentials here.")]
    public IEnumerable<string> JsonParameters { get; set; } = [];

    /// <summary>
    /// Reads the command line, and runs the tool. This prints any mistakes, or the help if that's what was asked for.
    /// </summary>
    /// <returns>The exit code.</returns>
    public static async Task<int> RunAsync<T>(string[] args, Func<T, Task<int>> run, Func<IEnumerable<Error>, int> handleErrors)
    {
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
            with.HelpWriter = System.Console.Error;
        });
        return await parser.ParseArguments<T>(args).MapResult(run, errors => Task.FromResult(handleErrors(errors)));
    }

    /// <summary>Reads and combines the configuration from the options and the environment.</summary>
    public AccountSettings ReadSettings()
    {
        var variables = Environment.GetEnvironmentVariables();
        var envFile = new Hashtable();
        if (EnvPath != null)
        {
            LoadEnvFile(EnvPath);
            foreach (DictionaryEntry loaded in Environment.GetEnvironmentVariables())
            {
                if (!variables.Contains(loaded.Key)) { envFile[loaded.Key] = loaded.Value; }
            }
        }
        return new AccountSettings(variables, envFile, JsonPaths, JsonConfig, JsonParameters);
    }

    /// <summary>Adds the file's variables to the environment, except for those already there.</summary>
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
}
