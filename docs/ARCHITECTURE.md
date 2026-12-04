# Architecture

This document records how Egehan is put together and, more importantly, **why** — so that a decision made
once does not have to be re-argued from scratch a year later, by a contributor or by the author.

## 1. The shape of the system

```text
                 ┌──────────────────────────────────────────┐
                 │            packages/core-spec            │
                 │  DATA ONLY — no implementation code      │
                 │                                          │
                 │  schema/egehan-report.schema.json        │
                 │  spec/rules.json                         │
                 │  dictionary/narratives.{tr,en}.json      │
                 │  templates/egehan-book.html              │
                 │  fixtures/<name>/{input,expected}.json   │
                 └───────────────┬──────────────────────────┘
                                 │ read at runtime / embedded at build
            ┌────────────────────┴───────────────────┐
            ▼                                        ▼
  ┌───────────────────────┐              ┌────────────────────────┐
  │   packages/node-cli   │              │  packages/dotnet-tool  │
  │   (npm: egehan)       │              │  (NuGet: Egehan.Cli)   │
  │                       │              │                        │
  │  git/     reader      │              │  Egehan.Core           │
  │  engine/  classifier  │              │  Egehan.Cli            │
  │           narrator    │              │                        │
  │           pulse       │              │  net8.0 + net10.0      │
  │  renderers/ md, html  │              │                        │
  └───────┬───────────────┘              └────────────────────────┘
          │                                          │
          ▼                                          ▼
  ┌─────────────────────────┐          ┌──────────────────────────┐
  │ extensions/vscode       │          │ extensions/visual-studio │
  └─────────────────────────┘          └──────────────────────────┘
```

Both engines follow the same pipeline, and the boundary between the stages is deliberate:

```text
git log  ──▶  NormalizedCommit[]  ──▶  EgehanReport  ──▶  EGEHAN.md          (renderer builds it)
             (platform-specific)       (must be identical     egehan-chronicle.html (template draws itself)
                                        in every runtime)     status bar / stats
```

Everything to the left of `NormalizedCommit[]` is plumbing: spawning processes, surviving Windows path
quoting, forcing UTF-8. Everything to the right must behave the same in every runtime, which is why the
conformance fixtures start exactly at that boundary.

## 2. Decision log

### ADR-001 — `core-spec` contains data and never code

**Decision.** The report schema, the classification thresholds, the narrative templates and the HTML
template live in `packages/core-spec` as plain JSON and HTML. It has no `src/`, no build step and nothing
to import.

**Why.** Egehan ships two engines and may ship more. If the thresholds or the narrative templates lived
inside one of them, that engine would silently become the specification and the other would drift behind
it — the classic two-implementations failure, and the one most likely to quietly ruin a project
maintained by one person in their spare time. Keeping the rules in data makes "the two engines agree" a
property CI can _prove_ against shared fixtures, rather than a promise someone has to keep.

**Consequence.** Each engine declares its own types for the schema, which could drift from the schema
itself; CI closes that gap by validating generated reports against `egehan-report.schema.json`. A change
to `spec/rules.json` is expected to move every fixture's expected output — reviewing that diff is how you
find out whether the rule change said what you meant.

### ADR-002 — Narration is deterministic, offline and rule-based

**Decision.** No LLM, no network, no randomness. Template choice is
`parseInt(sha.slice(0,8), 16) % variants.length`.

**Why.** Three independent reasons, each sufficient on its own. A keepsake must still work in ten years
with no API key and no vendor. Many repositories may not legally be sent to a third-party service. And a
generator whose output changes on every run produces a churning diff, which makes the artifacts
impossible to keep in version control — the exact opposite of a chronicle.

**Consequence.** Narrative variety has to come from the dictionaries and the interpolated data rather
than from a model, so the dictionaries carry 108 entry templates per language and the validator rejects
duplicates within a variant list (a duplicate would skew the deterministic choice).

