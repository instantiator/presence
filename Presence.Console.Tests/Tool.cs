using System.Diagnostics;

namespace Presence.Console.Tests;

/// <summary>What a tool printed, and the code it exited with.</summary>
internal sealed record ToolResult(int ExitCode, string Output, string Errors);

/// <summary>
/// Runs the real command line tools, each in its own process.
///
/// NB. Their current folder is the one for temporary files, as people rarely run a tool from its own folder.
/// </summary>
internal static class Tool
{
    public static Task<ToolResult> FormatAsync(string input, params string[] arguments)
        => RunAsync("Presence.SocialFormat.Console", input, [], arguments);

    /// <param name="input">The markdown or JSON to format.</param>
    /// <param name="settings">The only settings the tool can see.</param>
    /// <param name="arguments">Command line options.</param>
    public static Task<ToolResult> FormatWithAsync(string input, Dictionary<string, string> settings, params string[] arguments)
        => RunAsync("Presence.SocialFormat.Console", input, settings, arguments);

    /// <param name="input">The formatted thread.</param>
    /// <param name="settings">The only settings the tool can see: any real accounts in the environment are left out.</param>
    /// <param name="arguments">Command line options.</param>
    public static Task<ToolResult> PostAsync(string input, Dictionary<string, string> settings, params string[] arguments)
        => RunAsync("Presence.Posting.Console", input, settings, arguments);

    private static async Task<ToolResult> RunAsync(string tool, string input, Dictionary<string, string> settings, string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet", [Path.Combine(AppContext.BaseDirectory, $"{tool}.dll"), .. arguments])
        {
            WorkingDirectory = Path.GetTempPath(),
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var name in start.Environment.Keys.Where(IsAccountSetting).ToList()) { start.Environment.Remove(name); }
        foreach (var (name, value) in settings) { start.Environment[name] = value; }

        using var process = Process.Start(start) ?? throw new InvalidOperationException($"Could not start {tool}");
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        try
        {
            await process.StandardInput.WriteAsync(input);
            process.StandardInput.Close();
        }
        catch (IOException)
        {
            // The tool exited without reading its input, as it does if its options are wrong
        }
        await process.WaitForExitAsync();
        return new ToolResult(process.ExitCode, await output, await errors);
    }

    private static bool IsAccountSetting(string name)
        => name.StartsWith("PRESENCE_", StringComparison.OrdinalIgnoreCase) || name.StartsWith("TEST", StringComparison.OrdinalIgnoreCase);
}
