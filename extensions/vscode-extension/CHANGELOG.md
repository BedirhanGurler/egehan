# Changelog

## 0.2.0 — 2026-12-05

- **Egehan: Change the Chronicle Language** — pick Auto, Türkçe or English from the command
  palette. The timeline also has its own `TR | EN` switch for a quick look in the other language.
- Fixed: `egehan.maxCommits` was read and never applied.

## 0.1.0 — 2026-11-21

The first release.

- Status bar entry with the project's age, commit count and a pulse tooltip, in the chronicle's
  own language.
- Interactive timeline in an editor tab, served under a strict Content-Security-Policy with a
  per-panel nonce and no network access of any kind.
- Milestone notifications, silent on the first run so an existing repository's history is recorded
  rather than announced.
- Commands for writing the chronicle files and for installing or removing the git hooks.
- Refreshes when `HEAD` moves, debounced, with a configurable ceiling on how much history is read.
