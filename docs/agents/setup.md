# Setting up a coding agent

Codex and Claude Code follow the same rules, in `AGENTS.md`. Both can work on the repo at the same time, one ticket and one worktree each.

You need the .NET 10 SDK, and `gh` signed in to GitHub.

## Codex

```sh
codex plugin marketplace add mattpocock/skills
codex plugin add mattpocock-skills@mattpocock
```

Start `codex` in the repo and give it a ticket:

```
$mattpocock-skills:implement #23
```

By default Codex runs commands in a sandbox that can edit files but can't write to git, reach the network or open local UDP ports. It asks before running commits, `gh` and `dotnet test` outside the sandbox. Approve those.

## Claude Code

```sh
claude plugin install mattpocock-skills@claude-plugins-official
```

Start `claude` in the repo and give it a ticket:

```
/mattpocock-skills:implement #23
```

## Changing the rules

Edit `AGENTS.md` only. `CLAUDE.md` just imports it.
