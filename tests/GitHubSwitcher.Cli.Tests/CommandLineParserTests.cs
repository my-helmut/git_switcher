using Xunit;

namespace GitHubSwitcher.Cli.Tests;

public sealed class CommandLineParserTests
{
    [Fact]
    public void NoArguments_ListsAccounts()
    {
        var command = CommandLineParser.Parse([]);

        Assert.Equal(CliCommand.List, command.Command);
    }

    [Fact]
    public void BareUsername_IsUseAlias()
    {
        var command = CommandLineParser.Parse(["alice"]);

        Assert.Equal(CliCommand.Use, command.Command);
        Assert.Equal("alice", command.Username);
    }

    [Theory]
    [InlineData("list", CliCommand.List)]
    [InlineData("ls", CliCommand.List)]
    [InlineData("current", CliCommand.Current)]
    [InlineData("whoami", CliCommand.Current)]
    [InlineData("switch", CliCommand.Use)]
    [InlineData("set", CliCommand.Use)]
    [InlineData("add", CliCommand.Login)]
    [InlineData("remove", CliCommand.Logout)]
    [InlineData("info", CliCommand.Status)]
    public void Aliases_MapToCommands(string alias, CliCommand expected)
    {
        string[] args = alias switch
        {
            "switch" or "set" => [alias, "alice"],
            "remove" => [alias, "alice", "--yes"],
            _ => [alias]
        };
        var command = CommandLineParser.Parse(args);

        Assert.Equal(expected, command.Command);
    }

    [Fact]
    public void Use_ParsesAllOptions()
    {
        var command = CommandLineParser.Parse(
            ["use", "alice", "--host=github.example.com", "--no-identity", "--dry-run", "--json"]);

        Assert.Equal(CliCommand.Use, command.Command);
        Assert.Equal("alice", command.Username);
        Assert.Equal("github.example.com", command.Host);
        Assert.True(command.NoIdentity);
        Assert.True(command.DryRun);
        Assert.True(command.Json);
    }

    [Fact]
    public void Login_ParsesSshAndHost()
    {
        var command = CommandLineParser.Parse(["login", "--host", "github.example.com", "--ssh"]);

        Assert.Equal(CliCommand.Login, command.Command);
        Assert.True(command.Ssh);
        Assert.Equal("github.example.com", command.Host);
    }

    [Fact]
    public void Logout_ParsesYes()
    {
        var command = CommandLineParser.Parse(["logout", "alice", "--yes"]);

        Assert.Equal(CliCommand.Logout, command.Command);
        Assert.True(command.Yes);
    }

    [Theory]
    [InlineData("--help")]
    [InlineData("-h")]
    [InlineData("help")]
    public void Help_IsRecognized(string arg)
    {
        Assert.Equal(CliCommand.Help, CommandLineParser.Parse([arg]).Command);
    }

    [Theory]
    [InlineData("--version")]
    [InlineData("-v")]
    [InlineData("version")]
    public void Version_IsRecognized(string arg)
    {
        Assert.Equal(CliCommand.Version, CommandLineParser.Parse([arg]).Command);
    }

    [Fact]
    public void UnknownOption_ThrowsUsageException()
    {
        Assert.Throws<CliUsageException>(() => CommandLineParser.Parse(["list", "--nope"]));
    }

    [Fact]
    public void Use_WithoutUsername_Throws()
    {
        Assert.Throws<CliUsageException>(() => CommandLineParser.Parse(["use"]));
    }

    [Fact]
    public void Use_WithSshOption_Throws()
    {
        Assert.Throws<CliUsageException>(() => CommandLineParser.Parse(["use", "alice", "--ssh"]));
    }

    [Fact]
    public void List_WithHostOption_Throws()
    {
        Assert.Throws<CliUsageException>(() => CommandLineParser.Parse(["list", "--host", "github.com"]));
    }

    [Fact]
    public void Host_WithoutValue_Throws()
    {
        Assert.Throws<CliUsageException>(() => CommandLineParser.Parse(["use", "alice", "--host"]));
    }
}