# Windows setup

## 1. Install prerequisites

Install .NET 10 SDK, Git, Codex CLI and Claude Code. Authenticate Codex and Claude using their normal local login flows.

Confirm:

```powershell
git --version
codex --version
claude --version
dotnet --version
```

## 2. Create local configuration

Copy:

```powershell
Copy-Item .\src\DevBridge.Host\appsettings.example.json .\src\DevBridge.Host\appsettings.local.json
```

Edit the local file and add repository roots. Do not commit it.

## 3. Start on loopback

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Local"
dotnet run --project .\src\DevBridge.Host\DevBridge.Host.csproj --urls http://127.0.0.1:5099
```

## 4. Validate locally

```powershell
Invoke-RestMethod http://127.0.0.1:5099/health
```

Use MCP Inspector or another local MCP client against `http://127.0.0.1:5099/mcp` before connecting ChatGPT.

## 5. ChatGPT

ChatGPT does not directly connect to localhost MCP servers. Use OpenAI Secure MCP Tunnel when available to the account/workspace, or another private deployment path. Do not solve this by opening port 5099 on the home router.

## 6. First validation order

1. `repos_list`
2. `repo_status`
3. `repo_read`
4. `repo_diff`
5. Codex `read_only`
6. Claude `read_only`
7. A disposable test repository with Codex `workspace_write`
8. A disposable test repository with Claude `workspace_write`

Only after those pass should a production WIP repository allow write jobs.
