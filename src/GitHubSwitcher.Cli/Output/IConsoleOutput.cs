namespace GitHubSwitcher.Cli.Output;

public interface IConsoleOutput
{
    bool IsInteractive { get; }

    void Write(string text);
    void WriteLine(string text = "");
    void WriteError(string text);
    bool Confirm(string prompt, bool defaultValue = false);
}