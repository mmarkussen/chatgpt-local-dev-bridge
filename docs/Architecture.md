# Architecture

## Objective

Provide ChatGPT with a narrow, auditable control plane for local development without exposing an arbitrary remote shell.

## Chosen v0.1 shape

The project is a **tool-only MCP app**. It has no widget UI. The local process owns repository allowlisting, path confinement, Git read operations, agent process lifetime and output bounding.

### Components

`DevBridge.Host`
: ASP.NET Core MCP server using Streamable HTTP. It is intended to bind to loopback.

`RepoRegistry`
: Materializes configured repository roots and enforces stable logical names.

`PathGuard`
: Canonicalizes file requests beneath an allowlisted root and blocks direct access to configured sensitive prefixes.

`RepoFileService`
: Bounded tree/read operations.

`GitService`
: Read-only Git commands built with `ProcessStartInfo.ArgumentList`, not shell interpolation.

`AgentJobRegistry`
: Owns local Codex/Claude jobs, one admitted job per repository, cancellation, bounded output and terminal state.

`CodexCliAdapter`
: Runs `codex exec` non-interactively. Read-only jobs use Codex read-only sandbox; write jobs use workspace-write sandbox. No sandbox bypass flag is supplied.

`ClaudeCodeCliAdapter`
: Runs `claude -p --output-format json`. Read-only jobs use `--permission-mode plan`; write jobs use `--permission-mode acceptEdits`. No permission bypass flag is supplied.

## Why CLI adapters instead of VS Code UI automation

The CLI is a stable process boundary with explicit working directory, exit code, stdout/stderr and cancellation. VS Code UI automation would couple the bridge to editor focus, extension DOM/UI implementation, active tab and session state. v0.1 therefore controls the coding agents, not their editor chrome.

A later adapter may attach to a supported Codex/Claude session API if one is stable and documented. That should be additive behind `IAgentAdapter`.

## MCP tool design

Read tools are fine-grained and side-effect-free. Agent execution is a separate action because it can modify repository state. Long-running agent activity is represented as a local job (`agent_start` -> `agent_get` / `agent_cancel`) so one MCP call does not need to remain open for an entire coding session.

## Transport

The process exposes Streamable HTTP on `/mcp`. The application itself does not open a public listener by default. ChatGPT connectivity is expected to use Secure MCP Tunnel or another explicitly secured private transport.

## Deliberately excluded from v0.1

- arbitrary shell execution;
- arbitrary filesystem roots;
- direct `git reset`, `clean`, branch deletion or force push;
- direct file-write/apply-patch tools;
- secrets access;
- automatic commit/push;
- VS Code UI automation;
- unattended privilege escalation;
- public internet exposure.