**Consequence, learned the hard way.** Determinism is a property of the _whole artifact_, not just of
the sentences. The Markdown renderer originally printed the generation timestamp in its footer, which
meant every `egehan generate` changed the file — so the post-commit hook of ADR-006 would have attached a
one-line diff to every commit in the project, forever. `rules.json → output.embedGenerationTimeInArtifacts`
is now `false`: the rendered artifacts depend only on the repository, and `generator.generatedAt` survives
only in the JSON report, which is the machine format and the right place for provenance. A test asserts
that the rendered chronicle contains no timestamp, because this is an easy mistake to make twice.

### ADR-003 — The local hour is preserved, never normalized

**Decision.** `localHour` and `localWeekday` come from the commit's own ISO-8601 offset. Timestamps are
never converted to UTC or to the reader's timezone.

**Why.** "Midnight oil" has to mean midnight where the developer actually was. Normalizing to UTC would
turn a 03:18 commit in Istanbul into a 00:18 commit, and a 03:18 commit in São Paulo into a 06:18 one —
destroying the single most emotionally legible signal in the whole history.

### ADR-004 — E-mail addresses are redacted by default

**Decision.** `redactEmails` defaults to `true`. The report carries a truncated SHA-256 of the lowercased
address for identity merging and avatar seeding; `--anonymize` additionally replaces display names.

**Why.** The tool reads `git log` — which contains every contributor's e-mail address — and writes an HTML
file explicitly designed to be shared. A default that leaks a team's addresses the first time someone
runs the tool on a corporate repository would make Egehan unusable in exactly the environments it is
meant for. Privacy here is not a feature; it is the condition of adoption.

### ADR-005 — The time capsule is sealed-only

**Decision.** `egehan capsule` supports one mode: PBKDF2-SHA-256 (600 000 iterations) → AES-256-GCM,
passphrase required, minimum 12 characters. There is no passphrase-free "symbolic" mode. Capsule files
are not git-tracked by default.

**Why.** The ciphertext is embedded in an HTML file the user is likely to publish. A date check performed
in the browser is cosmetic — anyone can change their clock or open the console. A capsule the file can
decrypt by itself is a capsule every reader can decrypt, so shipping that mode would mean advertising
encryption while providing none. Offering it "for convenience" would mostly serve to get someone's
private letter read.

**Why PBKDF2 and not scrypt or Argon2.** The capsule must be decryptable in the browser from the
generated HTML, in Node, and in .NET. Web Crypto provides PBKDF2 and neither of the others, so PBKDF2 is
the only algorithm all three runtimes share. The iteration count compensates within that constraint.

### ADR-006 — Hooks never commit, never stage, never block

**Decision.** `egehan hook install` appends a marked block to `.git/hooks/post-commit` and `post-merge`
that regenerates the artifacts in a detached, non-blocking process. It never runs `git add` or
`git commit`, it detects `core.hooksPath` and existing Husky/Lefthook setups and installs alongside them,
and it no-ops during rebase, merge and bisect.

**Why.** A hook that stages or commits its own output corrupts repositories: it fights interactive
rebase, pollutes bisect, and in the worst case recurses. A hook that blocks makes every commit slower and
gets uninstalled within a week. The artifacts are regenerated silently and committed by the developer
whenever they choose, which works because the generator is deterministic (ADR-002) and therefore idempotent.

**Deference to whoever owns the hooks.** Most repositories that would want Egehan already run something
on commit, and taking over `.git/hooks` is the surest way to get uninstalled. With Husky the block goes
into `.husky/<hook>` — the file a human owns in both v8 and v9, and the one that survives
`husky install` — never into the `_` directory Husky regenerates. With Lefthook nothing is written at
all: Lefthook rewrites its hook files on every install, so anything appended there would vanish without
warning. The command prints the `lefthook.yml` entries to add instead, which is slower for the user and
the only honest option.

