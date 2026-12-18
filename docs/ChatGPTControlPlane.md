# ChatGPT-first development control plane

## Product direction

**ChatGPT is the primary interaction surface.** GitHub Issues and Google Drive carry exact task requests, steering, cancellation requests, approval references, job status and Markdown evidence. The Windows **WPF dashboard** continuously observes and allows direct intervention. It does not become the exclusive place to create jobs.

```text
ChatGPT chat
  -> selected GitHub issue/comment OR protected Drive-sync command inbox
  -> DevBridge command poller and durable deduplication
  -> per-repository execution queue
  -> Codex implementation -> independent Claude Code review -> bounded correction/re-review
  -> immutable job artifacts / reports in Drive or GitHub
  -> ChatGPT reads results and issues a new command / steer

Windows WPF dashboard
  -> multiple projects, jobs, transcripts, approvals, cancel, steer and report preview
```

## S1 implemented in the feature branch

Local WPF dashboard + localhost API; explicit prompt start from UI; read an exact Issue or Markdown file for preview; manually trigger restricted Claude review; queue steering as a new independent job; inspect bounded output; export a terminal Markdown report into an existing Drive-sync directory; explicitly publish to an Issue.

**This is not yet a ChatGPT inbox consumer.** A ChatGPT-authored Issue or Drive file is not watched, not automatically accepted and not dispatched by S1. Reports are not automatically published.

## S2 — required before claiming ChatGPT control

Create a versioned strict `DevBridgeCommand` envelope and an agent-readable status artifact. At minimum bind immutable command ID, repository ID, source (Issue comment ID/revision or Drive file identity + digest), action (START, STEER, CANCEL, REVIEW, STATUS), requested model/effort, permission mode, exact prompt bytes, issue/run identity, TTL and response destination.

Poll explicitly configured Issue threads and Drive-sync inbox folders with bounded reads, immutable payload hashes, idempotent command IDs and a durable journal. **Content never authenticates itself**: an arbitrary GitHub label/comment or Drive filename must not grant workspace-write authority. The control plane must separate authenticated transport provenance, source revision, operator-approved project policy and the action's actual side effects. Auto-start only within a separately accepted authority profile; otherwise queue `PENDING_APPROVAL` visible in WPF. A browser prompt, ChatGPT prose or markdown frontmatter cannot set its own approval.

After each transition, write a bounded, structured status receipt plus Markdown evidence into the selected project's configured Drive report root or approved Issue. This lets ChatGPT poll/read state and steer jobs without opening the desktop. Prevent external publication of sensitive output by applying explicit output-release and destination controls; record any delivery failure separately from the execution result.

The bridge must not treat a GitHub comment from the same user account as proof of a separate Architecture signature. Direct ChatGPT-to-local MCP control may be supported with a secure tunnel as an additional authenticated channel; it cannot make a public localhost endpoint acceptable.

## S3 — goal/review orchestration

Codex `/goal` is a **persistent goal in a Codex interactive session**, not an `exec` argument. A desktop goal record must have its own durable state machine and verification gates. Local CLI orchestration must use supported noninteractive APIs and separate independent Claude Code read-only review, not claim an interactive slash command was executed.

For the user-requested execution profile, pin the exact configured candidate names (`gpt-6.2-astra`, `claude-opus-5-5`) and `high` effort after native CLI capability checks; never silently substitute. Claude may report review findings but cannot create Architecture or Git finalization authority. Preserve the AEP scope/risk/evidence principles.

## S4+ — optional unified desktop

Embed separate optional ChatGPT web tabs through WebView2 if site functionality and authentication policies permit it. Do not scrape session cookies or bypass supported login/authentication. The browser area is an optional UI convenience, not the source of approval. Preserve ordinary external-browser fallback.

## Threat boundaries

- Repository allowlist, one mutating job per repo, safe cross-repo concurrency and bounded process outputs.
- No arbitrary shell, destructive Git command, auto-commit or force push from agent output.
- Separate approval and service identities before unattended workspace writes.
- Exact control messages and immutable evidence identity.
- Failed/unknown process results do not authorize automatic replay.
