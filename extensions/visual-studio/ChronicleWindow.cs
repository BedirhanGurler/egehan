using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Media;
using Egehan.VisualStudio.Core;
using Microsoft.VisualStudio.PlatformUI;
using Microsoft.VisualStudio.Shell;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace Egehan.VisualStudio
{
    /// <summary>
    /// The timeline, in a document tab.
    /// </summary>
    /// <remarks>
    /// One window, reused: opening the chronicle twice brings the existing tab forward. The page
    /// is the same single self-contained file the CLI writes, shown in a WebView2 control that is
    /// allowed to display that one file and nothing else — no navigation away from it, no new
    /// windows, no developer tools, and a Content-Security-Policy that forbids the network.
    ///
    /// The page is written to a file and navigated to rather than handed over as a string,
    /// because WebView2 refuses strings above two megabytes and a long history exceeds that.
    /// </remarks>
    [Guid(Ids.ChronicleWindowString)]
    public sealed class ChronicleWindow : ToolWindowPane
    {
        private readonly Grid _host = new Grid();
        private WebView2? _view;
        private Task? _ready;
        private string? _page;

        public ChronicleWindow() : base(null)
        {
            Caption = "Egehan";
            Content = _host;
            VSColorTheme.ThemeChanged += OnThemeChanged;
        }

        /// <summary>Where the extension keeps its own files: the rendered page and the browser profile.</summary>
        internal static string DataDirectory
            => Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Egehan", "VisualStudio");

        /// <summary>Writes the hardened page for a repository and returns its path.</summary>
        internal static string WritePage(string repositoryRoot, string html)
        {
            var directory = Path.Combine(DataDirectory, "timeline");
            Directory.CreateDirectory(directory);

            var path = Path.Combine(directory, Slug(repositoryRoot) + ".html");
            File.WriteAllText(path, WebViewHtml.Harden(html, NewNonce()), new UTF8Encoding(false));
            return path;
        }

        public async Task ShowAsync(string title, string repositoryRoot, string html)
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();

            Caption = title;
            _page = WritePage(repositoryRoot, html);

            _ready ??= CreateViewAsync();
            await _ready;

            _view!.CoreWebView2.Navigate(new Uri(_page).AbsoluteUri);
        }

        /// <summary>Opens a page in the default browser — the fallback when WebView2 is unavailable.</summary>
        internal static void OpenInBrowser(string path)
            => Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });

        private async Task CreateViewAsync()
        {
            var view = new WebView2();
            _host.Children.Add(view);

            try
            {
                // The profile lives under the user's own data directory: the default location is
                // next to devenv.exe, which is not writable.
                var environment = await CoreWebView2Environment.CreateAsync(
                    null, Path.Combine(DataDirectory, "WebView2"));
                await view.EnsureCoreWebView2Async(environment);
            }
            catch
            {
                _host.Children.Remove(view);
                view.Dispose();
                _ready = null;
                throw;
            }

            var core = view.CoreWebView2;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsWebMessageEnabled = false;
            core.Settings.AreHostObjectsAllowed = false;
            core.Settings.IsZoomControlEnabled = true;

            // The control shows the chronicle and nothing else. A link in a commit message is text,
            // not somewhere this window can be sent.
            core.NavigationStarting += (sender, args) =>
            {
                if (_page is null || !string.Equals(args.Uri, new Uri(_page).AbsoluteUri, StringComparison.OrdinalIgnoreCase))
                {
                    args.Cancel = true;
                }
            };
            core.NewWindowRequested += (sender, args) => args.Handled = true;

            _view = view;
            ApplyTheme();
        }

        private void OnThemeChanged(ThemeChangedEventArgs e) => ApplyTheme();

        /// <summary>Makes the page's light/dark choice follow the IDE's theme rather than Windows'.</summary>
        private void ApplyTheme()
        {
            try
            {
                var core = _view?.CoreWebView2;
                if (core is null) return;

                var background = VSColorTheme.GetThemedColor(EnvironmentColors.ToolWindowBackgroundColorKey);
                var dark = background.GetBrightness() < 0.5f;

                core.Profile.PreferredColorScheme = dark
                    ? CoreWebView2PreferredColorScheme.Dark
                    : CoreWebView2PreferredColorScheme.Light;
                _view!.DefaultBackgroundColor = background;
                _host.Background = new SolidColorBrush(Color.FromArgb(background.A, background.R, background.G, background.B));
            }
            catch (Exception)
            {
                // A theme that cannot be applied leaves the page on the system's choice.
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                VSColorTheme.ThemeChanged -= OnThemeChanged;
                _view?.Dispose();
                _view = null;
            }
            base.Dispose(disposing);
        }

        private static string Slug(string value)
        {
            using (var sha = SHA256.Create())
            {
                var digest = sha.ComputeHash(Encoding.UTF8.GetBytes(value.ToLowerInvariant()));
                var text = new StringBuilder(24);
                for (var index = 0; index < 12; index += 1) text.Append(digest[index].ToString("x2"));
                return text.ToString();
            }
        }

        private static string NewNonce()
        {
            var bytes = new byte[16];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(bytes);
            var text = new StringBuilder(32);
            foreach (var b in bytes) text.Append(b.ToString("x2"));
            return text.ToString();
        }
    }
}
