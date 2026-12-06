## Where we are
- Now: To do 24 (right pictures when a program shows two icons)
- Next: To do 26 (the right-click menu opens on its own monitor), To do 27 (the floating buttons stay on top)
- Updated: 2026-12-06

## To do
Next number: 29. Numbers are permanent: never renumber or reuse one; to move a to-do, move its line.

### Now
- To do 24: Right pictures when a program shows two icons (small; user 2026-12-05): docs/todo/24-two-icons-one-program.md

### Bugs me
- To do 26: The right-click menu opens on its own monitor (small; user 2026-12-06): docs/todo/26-menu-on-its-monitor.md
- To do 27: The floating buttons stay on top (small; user 2026-12-06): docs/todo/27-buttons-stay-on-top.md

### Someday
- To do 25: Leave other apps' menus alone after a grid click (small; user 2026-12-05): docs/todo/25-other-apps-menus-moved.md
- To do 28: Change the volume from the grid (medium; user 2026-12-06): docs/todo/28-volume-in-grid.md

## Later, only if the user asks

## Writing a to-do
- Number: the "Next number" (then raise that line by one). The line goes under Someday, unless the user says it bugs them or wants it soon: then under Bugs me where the user says (at most 5 there, so ask which one drops back to Someday), and "Next:" and "Updated:" in "Where we are" change with it.
- Title with size (small / medium / large) and the goal in the user's words.
- Problem / Goal: what is wrong or wanted, with an example. For a bug or research to-do, also what the user has seen (it exists, where, what works) and what is already ruled out.
- Read first: files and functions to look at, outside references.
- Approach: the suggested design, what to reuse.
- Ask the user: open questions, each with a suggested answer.
- Test: what Claude checks, and what the user tests by hand.

Every to-do is its own file, docs/todo/NN-name.md (two-digit number, short name), starting "# To do N: title (size)" and holding the parts above (later also its Progress list). This list holds one line per to-do: `- To do N: title (size; user YYYY-MM-DD): docs/todo/NN-name.md`. When a to-do is finished, finish-step moves its file unchanged to docs/archive/.

## Before a public release
- [x] Pick a license (LICENSE file; ask the user, with a suggestion). Done 2026-11-21: MIT (docs/decisions.md).
- [x] Search all tracked files for the "Never in tracked files" list in CLAUDE.md. If old commits hold any of it, publish a new repo with one clean commit instead of rewriting history. Done 2026-11-21: none, but the author email is personal; see the clean-repo item below (docs/decisions.md).
- [x] A fresh subagent that hasn't seen the project checks README.md and the docs it links against the code, and only reports; the user decides the fixes. Done 2026-11-22: docs/research/docs-review.md.
- [x] The README follows the "README" rule in ~/.claude/CLAUDE.md: short plain sentences, details in docs/, no section longer than about a screen. Also add to docs/guide.md the details under "Kept for docs/guide.md" in docs/research/docs-review.md. Done 2026-11-22: it fits, not trimmed; docs/guide.md started (docs/decisions.md).
- [x] A screenshot of the grid in the README. Done 2026-11-22: docs/images/grid.png (docs/decisions.md).
- [x] Start CHANGELOG.md (Keep a Changelog: Unreleased first, then versions newest first) with the first version. Done 2026-11-22: 0.1.0's date is set at release (docs/releasing.md step 2).
- [x] ~~Last before the release: keep the current repo private, renamed, as the archive with the full history; start a new public repo of the same name with one commit of the current files, its author email GitHub's noreply address (docs/decisions.md, 2026-11-21).~~ Dropped 2026-11-23: the repo goes public as it is, history and email included (docs/decisions.md).
- [x] Push, make the repo public on GitHub, then publish the first GitHub release (0.1.0) by docs/releasing.md. Done 2026-11-23: the repo is public, with a description and topics (docs/research/release.md); v0.1.0 published, its tag on the commit "Shorten How to use".
