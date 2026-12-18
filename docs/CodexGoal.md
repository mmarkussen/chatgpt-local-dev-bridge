# Requested Codex /goal workflow for Issue #1

This document is a ready-to-use **goal**, not evidence that the interactive goal has been invoked. Use it in an actual Codex chat opened on the feature branch.

```text
/goal Implement chatgpt-local-dev-bridge Issue #1 to an accepted Windows WPF Control Center with ChatGPT-first GitHub/Drive command-and-evidence transport. Keep repository main untouched; work only in a dedicated issue branch. Verify Windows build and UI; preserve repository allowlists, read-only Claude review and bounded output. Coordinate focused independent Claude Code Opus review after each bounded slice, correct material findings at most once, rerun tests and stop on unsupported CLI models, missing permissions or security questions. Deliver exact Markdown status and evidence to the issue/approved Drive folder. Do not run unauthorized Git finalization.
```

Recommended task setup:

- Primary agent: Codex `gpt-6.2-astra`, High, if actually supported.
- Independent reviewer: Claude Code `claude-opus-5-5`, High, read-only, if actually supported.
- Review must use a distinct CLI process, with Read/Glob/Grep only and no write, Bash, Agent or MCP tools.
- Only an actual Codex session can accept `/goal`; the bridge's noninteractive `codex exec` must **not** be passed `/goal` as an invented CLI flag.
- A successful review is evidence, not independent project-owner acceptance.
