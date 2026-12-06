using GitHubSwitcher.Core.Abstractions;

namespace GitHubSwitcher.Presentation;

internal static class OperationResultFormatter
{
    public static string Format(GitHubOperationResult result, string fallback = "")
    {
        ArgumentNullException.ThrowIfNull(result);

        var text = result.IsSuccess
            ? result.Message ?? fallback
            : $"{result.Message} {result.ErrorDetail}".Trim();

        if (result.Warnings.Count > 0)
        {
            text = $"{text} {string.Join(" ", result.Warnings)}".Trim();
        }

        return text;
    }
}