# Egehan for Visual Studio

Turns your repository's git history into a living chronicle — in the status bar, and in an
interactive timeline one click away. Everything happens on your machine: **no LLM, no API key, no
network request.**

## What it does

**A pulse in the status bar.** `🌱 Egehan: 142. Gün • 318 Commit` — how old the project is and how
much is in it, in the language the chronicle is written in. Hovering shows your coding chronotype,
your most productive hour and your longest streak. Clicking opens the timeline.

**An interactive timeline in a document tab.** Chapters, charts, filters and search over the whole
history — the same single-file page the `egehan` CLI writes, with a `TR | EN` switch in its header.

**Quiet milestone notifications.** The 100th commit, a new release tag, a problem solved at three in
the morning, in the notification bar rather than a dialog. The first run records what already
happened without saying anything.

## Commands

Under **Extensions → Egehan**:

| Command                   | What it does                                                       |
| ------------------------- | ------------------------------------------------------------------ |
| Open the Timeline         | Opens the chronicle in a document tab                              |
| Show the Developer Pulse  | A one-line summary of how this project was built                   |
| Write the Chronicle Files | Writes `EGEHAN.md` and `egehan-chronicle.html` into the repository |
| Refresh                   | Re-reads the history now                                           |
| Install the Git Hooks     | Keeps the chronicle updating after every commit                    |
| Remove the Git Hooks      | Removes them, leaving your other hooks alone                       |
| Chronicle Language        | Auto (follow the project), Türkçe or English                       |

## Settings

**Tools → Options → Egehan**

| Setting                          | Default |                                              |
| -------------------------------- | ------- | -------------------------------------------- |
| Language                         | Auto    | Auto follows the project's `.egehanrc.json`  |
| Tone                             | Auto    | Poetic, Minimalist or Humorous               |
| Show in the status bar           | on      |                                              |
| Milestone notifications          | on      |                                              |
| Refresh when the history changes | on      | After a commit, a merge or a checkout        |
| Maximum commits                  | 5000    | A ceiling, so a huge repository stays snappy |

Language and tone default to **Auto** on purpose: the chronicle is a file a team commits, and it
should not change language depending on whose IDE wrote it last.

## Requirements

- Visual Studio 2022 17.10 or later (x64 or ARM64)
- `git` on the `PATH`
- The Microsoft Edge WebView2 runtime, which Windows 11 and current Windows 10 already have. Without
  it the timeline opens in your browser instead.

## How it is built

The extension loads the Egehan engine — `Egehan.Core`, the same C# the `Egehan.Cli` .NET tool ships —
in process. It does not spawn the CLI and does not re-implement any part of the pipeline, so what
the status bar says and what the git hook writes cannot disagree.

```bash
# Type-check on any platform, against the real Visual Studio SDK
dotnet build extensions/visual-studio

# Package the .vsix (Windows, from a Developer PowerShell)
msbuild extensions/visual-studio/Egehan.VisualStudio.csproj -restore -p:Configuration=Release
```

Everything in `Core/` is free of Visual Studio and is tested in
`packages/dotnet-tool/Egehan.Core.Framework.Tests`. See
[docs/ARCHITECTURE.md](https://github.com/BedirhanGurler/egehan/blob/main/docs/ARCHITECTURE.md),
ADR-016.

## License

MIT
