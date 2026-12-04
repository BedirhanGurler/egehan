using System;
using System.Collections.Generic;
using System.ComponentModel.Design;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Egehan.Core.Git;
using Egehan.Core.Hooks;
using Egehan.Core.Spec;
using Egehan.VisualStudio.Core;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Imaging;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Events;
using Microsoft.VisualStudio.Shell.Interop;
using Task = System.Threading.Tasks.Task;

namespace Egehan.VisualStudio
{
    /// <summary>
    /// Egehan for Visual Studio.
    /// </summary>
    /// <remarks>
    /// Three behaviours, in order of how often they matter: a status bar entry showing how old the
    /// project is and how much is in it, a timeline one click away, and a quiet notification when
    /// the project reaches a milestone. It is the VS Code extension's behaviour, on the other
    /// engine: the history is read by Egehan.Core in process, so what the status bar says and what
    /// the git hook writes cannot disagree (docs/ARCHITECTURE.md, ADR-013).
    ///
    /// The package loads in the background once a solution or a folder is open, and never before:
    /// an extension that slows the IDE's start is one that gets removed.
    /// </remarks>
    [PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
    [InstalledProductRegistration("Egehan — Living Code Chronicle", "Turns a repository's git history into a living chronicle. Offline, deterministic, no API key.", Ids.Version)]
    [Guid(Ids.PackageString)]
    [ProvideMenuResource("Menus.ctmenu", 1)]
    [ProvideBindingPath]
    [ProvideOptionPage(typeof(OptionsPage), "Egehan", "General", 0, 0, true)]
    [ProvideToolWindow(typeof(ChronicleWindow), Style = VsDockStyle.Tabbed, Window = "DocumentWell", Orientation = ToolWindowOrientation.none)]
    [ProvideAutoLoad(VSConstants.UICONTEXT.SolutionExists_string, PackageAutoLoadFlags.BackgroundLoad)]
    [ProvideAutoLoad(VSConstants.UICONTEXT.FolderOpened_string, PackageAutoLoadFlags.BackgroundLoad)]
    public sealed class EgehanPackage : AsyncPackage
    {
        private const int RefreshDebounceMilliseconds = 1200;

        private readonly List<FileSystemWatcher> _watchers = new List<FileSystemWatcher>();
        private readonly MilestoneStore _milestones =
            new MilestoneStore(Path.Combine(ChronicleWindow.DataDirectory, "milestones.json"));

        private StatusBarItem? _statusBar;
        private Timer? _debounce;
        private Chronicle? _chronicle;
        private string? _watchedDirectory;
        private int _refreshing;

        internal static EgehanPackage? Current { get; private set; }

        protected override async Task InitializeAsync(CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
        {
            await JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);
            Current = this;

            _statusBar = new StatusBarItem(() => Run(OpenTimelineAsync));
            _debounce = new Timer(_ => Run(() => RefreshAsync(announceFailure: false)), null, Timeout.Infinite, Timeout.Infinite);

            if (await GetServiceAsync(typeof(IMenuCommandService)) is OleMenuCommandService commands)
            {
                Add(commands, Ids.OpenTimeline, OpenTimelineAsync);
                Add(commands, Ids.WriteFiles, WriteFilesAsync);
                Add(commands, Ids.ShowPulse, ShowPulseAsync);
                Add(commands, Ids.Refresh, () => RefreshAsync(announceFailure: true));
                Add(commands, Ids.InstallHooks, () => ManageHooksAsync(install: true));
                Add(commands, Ids.RemoveHooks, () => ManageHooksAsync(install: false));
                AddLanguage(commands, Ids.LanguageAuto, ChronicleLanguage.Auto);
                AddLanguage(commands, Ids.LanguageTurkish, ChronicleLanguage.Turkish);
                AddLanguage(commands, Ids.LanguageEnglish, ChronicleLanguage.English);
            }

            SolutionEvents.OnAfterOpenSolution += OnWorkspaceChanged;
            SolutionEvents.OnAfterCloseSolution += OnWorkspaceChanged;
            SolutionEvents.OnAfterOpenFolder += OnWorkspaceChanged;
            SolutionEvents.OnAfterCloseFolder += OnWorkspaceChanged;

            await RefreshAsync(announceFailure: false);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                SolutionEvents.OnAfterOpenSolution -= OnWorkspaceChanged;
                SolutionEvents.OnAfterCloseSolution -= OnWorkspaceChanged;
                SolutionEvents.OnAfterOpenFolder -= OnWorkspaceChanged;
                SolutionEvents.OnAfterCloseFolder -= OnWorkspaceChanged;

                _debounce?.Dispose();
                DisposeWatchers();
                if (Current == this) Current = null;
            }
            base.Dispose(disposing);
        }

        /* ------------------------------------------------------------------ *
         * Plumbing
         * ------------------------------------------------------------------ */

        /// <summary>
        /// Runs a command without letting it take the IDE down with it.
        /// </summary>
        /// <remarks>
        /// Everything that can ordinarily go wrong — not a repository, no commits yet, a broken
        /// config file — is an ordinary situation in an IDE that opens whatever it is pointed at.
        /// It is reported in the notification bar and logged, never thrown at the user.
        /// </remarks>
        private void Run(Func<Task> action)
            => _ = JoinableTaskFactory.RunAsync(async () =>
            {
                try
                {
                    await action();
                }
                catch (Exception error)
                {
                    await JoinableTaskFactory.SwitchToMainThreadAsync();
                    Log(error);
                    Notifier.Show(this, error.Message, KnownMonikers.StatusWarning);
                }
            });

        private void Add(OleMenuCommandService commands, int id, Func<Task> action)
            => commands.AddCommand(new OleMenuCommand((sender, args) => Run(action), new CommandID(Ids.CommandSet, id)));

        private void AddLanguage(OleMenuCommandService commands, int id, ChronicleLanguage language)
        {
            var command = new OleMenuCommand(
                (sender, args) =>
                {
                    ThreadHelper.ThrowIfNotOnUIThread();
                    var options = Options();
                    if (options.Language == language) return;
                    options.Language = language;
                    options.SaveSettingsToStorage();
                    SettingsChanged();
                },
                new CommandID(Ids.CommandSet, id));

            // The check mark is the whole point of the submenu: it shows the current choice.
            command.BeforeQueryStatus += (sender, args) =>
            {
                ThreadHelper.ThrowIfNotOnUIThread();
                command.Checked = Options().Language == language;
            };

            commands.AddCommand(command);
        }

        private OptionsPage Options() => (OptionsPage)GetDialogPage(typeof(OptionsPage));

        internal void SettingsChanged()
        {
            _watchedDirectory = null; // the watcher setting may have changed
            Run(() => RefreshAsync(announceFailure: false));
        }

        private void OnWorkspaceChanged(object? sender, EventArgs args)
            => Run(() => RefreshAsync(announceFailure: false));

        private static void Log(Exception error)
            => ActivityLog.TryLogWarning("Egehan", error.ToString());

        /// <summary>The solution's directory, or the open folder's. Null when nothing is open.</summary>
        private async System.Threading.Tasks.Task<string?> WorkspaceDirectoryAsync()
        {
            await JoinableTaskFactory.SwitchToMainThreadAsync();

            if (!(await GetServiceAsync(typeof(SVsSolution)) is IVsSolution solution)) return null;
            if (ErrorHandler.Failed(solution.GetSolutionInfo(out var directory, out _, out _))) return null;

            return string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory) ? null : directory;
        }

