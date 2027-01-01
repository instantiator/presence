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

    [Option('e', "env-file", Required = false, HelpText = "Path to a file containing environment variables to use for configuration. (Variables that are already set override it.)")]
    public string? EnvPath { get; set; }

    [Option("json-path", Required = false, HelpText = "Path to a JSON file containing accounts and their settings. Repeat this to combine several: later ones override earlier ones.")]
    public IEnumerable<string> JsonPaths { get; set; } = [];

    [Option('j', "json-config", Required = false, HelpText = "JSON configuration, in the same form as a file for --json-path, which it overrides. (Don't put credentials here, as other programs can see them.)")]
    public IEnumerable<string> JsonConfig { get; set; } = [];

    [Option("json-parameter", Required = false, HelpText = "One setting, which overrides all others, eg. --json-parameter '$.NEWS.Mastodon.MaxLength: 500'. If its value is null, the setting is cleared. Repeat this to give several.")]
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