**Consequence, learned the hard way.** The hooks directory is resolved with
`git rev-parse --absolute-git-dir`. The obvious `--git-dir` answers a _relative_ `.git` when run from
the repository root, and resolving that against the process working directory installs the hook into
whichever repository the tool itself is running from. A test caught it doing exactly that — which is why
the test suite asserts the resolved directory lies inside the repository being operated on.

### ADR-007 — TypeScript, npm workspaces, Node's own test runner

**Decision.** TypeScript compiled to ESM, npm workspaces (not pnpm), `node:test` for tests,
`node:util.styleText` instead of a colour library. The published `egehan` package has exactly one runtime
dependency: `commander`.

**Why.** npm ships with Node, so a contributor needs nothing beyond a Node install — for an open-source
project hoping for drive-by contributions, every extra required tool is a filter. `node:test` and
`styleText` are good enough for this project's needs, and every dependency avoided is a dependency that
cannot break, bloat or get compromised. TypeScript is non-negotiable in the other direction: five
packages sharing one data contract without compile-time checking is how silent drift happens.

### ADR-008 — The .NET tool multi-targets `net8.0` and `net10.0`

**Decision.** `Egehan.Cli` is packed for both `net8.0` and `net10.0`, with `RollForward=Major`.

**Why.** A global tool is independent of the user's project framework, but not of the runtime installed
on their machine. .NET 8 left support in November 2026, so shipping only `net8.0` would mean launching on
an unsupported runtime; shipping only `net10.0` would fail on the many corporate machines that still have
only the .NET 8 runtime. `RollForward=Major` keeps the `net8.0` asset working as newer runtimes appear.

### ADR-009 — Phased delivery, Visual Studio last

**Decision.** Phase 1 ships the spec, the CLI and the HTML timeline as a complete, tested product. The
VS Code extension, the .NET tool and the VSIX follow in that order. (The VSIX arrived in 0.2.0; how
it is built without being runnable here is ADR-016.)

**Why.** Porting the engine to C# before it has settled means porting a moving target twice. And the
Visual Studio VSIX cannot be built or tested on macOS at all — the VS SDK is Windows-only — so it can
only be verified in CI on a Windows runner. Putting an unverifiable deliverable in the first release
would risk the credibility of everything shipped alongside it.

### ADR-011 — The HTML chronicle renders itself from injected data

**Decision.** `core-spec/templates/egehan-book.html` is a complete page that draws the chronicle
client-side from two JSON blocks the renderer injects. The renderer replaces five markers and does
nothing else; it assembles no HTML.

**Why.** The alternative — each engine building HTML strings — would mean the Node and the .NET
implementations each own a copy of the presentation, and byte-identical output would depend on two
people writing the same markup forever. With a shared template, "both engines produce the same
file" is true by construction: same template, same data, same bytes. It also means a design change
is one edit to one file rather than a coordinated change across two languages.

**Consequence.** The page needs JavaScript. That is a real cost for a keepsake, and it is paid down
two ways: a `<noscript>` block explains the situation and points at `EGEHAN.md`, which is the same
story in a format that needs nothing at all. Everything repository-derived is written with
`textContent`, never `innerHTML` — a commit subject is untrusted input, and a contributor who can
push can otherwise put `<img onerror=…>` into the maintainer's own chronicle. The injected JSON
escapes `<` as `\u003c` for the same reason, so a subject containing `</script>` cannot end the
data block. Both are covered by tests.

### ADR-012 — The passphrase is never a command-line flag

**Decision.** `egehan capsule` has no `--passphrase` option. The passphrase is typed at a prompt
with the echo suppressed, or supplied through `EGEHAN_PASSPHRASE` for automation, which the CLI
warns about when it uses it.

**Why.** A secret passed as an argument is written to the shell's history file and is visible to
every other process on the machine through the process list. For a passphrase that is supposed to
hold for a decade or two, and that cannot be reset, saving a few keystrokes is not worth it. The
unlock date is additionally bound into the ciphertext as AES-GCM additional authenticated data:
that does not make the date a security control — nothing could, on a file the reader holds — but it
makes an edited countdown _tamper-evident_, because the capsule then stops opening.

