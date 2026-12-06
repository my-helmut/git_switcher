using System.Text;
using GitHubSwitcher.Cli.Output;

namespace GitHubSwitcher.Cli.Tests;

internal sealed class FakeConsoleOutput : IConsoleOutput
{
    private readonly StringBuilder _stdout = new();
    private readonly StringBuilder _stderr = new();

    public bool IsInteractive { get; set; }
    public bool ConfirmResult { get; set; } = true;
    public int ConfirmCalls { get; private set; }

    public string StdOut => Normalize(_stdout.ToString());
    public string StdErr => Normalize(_stderr.ToString());

    public void Write(string text) => _stdout.Append(text);

    public void WriteLine(string text = "") => _stdout.AppendLine(text);

    public void WriteError(string text) => _stderr.AppendLine(text);

    public bool Confirm(string prompt, bool defaultValue = false)
    {
        ConfirmCalls++;
        return ConfirmResult;
    }

    private static string Normalize(string value) => value.Replace("\r\n", "\n", StringComparison.Ordinal);
}