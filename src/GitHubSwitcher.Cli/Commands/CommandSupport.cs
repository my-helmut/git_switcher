using GitHubSwitcher.Cli.Output;
using GitHubSwitcher.Core.Abstractions;
using GitHubSwitcher.Core.Models;

namespace GitHubSwitcher.Cli.Commands;

public sealed record AccountRow(
    string Username,
    string Host,
    string Protocol,
    bool TokenValid,
    bool Active,
    string Identity);

public static class CommandSupport
{
    public const string IdentityOk = "ok";
    public const string IdentityMismatch = "mismatch";
    public const string IdentityUnavailable = "-";

    public static int Fail(
        IConsoleOutput output,
        ParsedCommand command,
        string message,
        int exitCode)
    {
        if (command.Json)
        {
            output.WriteLine(JsonOutput.Serialize(new { error = message }));
        }
        else
        {
            output.WriteError(message);
        }

        return exitCode;
    }

    public static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public static string EvaluateIdentity(
        AccountProfileSettings? profile,
        GitIdentity globalIdentity,
        bool gitAvailable)
    {
        if (!gitAvailable || profile is null)
        {
            return IdentityUnavailable;
        }

        var expectedName = Normalize(profile.GitUserName);
        var expectedEmail = Normalize(profile.GitUserEmail);

        if (expectedName is null && expectedEmail is null)
        {
            return IdentityUnavailable;
        }

        var nameMatches = expectedName is null
            || string.Equals(expectedName, globalIdentity.UserName, StringComparison.Ordinal);
        var emailMatches = expectedEmail is null
            || string.Equals(expectedEmail, globalIdentity.UserEmail, StringComparison.OrdinalIgnoreCase);

        return nameMatches && emailMatches ? IdentityOk : IdentityMismatch;
    }

    public static void PrintAccountTable(IConsoleOutput output, IReadOnlyList<AccountRow> rows)
    {
        var headers = new[] { "", "USERNAME", "HOST", "PROTOCOL", "TOKEN", "IDENTITY" };
        var values = rows
            .Select(r => new[]
            {
                r.Active ? "*" : string.Empty,
                r.Username,
                r.Host,
                r.Protocol,
                r.TokenValid ? "valid" : "invalid",
                r.Identity
            })
            .ToList();

        var widths = new int[headers.Length];
        for (var i = 0; i < headers.Length; i++)
        {
            widths[i] = Math.Max(headers[i].Length, values.Count == 0 ? 0 : values.Max(v => v[i].Length));
        }

        output.WriteLine(FormatColumns(headers, widths));

        var separator = headers
            .Select((header, index) => header.Length == 0
                ? new string(' ', widths[index])
                : new string('-', widths[index]))
            .ToArray();

        output.WriteLine(FormatColumns(separator, widths));

        foreach (var row in values)
        {
            output.WriteLine(FormatColumns(row, widths));
        }
    }

    public static string FormatResult(GitHubOperationResult result)
    {
        var text = string.IsNullOrWhiteSpace(result.ErrorDetail)
            ? result.Message ?? string.Empty
            : $"{result.Message} {result.ErrorDetail}".Trim();

        if (result.Warnings.Count > 0)
        {
            text = $"{text} {string.Join(" ", result.Warnings)}".Trim();
        }

        return text;
    }

    public static string Quote(string value) =>
        value.Contains('"', StringComparison.Ordinal)
            ? $"\"{value.Replace("\"", "\\\"", StringComparison.Ordinal)}\""
            : value.Any(char.IsWhiteSpace) ? $"\"{value}\"" : value;

    private static string FormatColumns(IReadOnlyList<string> columns, IReadOnlyList<int> widths)
    {
        var cells = new string[columns.Count];
        for (var i = 0; i < columns.Count; i++)
        {
            cells[i] = columns[i].PadRight(widths[i]);
        }

        return string.Join("  ", cells).TrimEnd();
    }
}