### ADR-010 — This repository carries no personal content

**Decision.** The project is named Egehan. Beyond the name, no dedication, letter or personal message is
committed to this repository, and the test suite asserts that the dictionaries stay impersonal.

**Why.** The repository is public and will stay public for a long time. A personal message committed into
it is a personal message published to everyone, permanently, and no encryption applied inside a published
file changes that (see ADR-005). The `dedication` field exists in `.egehanrc.json` for users who want one
in _their_ chronicle; it is opt-in and empty here.

### ADR-013 — The editor extensions use the library, not the CLI

**Decision.** The VS Code extension imports the `egehan` package and calls `produceReport` and
`renderHtml` in process. It does not spawn `egehan` as a subprocess, and it does not re-implement
any part of the pipeline.

**Why.** A status bar that started a process on every refresh would be unusable, and one that
reimplemented the pipeline would eventually tell the user something different from the file the git
hook writes — which is the single disagreement this architecture exists to prevent. Sharing the
library also means the extension inherits the privacy defaults, the determinism and the dictionary
contract for free, including languages added after it shipped.

**Consequence.** The extension host loads CommonJS while the package is ESM, so the extension is
bundled with esbuild, which inlines the library and settles the module mismatch. The VSIX therefore
ships one file plus the spec assets and no `node_modules`. Two things fall out of that bundling and
both are covered by tests: the assets are located through an explicit `setAssetRoot()` call rather
than the `EGEHAN_SPEC_DIR` environment variable, because an extension host is shared with every
other extension and changing its environment is not a side effect a library should ask for; and the
package no longer resolves its own location at module scope, because `import.meta` is an empty
object in a CommonJS bundle and the extension used to crash while its modules were still
initialising.

### ADR-014 — The timeline runs under a strict Content-Security-Policy

**Decision.** The webview serves the chronicle with `default-src 'none'`, scripts and styles
allowed only through a per-panel nonce, and no `unsafe-inline` anywhere.

**Why.** On disk the chronicle is a page somebody opens; in the editor it runs beside their source
code. The page already escapes everything repository-derived (ADR-011), so the policy is a second
line rather than a fix — but if that escaping ever regressed, the policy would still stand between
a commit message and the editor. Reaching `'none'` cost one change to the template: a single inline
`style` attribute became a class, because `style-src 'nonce-…'` blocks style attributes in markup.

**Consequence.** Milestone identity is keyed on kind, value and author date rather than commit sha.
A rebase gives every commit a new sha while the story is unchanged, and a sha-keyed extension would
replay the project's entire history as notifications the first time somebody rebased a branch.

### ADR-015 — The .NET engine is proved against the Node engine, not reviewed against it

**Decision.** `Egehan.Core` embeds the contract straight out of `packages/core-spec` and is held to
the expected reports the Node engine generated, by a conformance suite that fails on any difference
outside `generator.platform` and `generator.generatedAt`.

**Why.** Two implementations of one specification drift; the only question is whether anyone notices.
Reading both and agreeing they look equivalent is not a method — it is a hope with a code review
attached. Running both over the same fixtures and diffing the output is a method.

**Consequence.** Porting the engine surfaced four places where the two runtimes quietly disagree, each
of which would have produced a different chronicle on a .NET machine and none of which a test of either
engine alone would have caught:

- **`String.replace` is not `Regex.Replace`.** JavaScript's non-global replace changes the first
  match; .NET's changes every one. Each subject-cleanup step passes an explicit count of 1.
- **Rounding.** `Math.round` rounds halves up; .NET rounds them to even. Every derived number uses
  `MidpointRounding.AwayFromZero`.
- **Locale-aware sorting.** `localeCompare` orders by a language's collation rules, which are a
  property of the reader rather than of the data. Both engines now compare ordinally — the Node side
  was changed to match, since it was the one making the assumption.
