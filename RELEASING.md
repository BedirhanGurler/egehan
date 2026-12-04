# Releasing

Four artifacts, one version, one tag. Everything is published by
[`.github/workflows/release.yml`](.github/workflows/release.yml), which runs the whole test suite
first and refuses to publish anything if the three manifests disagree with the tag.

| Artifact         | Registry                  | Name                                                         |
| ---------------- | ------------------------- | ------------------------------------------------------------ |
| CLI              | npm                       | `egehan`                                                     |
| CLI              | NuGet                     | `Egehan.Cli`                                                 |
| Editor extension | VS Code Marketplace       | `bedirhangurler.egehan-vscode`                               |
| Editor extension | Visual Studio Marketplace | `Egehan.VisualStudio.vsix` — **uploaded by hand**, see below |

> Türkçe, adım adım anlatımı: [docs/YAYINLAMA.md](docs/YAYINLAMA.md)

## One-time setup

These need accounts and tokens, and nothing in the repository can create them for you.

### 1. npm

1. Create an account on [npmjs.com](https://www.npmjs.com/) and enable two-factor authentication.
2. Create a **Granular Access Token** with write access to the `egehan` package (or to all
   packages, if it does not exist yet), under _Access Tokens → Generate New Token_.
3. Add it to the repository as the secret **`NPM_TOKEN`**
   (_Settings → Secrets and variables → Actions_).

The workflow publishes with `--provenance`, so npm records which workflow run and which commit
produced the tarball, and shows a verified badge on the package page. That needs the
`id-token: write` permission the workflow already requests — nothing extra to configure.

### 2. NuGet

1. Create an account on [nuget.org](https://www.nuget.org/) and enable two-factor authentication.
2. Under _API Keys_, create a key scoped to **Push** for the package pattern `Egehan.*`.
3. Add it as the secret **`NUGET_API_KEY`**.

The first push of a brand-new package id can take a few minutes to index.

### 3. VS Code Marketplace

No secret here. Marketplace Trusted Publishing verifies the workflow over OIDC, so there is no
token to store or rotate. (Azure DevOps retired global PATs on 1 December 2026, and creating a new
Azure DevOps organisation now requires a paid Azure subscription — this route avoids both.)

1. Create the publisher at
   [marketplace.visualstudio.com/manage](https://marketplace.visualstudio.com/manage), with the id
   **`bedirhangurler`** — it must match the `publisher` field in
   `extensions/vscode-extension/package.json`. A Microsoft account is enough; no Azure DevOps
   organisation is needed.
2. In the publisher, open **Trusted Publishing → Create** and add a policy: repository owner
   `BedirhanGurler`, repository `egehan`, workflow `release.yml`, environment empty.

> The `vscode` job runs with `id-token: write` and publishes with `vsce publish --oidc`. The
> credential Marketplace hands back expires after 15 minutes.

### 4. Visual Studio Marketplace

Nothing to set up in the repository. The workflow builds `Egehan.VisualStudio.vsix` on a Windows
runner, checks what it carries, and attaches it to the GitHub release. It does not publish it.

That is deliberate. A VSIX can only be run inside Visual Studio, and nothing in CI opens Visual
Studio — so the release workflow can prove the package is complete, and cannot prove it works.
Somebody has to install it once first:

1. Download `Egehan.VisualStudio.vsix` from the release (or from a dry run's artifacts).
2. Double-click it on a machine with Visual Studio 2022 17.10 or later, then open a repository.
3. Check the five things that depend on the IDE: the entry appears at the right of the status bar;
   **Extensions → Egehan → Open the Timeline** shows the page in a tab; the `TR | EN` switch works;
   **Chronicle Language** shows a check mark and changes the status bar; **Tools → Options → Egehan**
   opens.
4. Upload the same file at
   [marketplace.visualstudio.com/manage](https://marketplace.visualstudio.com/manage) →
   _New extension → Visual Studio_, under the same `bedirhangurler` publisher. The overview is
   `extensions/visual-studio/README.md`.

## Rehearsing

Before the first real release, run the workflow by hand with the dry run left on:

_Actions → Release → Run workflow → `dry-run: true`_

It builds and verifies everything, packs all four artifacts, uploads the `.nupkg` and both `.vsix`
files as workflow artifacts, and publishes nothing. Download them and install them locally:

```bash
code --install-extension egehan.vsix
dotnet tool install -g --add-source ./ Egehan.Cli
```

## Releasing

```bash
# 1. Set the version everywhere at once
node scripts/set-version.mjs 0.2.0

# 2. Write what changed
$EDITOR CHANGELOG.md

# 3. Commit and tag
git add -A
git commit -m "chore(release): 0.2.0"
git tag -a v0.2.0 -m "v0.2.0"   # annotated: --follow-tags skips lightweight tags
git push origin main --follow-tags
```

Pushing the tag is what starts the release. The workflow verifies, publishes to npm, NuGet and the
VS Code Marketplace, builds the Visual Studio extension, and creates a GitHub release with the
`.nupkg` and both `.vsix` files attached. The Visual Studio one is then uploaded by hand (step 4
above).

## Afterwards

- `npm view egehan` — the version, and the provenance badge on the package page.
- `dotnet tool install -g Egehan.Cli` on a clean machine.
- The extension page on the Marketplace: icon, README, categories.
- Run `npx egehan` in a repository that is not this one.

## If something goes wrong

Each registry has different rules, and none of them is an undo button:

- **npm** allows unpublishing a version within 72 hours, and only if nothing depends on it.
  Afterwards, `npm deprecate` is the honest option, followed by a patch release.
- **NuGet** does not allow deleting a version at all. `dotnet nuget delete` only unlists it, which
  hides it from search while leaving it installable. Publish a patch.
- **VS Code Marketplace** lets you unpublish a version, and the extension page keeps a history.

Which is the real reason the workflow runs the whole suite before it publishes anything: for two
of the three, the release is permanent the moment it lands.
