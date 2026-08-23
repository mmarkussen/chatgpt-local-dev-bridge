# Threat model

## Assets

- Source code and uncommitted WIP.
- Git history and credentials.
- Codex and Claude credentials/session state.
- Environment variables, API keys and repository-local secrets.
- Host filesystem outside configured repositories.

## Primary threats

### Prompt injection from repository content

Repository files are untrusted input to the model. A README, issue export or generated artifact can contain instructions asking the model to exfiltrate secrets or run destructive commands.

Controls:

- no arbitrary shell MCP tool;
- no direct access outside configured repo roots;
- deny common secret/control paths in direct file, search and diff tools;
- invoked Codex/Claude jobs still inherit whatever repository visibility their own sandbox/permission policy permits; the bridge cannot claim those agents cannot read a tracked secret;
- mutating agent jobs are separately annotated and opt-in;
- Codex/Claude keep their own sandbox/permission layer;
- high-impact Git actions remain outside the bridge in v0.1.

### Path traversal / symlink escape

A relative path could attempt `..` traversal or traverse a symlink to another filesystem location.

Controls:

- canonical path checking against the configured root;
- direct file tools reject reparse points/symlinks encountered in the requested path;
- repository roots are operator configured, not model supplied.

### Concurrent agents corrupting WIP

Codex and Claude could edit the same worktree simultaneously.

Control: one admitted agent job per repository in v0.1.

### Process escape

An agent may invoke commands allowed by its own policy.

Controls:

- bridge passes conservative sandbox/permission modes;
- no bypass flags;
- write mode requires `AllowWrites=true`;
- the bridge process should run as a normal user, never elevated.

### Network exposure

An unauthenticated MCP endpoint on a LAN/public interface would become a remote development-control surface.

Controls:

- documented loopback binding;
- optional bearer middleware for local integration;
- use Secure MCP Tunnel/private transport rather than port forwarding;
- do not run this service as Administrator.

## Future approval boundary

Before adding commit, push, package installation, arbitrary tests/build commands supplied by the caller, or destructive Git operations, add an explicit approval object with action class, repository, exact arguments, expiry and one-time consumption.