        /* ------------------------------------------------------------------ *
         * Refreshing
         * ------------------------------------------------------------------ */

        private async Task RefreshAsync(bool announceFailure)
        {
            await JoinableTaskFactory.SwitchToMainThreadAsync();

            var directory = await WorkspaceDirectoryAsync();
            var settings = Options().ToSettings();

            if (directory is null)
            {
                _chronicle = null;
                _statusBar?.Hide();
                DisposeWatchers();
                return;
            }

            // One read at a time. A second request while one is running is not dropped: the
            // debounce timer asks again shortly, by which time the first has finished.
            if (Interlocked.Exchange(ref _refreshing, 1) == 1)
            {
                ScheduleRefresh();
                return;
            }

            Chronicle chronicle;
            try
            {
                // Reading history spawns git and can take a while on a large repository. Never on
                // the UI thread.
                chronicle = await Task.Run(() => ChronicleBuilder.Build(directory, settings, Ids.Version));
            }
            catch (Exception error)
            {
                await JoinableTaskFactory.SwitchToMainThreadAsync();
                _chronicle = null;
                _statusBar?.Hide();
                Log(error);
                if (announceFailure) Notifier.Show(this, error.Message, KnownMonikers.StatusWarning);
                return;
            }
            finally
            {
                Interlocked.Exchange(ref _refreshing, 0);
            }

            await JoinableTaskFactory.SwitchToMainThreadAsync();
            _chronicle = chronicle;

            if (settings.StatusBarEnabled)
            {
                _statusBar?.Show(
                    StatusText.Text(chronicle.Report, chronicle.Dictionary),
                    StatusText.Tooltip(chronicle.Report, chronicle.Dictionary));
            }
            else
            {
                _statusBar?.Hide();
            }

            Watch(chronicle.RepositoryRoot, settings.RefreshOnGitChange);

            if (FindToolWindow(typeof(ChronicleWindow), 0, false) is ChronicleWindow window && window.Frame != null)
            {
                await ShowInWindowAsync(window, chronicle, bringForward: false);
            }

            AnnounceMilestones(chronicle, settings);
        }

