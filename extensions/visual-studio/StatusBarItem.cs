using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.VisualStudio.PlatformUI;

namespace Egehan.VisualStudio
{
    /// <summary>
    /// The status bar entry.
    /// </summary>
    /// <remarks>
    /// Visual Studio's own status bar API only offers a transient message that the next build or
    /// save overwrites, which is the opposite of what this is for. So the entry is a small WPF
    /// element placed into the status bar's panel, the way VS Code's status bar items sit in
    /// theirs. That panel is found by name rather than through an API, which makes it the one
    /// part of this extension that a future Visual Studio could move — so nothing depends on it:
    /// if the panel is not there, the entry simply does not appear, and every command still works
    /// from the Extensions menu.
    /// </remarks>
    internal sealed class StatusBarItem
    {
        private const string PanelName = "StatusBarPanel";

        private readonly TextBlock _text;
        private readonly Border _element;
        private DockPanel? _panel;

        public StatusBarItem(Action onClick)
        {
            _text = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
            _text.SetResourceReference(TextBlock.ForegroundProperty, EnvironmentColors.StatusBarDefaultTextBrushKey);

            _element = new Border
            {
                Child = _text,
                Padding = new Thickness(8, 0, 8, 0),
                Background = Brushes.Transparent, // hit-testable across the whole padded area
                Cursor = Cursors.Hand,
                Visibility = Visibility.Collapsed,
            };
            _element.MouseLeftButtonUp += (sender, args) =>
            {
                args.Handled = true;
                onClick();
            };
        }

        /// <summary>Shows the entry, attaching it on first use. Must be called on the UI thread.</summary>
        public void Show(string text, string tooltip)
        {
            if (!Attach()) return;

            _text.Text = text;
            _element.ToolTip = tooltip;
            _element.Visibility = Visibility.Visible;
        }

        public void Hide() => _element.Visibility = Visibility.Collapsed;

        public void Remove()
        {
            Hide();
            _panel?.Children.Remove(_element);
            _panel = null;
        }

        private bool Attach()
        {
            if (_panel != null) return true;

            try
            {
                var window = Application.Current?.MainWindow;
                if (window is null) return false;

                var panel = Find(window);
                if (panel is null) return false;

                // Docked right and inserted first, so it sits at the far end and never pushes the
                // IDE's own "Ready" text around.
                DockPanel.SetDock(_element, Dock.Right);
                panel.Children.Insert(0, _element);
                _panel = panel;
                return true;
            }
            catch (Exception)
            {
                // The visual tree is not ours. Whatever went wrong, the answer is "no status bar".
                return false;
            }
        }

        private static DockPanel? Find(DependencyObject root)
        {
            var count = VisualTreeHelper.GetChildrenCount(root);
            for (var index = 0; index < count; index += 1)
            {
                var child = VisualTreeHelper.GetChild(root, index);
                if (child is DockPanel panel && panel.Name == PanelName) return panel;

                var found = Find(child);
                if (found != null) return found;
            }
            return null;
        }
    }
}