- **Resource naming.** The SDK reads `narratives.en.json` as a _localized_ resource, strips the `.en`
  as a culture tag, and names both dictionaries the same thing, so one silently replaced the other.

**Also worth recording:** the suite was made to fail on purpose before it was trusted. A one-line change
to the pulse calculation failed exactly the six conformance cases and nothing else; reverting it restored
them. A comparison that has never failed is not yet evidence of anything.

**What the proof covers now.** Driven through both command-line tools over the same real repository:
`EGEHAN.md` is byte-identical; `egehan-chronicle.html` differs on exactly one line, the
`generator.platform` field; the JSON report is structurally identical once `platform` and
`generatedAt` are excluded. The capsule closes the last loop — a message sealed by the Node engine is
opened by the .NET engine in a test, and by the browser's Web Crypto in the generated page, from one
set of parameters in `rules.json`.

Two further portability traps surfaced while finishing the .NET side, both silent:

- **The hook script was about to exist twice.** Transcribing it into C# would have put the same
  content in two languages — exactly what ADR-001 forbids for the narrative templates. It moved to
  `core-spec/templates/hook.sh`, and both engines interpolate the version and the git verb into it.
- **Astral characters.** System.Text.Json escapes anything above the Basic Multilingual Plane even
  under its relaxed encoder, so every emoji in the dictionaries came out as a surrogate pair while
  `JSON.stringify` wrote them literally. Both files parse to the same strings; only a byte comparison
  of the HTML would ever have noticed.

### ADR-016 — The Visual Studio extension loads the engine in process, and is built where it cannot be run

**Decision.** `extensions/visual-studio` is a VSSDK package that references `Egehan.Core` directly.
To make that possible `Egehan.Core` also targets `netstandard2.0`, because Visual Studio runs
extensions inside `devenv.exe` on .NET Framework. Everything that differs between the two worlds
lives in `Egehan.Core/Compat`; the engine itself carries no `#if`. This supersedes the part of
ADR-009 that left the VSIX out.

**Why in process.** ADR-013, applied to the other IDE. The alternatives were spawning the CLI —
which needs the tool installed, and a process per refresh — or the out-of-process extensibility
model, which cannot host a browser control or place anything in the status bar. Neither gives the
behaviour the VS Code extension has.

**Why `netstandard2.0` and not a second engine.** A port to .NET Framework would be a third
implementation of one contract. Compiling the same source against an older base library is not:
the conformance fixtures apply to it unchanged, and a second suite
(`Egehan.Core.Framework.Tests`) forces that build and holds it to them.

**Consequence, learned from that suite before anyone saw it in a file.** The two runtimes write
the same `double` differently. On the modern ones System.Text.Json emits the shortest form that
round-trips, `0.72`; on .NET Framework it emits seventeen significant digits. Both parse to the
same number, and a chronicle written from Visual Studio would still have differed byte for byte
from one the CLI wrote — a diff on every commit, in a file whose whole promise is that it changes
only when the history does. `Compat.ConfigureJson` corrects it, and the page fixture proves it.

**Consequence.** .NET Framework has no argument list for a child process, only a command line, so
on that target the engine quotes git's arguments itself. A mistake there turns a tag containing a
space into two arguments, which is why the suite drives a real git with quotes, spaces and a
trailing backslash.

**What is verified, and what is not.** The project compiles on any platform against the real
Visual Studio SDK, so every call into the IDE is type-checked on the maintainer's machine. Its
decisions — status bar text, milestone diffing, the page's Content-Security-Policy — are in
`Core/`, free of the IDE, and tested. CI on Windows packages the `.vsix`, checks what it carries,
and runs the engine on .NET Framework. What none of that does is _open Visual Studio_. So the
extension degrades rather than fails wherever it touches something it cannot check: if the status
bar panel is not where it is expected, the entry does not appear and the menu still works; if
WebView2 will not start, the timeline opens in the browser. And it is published by hand, after
being installed once, rather than by the release workflow.

