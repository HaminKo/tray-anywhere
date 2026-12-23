# Tracker: this project's rules for issues

The to-dos are GitHub issues on a Projects board (title and number: the Tracker line in CLAUDE.md; address: docs/local.md). How the board, the statuses, the script and the closing lines work, for every project: `~/.agents/skills/build-issue/github-tracker.md`. Here is only what this project adds. Why it moved here: docs/decisions.md, 2026-12-23.

## Numbers
- #N = To do N, also for everything finished before 2026-12-23. Numbers are permanent; gaps are normal.
- The full text of To dos 1 to 33 is docs/archive/NN-name.md; their closed issues only point there.
- docs/archive/34-old-driver-entries.md is the copy of To do 34 from the move; issue #34 is the current text. "docs/todo/NN-name.md" in older text is now docs/archive/NN-name.md.

## Order
- **Todo:** what bugs the user or what they want soon, in the user's order, at most 5 (a 6th: ask which one drops back to Backlog). The next build is the first card there.
- **Backlog:** everything else, unordered.

## Labels
- `on-hold`: waits for a condition the body names. `research-first`: needs research before a plan. `someday`: only if the user asks; don't propose it. `steps`: has step sub-issues. No area labels.
- Milestone "Public release": not used: the repo is public since 2026-11-23, and how to make a release is in docs/releasing.md.

## Writing an issue
The sections of .github/ISSUE_TEMPLATE/todo.md, so that a one-line message can start the build:
- Title: the goal in the user's words. Size, Model and Status are board fields.
- Problem / Goal: what is wrong or wanted, with an example. For a bug or research issue, also what the user has seen (it exists, where, what works) and what is already ruled out. Quote the user.
- The repo is public, so everyone can read the issues and comments: no personal paths, GitHub login, real names or private data, also not in logs, tray dumps or screenshots (they show which programs run).
