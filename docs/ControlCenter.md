# DevBridge Control Center — Windows preview

Issue: [#1](https://github.com/mmarkussen/chatgpt-local-dev-bridge/issues/1). This is an S1 preview, not production-qualified execution.

## WPF versus WCF

The UI uses Windows Presentation Foundation (**WPF**) targeting `net10.0-windows`. The existing .NET 10 ASP.NET Core DevBridge.Host is the service. WCF/SOAP is not required for a native Windows dashboard. A future optional **WebView2 ChatGPT tab** is only a convenience: it is not the control-plane transport, an authorized browser automation channel or an authentication bypass.

## Local setup

Install a .NET 10 SDK, Git, Codex CLI, Claude Code CLI, and GitHub CLI (`gh`) for Issue reading/publication. Authenticate them separately with the local Windows operator. Never paste API tokens into source prompts.

1. Copy `src/DevBridge.Host/appsettings.example.json` to ignored `appsettings.local.json`. Set `DevBridge:ApiKey` to a new random local secret, not the placeholder.
2. Configure absolute local paths for the LPS (`lecture-production-system`) and `encrypted-media` repositories. Explicitly set `AllowWrites` only for projects authorized for agent work.
3. Set per-repository `GitHubRepository`, `DrivePromptRoot` and `DriveReportRoot` as appropriate. These are **local Drive-sync directories**, not Google Drive API endpoints. Create/authorize the folders yourself; they are not created by this application.
4. Start the bridge on loopback only:
   ```powershell
   dotnet run --project src/DevBridge.Host --urls http://127.0.0.1:5099
   ```
5. Start the WPF app:
   ```powershell
   dotnet run --project src/DevBridge.Desktop
   ```
6. Connect to `http://127.0.0.1:5099/` with the configured API key. Do not bind the bridge publicly.

The local HTTP job API requires a configured key; without it `/api` returns 503. Requests are authenticated through the existing middleware. `/health` remains unauthenticated. The existing MCP route retains its original behavior, so always restrict host binding to loopback and use authenticated private transport for any external access.

## Current UI

- Left: configured projects.
- Middle: jobs/statuses per selected project, with per-repo serialized execution and parallel execution across different projects.
- Right: manual prompt, exact requested CLI model/effort, workspace permission mode, bounded output, cancel, queue next-job steering, manually launch an independent Claude read-only review and export a Markdown report.
- Import GitHub Issue via pinned repository and Issue number, or a single `.md` file from the configured Google Drive sync root. Imported text is untrusted; inspect before explicit Start.
- The Claude review reads the actual repository and treats the prior Codex response as untrusted. It must not be regarded as independent Architecture acceptance.
- Publish a terminal report to a GitHub Issue only after the explicit UI confirmation. Report contents may contain sensitive text; review before sharing.

### Known limits

**The desktop does not yet monitor and dispatch ChatGPT-authored commands automatically.** That is S2. ChatGPT can already create/update GitHub Issues and Drive files, but without an authenticated and approved local command consumer they remain requests, not execution authority.

`codex exec` and `claude -p` are noninteractive; steering creates a **new queued CLI job**. It does not inject text into an active VS Code/TUI chat, nor resume a native session. No guarantee that the user-supplied model name is available, nor that the provider served the requested model. No built-in fallback. Current job state is in-memory and lost on host restart.

The host and desktop are independent processes; running the desktop alone cannot start the host.

## Validation

This branch is source-only development. Windows builds, WPF XAML compilation, effective CLI option compatibility, cross-project process-isolation tests and security checks must be executed in a controlled Windows checkout before accepting it. No Codex /goal or Claude review was launched by the ChatGPT conversation that authored the preliminary branch.