### ADR-017 — The timeline carries every language; the reader chooses

**Decision.** `egehan-chronicle.html` embeds the report in the project's language and, for every
other dictionary, only the fields that language changes — entry, chapter, pulse and milestone
prose, author display names — plus that language's interface strings. The page overlays them on
the one report when the reader switches.

**Why.** The language a project writes its chronicle in is a decision about a committed file, and
ADR-002 is why it lives in `.egehanrc.json` rather than on anyone's machine. But the person
_reading_ a published chronicle did not make that decision, and "regenerate it with `--language`"
is not something a reader can do. Embedding the other language answers that without weakening the
first rule: the file is still the same on every machine.

**Why only the prose.** A second full report would double the file for the sake of data that is
identical in every language. The narration is aligned by position — the nth sentence belongs to
the nth entry — so the renderer refuses a translation whose history has a different shape rather
than risk putting one commit's sentence under another.

**Consequence.** `EGEHAN.md` stays in one language: Markdown cannot switch, and two interleaved
languages would be a worse document than either. The reader's choice is stored against the
language the file was written in, so a project that later changes its language is not overridden
by a click made on an older page.

## 3. Determinism, precisely

Narration must be reproducible across runtimes, so the rules leave nothing to interpretation:

| Concern            | Contract                                                                          |
| ------------------ | --------------------------------------------------------------------------------- |
| Variant choice     | `parseInt(sha.toLowerCase().slice(0, 8), 16) % variants.length`                   |
| Group choice       | the sha of the group's first commit                                               |
| Template filtering | `requires` placeholders must be non-empty; filter first, then index               |
| Wall clock         | only `generator.generatedAt` may depend on it; conformance comparisons exclude it |
| Ordering           | commits oldest-first; authors by first commit, then name; map keys sorted         |
| Floating point     | ratios are computed, then rounded for display only — never stored pre-rounded     |

## 4. Classification precedence

A commit is tested against every category. The first match in `evaluationOrder` becomes its primary
category; the rest become `secondaryCategories` and may contribute at most one modifier clause to the
sentence.

```text
milestone  ▸  birth  ▸  growing-pains  ▸  midnight-oil  ▸  first-steps  ▸  evolution
```

`evolution` is the documented fallback and is therefore last. A lone 03:18 fix becomes `midnight-oil`
with no `growing-pains` modifier, because `growing-pains` requires a _cluster_ — which is what makes the
worked example in the specification come out the way it does.

## 5. Where the risks are

Written down so they stay visible rather than becoming surprises:

- **Two engines drifting.** Mitigated by ADR-001 and the shared fixtures. This is the risk most likely to
  end the project, and the one the architecture is mostly shaped around.
- **Types drifting from the schema.** Mitigated by validating generated reports against the schema in CI.
- **Generated artifacts churning in git.** Mitigated by determinism, and by keeping the generation
  timestamp out of the rendered artifacts entirely (ADR-002). Regressions show up immediately as
  unexpected fixture diffs, and a test asserts the chronicle carries no timestamp.
- **Hook damage in user repositories.** Mitigated by ADR-006. Deserves the most careful tests in the
  project, because the failure mode lands in someone else's repository.
- **Web Crypto and Node disagreeing about the capsule.** The message would be unreadable in the
  one place it was meant to be read. Mitigated by a test that seals with `node:crypto` and opens
  through the Web Crypto API using the template's exact call sequence, and verified once by hand in
  a real browser.
- **The VSIX being wrong in a way no test sees.** It is the only deliverable that cannot be run on
  the maintainer's machine (ADR-016). Mitigated by type-checking it everywhere, testing everything
  in it that decides something, inspecting the package in CI, degrading instead of failing at the
  two points that depend on the IDE's internals — and by not publishing it automatically. If it
  becomes unmaintainable, the honest move is to mark it unmaintained rather than ship something
  broken.
