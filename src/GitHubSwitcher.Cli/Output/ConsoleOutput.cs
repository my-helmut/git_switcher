namespace GitHubSwitcher.Cli.Output;

public sealed class ConsoleOutput : IConsoleOutput
{
    public bool IsInteractive => !Console.IsInputRedirected && !Console.IsOutputRedirected;

    public void Write(string text) => Console.Out.Write(text);

    public void WriteLine(string text = "") => Console.Out.WriteLine(text);

    public void WriteError(string text) => Console.Error.WriteLine(text);

    public bool Confirm(string prompt, bool defaultValue = false)
    {
        if (!IsInteractive)
        {
            return defaultValue;
        }

        Console.Out.Write($"{prompt} [{(defaultValue ? "J/n" : "j/N")}] ");
        var answer = Console.ReadLine();
        if (string.IsNullOrWhiteSpace(answer))
        {
            return defaultValue;
        }

        return answer.Trim().Equals("j", StringComparison.OrdinalIgnoreCase)
            || answer.Trim().Equals("ja", StringComparison.OrdinalIgnoreCase)
            || answer.Trim().Equals("y", StringComparison.OrdinalIgnoreCase)
            || answer.Trim().Equals("yes", StringComparison.OrdinalIgnoreCase);
    }
}