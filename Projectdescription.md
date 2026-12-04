## Project Description: GitHub Account Switcher

### Goal

Development of a cross-platform open-source application for conveniently managing several GitHub accounts on a workstation.

The application uses the features provided by GitHub CLI (gh) for authentication and account switching and provides a user-friendly interface. Its purpose is to simplify switching between private, professional, and project-specific GitHub identities without requiring users to edit configuration files manually or run command-line commands.

It should be runnable on Windows, Linux, and macOS, and especially suitable for developers who regularly work with multiple GitHub accounts.

### Problem Statement

GitHub supports multiple accounts, but currently management mostly takes place through:

- GitHub CLI (gh auth)
- Git configuration files
- SSH configurations
- Different PATs (Personal Access Tokens)
- Browser sessions

Management becomes particularly cluttered when:

- different GitHub accounts are used
- multiple devices are used
- different repositories are assigned to different accounts
- VS Code, Git CLI, and GitHub CLI are used simultaneously

Current open-source solutions are predominantly CLI-based and less comfortable for less technically inclined users.

### Main Requirements

**Account management**

The application shall:

- recognize existing GitHub accounts
- register new accounts via GitHub OAuth
- delete accounts
- display the active account

The application should preferably rely on GitHub CLI and not implement its own token management.

**Integration with GitHub CLI**

The solution should utilize existing functions of GitHub CLI:

Examples:

```
gh auth login
gh auth logout
gh auth status
gh auth switch
```

The application should primarily serve as a graphical interface for these functions.

### Repository Detection

The software should be able to detect local Git repositories.

For every repository at least display:

- Repository name
- Remote URL
- Current branch
- GitHub account in use
- Git identity (Name / Email)
- Assignment of repositories

Repositories should be assignable to a GitHub account.

Example:

```
snipwright               -> account: detlef-private
company-project-a        -> account: company
opensource-library       -> account: detlef-oss
```

When opening a repository, the application should check whether the assignment matches the currently active account.

### Rules System

Optionally a rule-based switching may be possible.

Examples:

```
~/src/private/*
    -> private account

~/src/work/*
    -> corporate account

~/src/opensource/*
    -> Open Source account
```

When detecting a matching repository, automatic switching to the assigned account can be done.

### SSH Support

The application should recognize existing SSH configurations.

Possible functions:

- Listing existing SSH keys
- Displaying assignment to GitHub accounts
- Detecting potential misconfigurations
- Testing the SSH connection

Example:

```
ssh -T git@github.com
```

The software must not implement its own cryptographic procedures.

### Browser Integration

Optionally the application can:

- open the browser profile of the active account
- open GitHub profile pages directly
- start login pages

Actual browser management remains to the operating system.

### Multi-Platform Requirements

Supported Operating Systems:

- Windows 11
- Linux (Ubuntu, Fedora, Debian)
- macOS

The application should be as identically operable on all platforms as possible.

### Out of Scope

Not part of the project:

- Own Git implementation
- Own OAuth implementation
- Own token memory management
- Own credential management
- GitHub Enterprise special features (first version)
- Management of other SCM systems (GitLab, Bitbucket)

### Technical Requirements

Architecture

Modular architecture with clear responsibilities:

UI
├── Account Management
├── Repository Discovery
├── Rule Engine
├── GitHub CLI Adapter
├── Git Adapter
├── SSH Adapter
└── Settings Storage

Each module should be independently testable.

### Preferred Technologies

Recommendation:

- .NET 10
- Avalonia UI
- MVVM Pattern

Alternative GUI frameworks should remain interchangeable.

### Future Extensions

- GitLab support
- Bitbucket support
- Synchronization of settings between devices
- Cloud backup of configuration
- VS-Code extension
- Shell integration
- Tray application
- Automatic account switching when a repository changes
- Detection of incorrectly configured commits before push
- Success criteria

### Success Criteria

An application is considered successful if a developer on any supported platform can:

- manage several GitHub accounts,
- switch the active account with a click,
- see the assignment of accounts to their repositories,
- continue to use GitHub CLI as the technical basis,
- not have tokens or credentials managed by the application itself.