        private void ScheduleRefresh()
            => _debounce?.Change(RefreshDebounceMilliseconds, Timeout.Infinite);

        /// <summary>
        /// Watches the one file that moves whenever history does.
        /// </summary>
        /// <remarks>
        /// <c>.git/logs/HEAD</c> gets a line appended on every commit, merge, checkout, reset and
        /// rebase step, and unlike the index it is not rewritten constantly while you work.
        /// Watching it is far cheaper than polling.
        /// </remarks>
        private void Watch(string repositoryRoot, bool enabled)
        {
            if (!enabled)
            {
                DisposeWatchers();
                return;
            }
            if (string.Equals(_watchedDirectory, repositoryRoot, StringComparison.OrdinalIgnoreCase)) return;

            DisposeWatchers();
            _watchedDirectory = repositoryRoot;

            AddWatcher(Path.Combine(repositoryRoot, ".git", "logs"), "HEAD");
            AddWatcher(repositoryRoot, ".egehanrc.json");
        }

        private void AddWatcher(string directory, string file)
        {
            try
            {
                if (!Directory.Exists(directory)) return;

                var watcher = new FileSystemWatcher(directory, file)
                {
                    NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
                };
                watcher.Changed += (sender, args) => ScheduleRefresh();
                watcher.Created += (sender, args) => ScheduleRefresh();
                watcher.Deleted += (sender, args) => ScheduleRefresh();
                watcher.Renamed += (sender, args) => ScheduleRefresh();
                watcher.EnableRaisingEvents = true;
                _watchers.Add(watcher);
            }
            catch (Exception error) when (error is IOException || error is ArgumentException || error is UnauthorizedAccessException)
            {
                // Without a watcher the chronicle is still one "Refresh" away.
            }
        }

        private void DisposeWatchers()
        {
            foreach (var watcher in _watchers) watcher.Dispose();
            _watchers.Clear();
            _watchedDirectory = null;
        }

        /* ------------------------------------------------------------------ *
         * Milestones
         * ------------------------------------------------------------------ */

        private void AnnounceMilestones(Chronicle chronicle, EgehanSettings settings)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (!settings.MilestoneNotifications) return;

            var diff = Milestones.Compare(chronicle.Report, _milestones.Read(chronicle.RepositoryRoot));
            _milestones.Write(chronicle.RepositoryRoot, diff.Seen);

            // The first run records history without announcing it.
            if (diff.Seeded) return;

            var celebration = Milestones.Celebration(diff.Announce, chronicle.Dictionary.Milestones.Celebration.Title);
            if (celebration is null) return;

