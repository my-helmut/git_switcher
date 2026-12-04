namespace GitHubSwitcher.Core.Models;

public enum SshDiagnosticSeverity
{
    Info = 0,
    Warning = 1,
    Error = 2
}

public sealed record SshKeyInfo(
    string Name,
    string PublicKeyPath,
    string? PrivateKeyPath,
    bool HasPrivateKey,
    string KeyType,
    string? Comment);

public sealed record SshHostConfig(
    string HostAlias,
    string? HostName,
    string? User,
    string? IdentityFile,
    bool IdentitiesOnly);

public sealed record SshDiagnostic(
    SshDiagnosticSeverity Severity,
    string Code,
    string Message,
    string? RelatedTarget = null);

public sealed record SshConnectionTestResult(
    string HostAlias,
    bool IsAuthenticated,
    string? AuthenticatedUsername,
    string RawOutput);
