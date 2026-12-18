# ChatGPT Local Dev Bridge

Repository: `https://github.com/mmarkussen/chatgpt-local-dev-bridge`

Status: **v0.1 scaffold — local build/Windows integration validation pending**

A local, allowlisted MCP bridge that lets ChatGPT inspect local Git repositories and orchestrate Codex CLI or Claude Code against those repositories.

## Scope of v0.1

- Read configured local repositories: status, diff, log, tree, files and tracked-text search.
- Start bounded Codex or Claude Code jobs in a configured repository.
- Choose `read_only` or `workspace_write` per agent job.
- Poll job state/output and cancel a running job.
- Expose the tools over MCP Streamable HTTP at `/mcp`.
- Keep repository access allowlisted and deny direct reads of common secret/control paths.

The bridge does **not** automate the VS Code user interface. Codex and Claude are invoked through their supported local CLIs in the repository working directory. This is intentionally more deterministic than driving editor UI state.

## Architecture

```text
ChatGPT
   |
   | MCP (remote/private tunnel)
   v
DevBridge.Host (.NET 10, local machine)
   |-- Repo tools ----> allowlisted local git repositories
   |-- Codex adapter -> codex exec
   `-- Claude adapter -> claude -p
```

ChatGPT cannot directly dial a localhost MCP server. For ChatGPT use, connect the local `/mcp` endpoint through OpenAI Secure MCP Tunnel or another explicitly secured private transport supported by your ChatGPT workspace. Keep the host bound to loopback unless you deliberately add a secure transport.

## Prerequisites

- .NET 10 SDK
- Git
- Codex CLI, authenticated (`codex login` / ChatGPT sign-in)
- Claude Code CLI, authenticated

## Configure

Copy `src/DevBridge.Host/appsettings.example.json` to `src/DevBridge.Host/appsettings.local.json` and set repository paths.

Example:

```json
{
  "DevBridge": {
    "Repositories": [
      {
        "Name": "lps",
        "Path": "C:\\repos\\projects\\lecture-production-system",
        "AllowWrites": true
      }
    ]
  }
}
```

The checked-in example configuration contains no machine-specific repository path.

## Run

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Local"
dotnet run --project .\src\DevBridge.Host\DevBridge.Host.csproj --urls http://127.0.0.1:5099
```

Health check:

```powershell
Invoke-RestMethod http://127.0.0.1:5099/health
```

MCP endpoint:

```text
http://127.0.0.1:5099/mcp
```

If `DevBridge:ApiKey` is configured, MCP requests must use `Authorization: Bearer <key>`. `/health` stays unauthenticated. For Secure MCP Tunnel, prefer binding only to loopback and use the tunnel's supported authentication model rather than publicly exposing this port.

## MCP tools

Read-only:

- `bridge_info`
- `repos_list`
- `repo_status`
- `repo_diff`
- `repo_log`
- `repo_tree`
- `repo_read`
- `repo_search`
- `agent_get`

Potentially mutating:

- `agent_start` — may run in `workspace_write` mode.
- `agent_cancel`

There is deliberately no arbitrary shell tool in v0.1.

## Example prompts from ChatGPT

- "List my configured repos and show git status for LPS."
- "Read the current implementation plan and summarize uncommitted changes."
- "Ask Codex to review the current WIP in read-only mode and return the result."
- "Ask Claude to inspect this bug in plan mode."
- "Run Codex in workspace-write mode to implement the accepted issue, then show me the git diff."

## Security model

See `docs/ThreatModel.md`. Important defaults:

1. Only configured repository roots are accessible.
2. Tool paths are canonicalized and may not escape their repo root.
3. Common secret/control paths are denied for direct file tools.
4. The MCP server has no general command-execution tool.
5. Agent write jobs require both `workspace_write` and `AllowWrites=true` for the target repository.
6. Codex never receives a bypass-sandbox flag.
7. Claude never receives `--dangerously-skip-permissions`.
8. One agent job at a time is admitted per repository in v0.1 to avoid concurrent WIP corruption.

## Current limitations

- This scaffold was generated in an environment without the .NET SDK, so it has not been compiled here. The API usage follows the current official MCP C# SDK HTTP/attribute patterns, targeting `ModelContextProtocol.AspNetCore` 2.2.0.
- `workspace_write` agent behavior still depends on the locally installed Codex/Claude version and the user's local agent permission configuration.
- v0.1 starts new non-interactive CLI jobs; it does not attach to an already-open Codex/Claude VS Code extension conversation.
- No Git commit/push tool is exposed directly. An agent may perform such actions only if its own sandbox/permission policy allows it; the recommended initial policy is to keep commit/push manual.

## Next slices

1. Compile/test on Windows and add deterministic unit tests around path/security/process cancellation.
2. Wire Secure MCP Tunnel and validate ChatGPT read tools.
3. Validate Codex read-only and Claude plan jobs.
4. Enable `workspace_write` for one disposable test repo.
5. Add an explicit approval policy for high-impact actions (commit/push, destructive git, package install).
6. Only then consider attaching to existing editor sessions or adding a small tray UI/Windows Service wrapper.

## Windows Control Center — Issue #1 (preview branch)

The **WPF desktop app** lives in `src/DevBridge.Desktop/`. The ASP.NET Core/.NET 10 local bridge continues to own repositories and agent execution; the existing MCP endpoint remains available. See [Windows setup](docs/ControlCenter.md) and [ChatGPT-first control plane](docs/ChatGPTControlPlane.md).

The preview covers a multi-project dashboard, bounded job snapshots, manual prompts, explicit GitHub Issue/Google Drive-synced Markdown preview, start/cancel, a manually initiated Claude read-only reviewer, queued next-job steering and Markdown report export/publication. No automatic GitHub/Drive command polling or native live TUI steering is implemented yet.

Windows compilation, CLI model availability and authenticated GitHub/Drive behavior have **not** been qualified. There is no direct Git commit/push authority in this UI.
