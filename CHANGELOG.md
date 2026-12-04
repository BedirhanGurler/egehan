# Changelog

All notable changes are recorded here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the project follows
[semantic versioning](https://semver.org/spec/v2.0.0.html) across all three published artifacts —
they share one version on purpose, and the release workflow refuses to publish when they disagree.

## [0.2.0] — unreleased

### A language switch in the timeline

- `egehan-chronicle.html` now carries the story in every language the engine knows, with a
  `TR | EN` switch in its header. The facts — commits, dates, numbers — are stored once; a second
  language adds only its prose, so a bilingual chronicle is well short of twice the size. The
  reader's choice is remembered per file, and a project that later changes its language wins over
  an old click.
- Both engines embed the translations and still produce the same page byte for byte; the
  conformance fixture now includes them.
- **VS Code:** `Egehan: Change the Chronicle Language` sets the narration language from the
  command palette.
- `EGEHAN.md` is unchanged: it stays in the one language the project chose.

### The Visual Studio extension

- `extensions/visual-studio`: a status bar entry, the timeline in a document tab, milestone
  notifications, the commands under **Extensions → Egehan**, and an options page — the VS Code
  extension's behaviour, on `Egehan.Core`.
- `Egehan.Core` gained a `netstandard2.0` build so that Visual Studio, which runs extensions on
  .NET Framework, can load the engine in process rather than shelling out to the CLI.
- A second conformance suite runs that build against the Node engine's fixtures — on the modern
  runtime everywhere, and on .NET Framework itself in CI on Windows.
- Built and inspected in CI, attached to the GitHub release, and published to the Visual Studio
  Marketplace by hand. It has not been run by its author: see the README.

### Fixed

- **CI had been red since 0.1.0** for three unrelated reasons, none of which a release build
  noticed: the test command relied on a glob only Node 21+ expands, so nothing ran on Node 20; the
  type-check script redirected to `/dev/null`, which does not exist on Windows; and the asset
  drift check ran before anything had generated the assets.
- **VS Code:** `egehan.maxCommits` was read from the settings and then never passed to the engine.
- **VS Code:** the extension's dependency on the engine was pinned to `^0.1.0`, which the next
  version bump would have stopped matching — npm would then have bundled the previously published
  engine instead of the one in the repository.
- `egehan init` wrote a `$schema` address that did not exist, so editors showed a warning on the
  first line of every config file. The schema now exists, and the address resolves.

## [0.1.0] — 2026-11-21

The first release.

### The contract

- `core-spec`: the report JSON Schema, the engine rules, the narrative dictionaries for Turkish and
  English, the single-file HTML template, the git hook script, and the conformance fixtures.
  Data only, no code, so that neither engine can quietly become the specification.
- A dictionary validator wired into CI: it refuses a language file whose structure drifts from the
  reference, whose templates interpolate a variable the engine does not provide, or whose
  sentences duplicate each other inside one variant list.

### The npm CLI (`egehan`)

- A zero-dependency git reader that forces UTF-8 everywhere and reads annotated tags correctly.
- The story engine: six categories, three tones, two languages, chosen deterministically from the
  commit sha so the same commit always produces the same sentence.
- The Developer Pulse: chronotype, busiest period, creation ratio, streaks, monthly activity.
- `EGEHAN.md` and `egehan-chronicle.html` renderers, neither of which embeds a generation
  timestamp — the files only change when the history does.
- `egehan capsule`: a passphrase-sealed message (PBKDF2-SHA-256, 600 000 iterations → AES-256-GCM),
  openable from the generated page by Web Crypto. Sealed mode only; there is no passphrase-free
  option, because a file that can decrypt itself protects nothing.
- `egehan hook install`: a background, non-blocking hook that never stages or commits anything,
  installs alongside Husky, and steps aside for Lefthook with the configuration to add.
- One runtime dependency: `commander`.

### The interactive timeline

- A single self-contained HTML file: no network requests, no fonts, no libraries. Pure SVG charts,
  light and dark themes, filters and search, and a countdown for the time capsule.
- Everything repository-derived is written with `textContent`, and the embedded JSON escapes `<`,
  so a commit message cannot become markup.

### The VS Code extension

- A status bar entry with the project's age and commit count, in the chronicle's own language.
- The timeline in an editor tab, under a strict Content-Security-Policy with a per-panel nonce.
- Milestone notifications, silent on the first run so an existing repository's history is recorded
  rather than announced.

### The .NET tool (`Egehan.Cli`)

- The engine ported to C#, targeting `net8.0` and `net10.0`, with `RollForward=Major`.
- Held to the Node engine's own fixtures: the report matches structurally, `EGEHAN.md` matches
  byte for byte, and the HTML differs only in `generator.platform`.
- A capsule sealed by the Node engine opens here, and in the browser, from one set of parameters.
