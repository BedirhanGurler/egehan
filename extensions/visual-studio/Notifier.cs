using System;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Imaging.Interop;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;

namespace Egehan.VisualStudio
{
    /// <summary>
    /// A line in the IDE's notification bar, optionally with one action.
    /// </summary>
    /// <remarks>
    /// Never a message box. A milestone is good news, not a decision, and nothing this extension
    /// has to say is worth stopping somebody mid-thought for: the bar appears under the toolbar,
    /// waits, and goes away when it is closed.
    /// </remarks>
    internal static class Notifier
    {
        public static void Show(
            IServiceProvider services,
            string message,
            ImageMoniker icon,
            string? actionText = null,
            Action? action = null)
        {
            ThreadHelper.ThrowIfNotOnUIThread();

            try
            {
                if (!(services.GetService(typeof(SVsShell)) is IVsShell shell)) return;
                if (ErrorHandler.Failed(shell.GetProperty((int)__VSSPROPID7.VSSPROPID_MainWindowInfoBarHost, out var hostObject))) return;
                if (!(hostObject is IVsInfoBarHost host)) return;
                if (!(services.GetService(typeof(SVsInfoBarUIFactory)) is IVsInfoBarUIFactory factory)) return;

                var actions = actionText is null || action is null
                    ? Array.Empty<InfoBarActionItem>()
                    : new InfoBarActionItem[] { new InfoBarHyperlink(actionText) };

                var model = new InfoBarModel(
                    new[] { new InfoBarTextSpan("Egehan: " + message) },
                    actions,
                    icon,
                    isCloseButtonVisible: true);

                var element = factory.CreateInfoBar(model);
                var events = new Events(action);
                element.Advise(events, out var cookie);
                events.Cookie = cookie;
                host.AddInfoBar(element);
            }
            catch (Exception error)
            {
                // A notification that cannot be shown is not worth a second failure.
                ActivityLog.TryLogWarning("Egehan", error.ToString());
            }
        }

        private sealed class Events : IVsInfoBarUIEvents
        {
            private readonly Action? _action;

            public Events(Action? action) => _action = action;

            public uint Cookie { get; set; }

            public void OnClosed(IVsInfoBarUIElement infoBarUIElement)
            {
                ThreadHelper.ThrowIfNotOnUIThread();
                infoBarUIElement.Unadvise(Cookie);
            }

            public void OnActionItemClicked(IVsInfoBarUIElement infoBarUIElement, IVsInfoBarActionItem actionItem)
            {
                ThreadHelper.ThrowIfNotOnUIThread();
                _action?.Invoke();
                infoBarUIElement.Close();
            }
        }
    }
}