            Notifier.Show(
                this,
                celebration,
                KnownMonikers.StatusInformation,
                chronicle.Dictionary.Milestones.Celebration.Action,
                () => Run(OpenTimelineAsync));
        }

        /* ------------------------------------------------------------------ *
         * Commands
         * ------------------------------------------------------------------ */

        private async System.Threading.Tasks.Task<Chronicle?> RequireChronicleAsync()
        {
            if (_chronicle is null) await RefreshAsync(announceFailure: true);
            return _chronicle;
        }

        private async Task OpenTimelineAsync()
        {
            var chronicle = await RequireChronicleAsync();
            if (chronicle is null) return;

            await JoinableTaskFactory.SwitchToMainThreadAsync();

            if (!(FindToolWindow(typeof(ChronicleWindow), 0, true) is ChronicleWindow window) || window.Frame is null)
            {
                throw new InvalidOperationException("The Egehan timeline window could not be created.");
            }

            await ShowInWindowAsync(window, chronicle, bringForward: true);
        }

        private async Task ShowInWindowAsync(ChronicleWindow window, Chronicle chronicle, bool bringForward)
        {
            await JoinableTaskFactory.SwitchToMainThreadAsync();

            // Rendering embeds every language, which means narrating the history again. Off the
            // UI thread, like the first read.
            var html = await Task.Run(() => chronicle.RenderHtml());
            await JoinableTaskFactory.SwitchToMainThreadAsync();

            if (bringForward) ErrorHandler.ThrowOnFailure(((IVsWindowFrame)window.Frame).Show());

            try
            {
                await window.ShowAsync(chronicle.Report.Project.Name, chronicle.RepositoryRoot, html);
            }
            catch (Exception error)
            {
                // WebView2 missing or refusing to start is the one failure worth a fallback: the
                // page is a file, and a browser can show it.
                Log(error);
                if (!bringForward) return;

                ((IVsWindowFrame)window.Frame).Hide();
                ChronicleWindow.OpenInBrowser(ChronicleWindow.WritePage(chronicle.RepositoryRoot, html));
                Notifier.Show(
                    this,
                    "The timeline could not be shown inside Visual Studio (WebView2 is unavailable), so it was opened in your browser instead.",
                    KnownMonikers.StatusInformation);
            }
        }

        private async Task ShowPulseAsync()
        {
            var chronicle = await RequireChronicleAsync();
            if (chronicle is null) return;

            await JoinableTaskFactory.SwitchToMainThreadAsync();

            var open = chronicle.Dictionary.UiString("openChronicle");
            Notifier.Show(
                this,
                chronicle.Report.Pulse.Narrative,
                KnownMonikers.StatusInformation,
                open.Length > 0 ? open : "Open the timeline",
                () => Run(OpenTimelineAsync));
        }

        private async Task WriteFilesAsync()
        {
            var chronicle = await RequireChronicleAsync();
            if (chronicle is null) return;

            var written = await Task.Run(() => chronicle.WriteFiles());

            await JoinableTaskFactory.SwitchToMainThreadAsync();
            Notifier.Show(this, string.Join(" · ", written.Select(Path.GetFileName)), KnownMonikers.StatusOK);
        }

        private async Task ManageHooksAsync(bool install)
        {
            var directory = await WorkspaceDirectoryAsync();
            if (directory is null) return;

            var summary = await Task.Run(() =>
            {
                var git = new GitRunner(directory, EgehanRules.Load());
                if (!Repository.IsGitRepository(git)) throw new Egehan.Core.NotARepositoryException(directory);

                var target = HookManager.ResolveTarget(git, Repository.Read(git).Root);

                // Lefthook rewrites its hook files on every install, so nothing is written there;
                // the explanation says what to add to its configuration instead.
                if (target.Owner == HookOwner.Lefthook) return target.Explanation;

                var results = install ? HookManager.Install(target, Ids.Version) : HookManager.Uninstall(target);
                return string.Join(" · ", results.Select(result => result.Hook + ": " + result.Action.ToString().ToLowerInvariant()));
            });

            await JoinableTaskFactory.SwitchToMainThreadAsync();
            Notifier.Show(this, summary, KnownMonikers.StatusInformation);
        }
    }
}
