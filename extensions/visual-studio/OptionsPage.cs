using System.ComponentModel;
using System.Runtime.InteropServices;
using Egehan.VisualStudio.Core;
using Microsoft.VisualStudio.Shell;

namespace Egehan.VisualStudio
{
    public enum ChronicleLanguage
    {
        Auto,
        Turkish,
        English,
    }

    public enum ChronicleTone
    {
        Auto,
        Poetic,
        Minimalist,
        Humorous,
    }

    /// <summary>
    /// Tools → Options → Egehan.
    /// </summary>
    /// <remarks>
    /// The same settings the VS Code extension has, with the same defaults. <c>Auto</c> is the
    /// default for language and tone on purpose: it means "whatever the project's
    /// <c>.egehanrc.json</c> says", which keeps everyone on a team reading the same chronicle.
    /// </remarks>
    [ComVisible(true)]
    [Guid("5a0d6f0b-3c1e-4c53-9f0b-6a3f3d1c7b21")]
    public sealed class OptionsPage : DialogPage
    {
        [Category("Narration")]
        [DisplayName("Language")]
        [Description("Auto uses the language in the project's .egehanrc.json, which keeps everyone on the team looking at the same chronicle. The timeline also has its own TR / EN switch for a quick look in the other language.")]
        [DefaultValue(ChronicleLanguage.Auto)]
        public ChronicleLanguage Language { get; set; } = ChronicleLanguage.Auto;

        [Category("Narration")]
        [DisplayName("Tone")]
        [Description("Auto uses the tone in the project's .egehanrc.json.")]
        [DefaultValue(ChronicleTone.Auto)]
        public ChronicleTone Tone { get; set; } = ChronicleTone.Auto;

        [Category("Status bar")]
        [DisplayName("Show in the status bar")]
        [Description("Show the project's age and commit count in the status bar.")]
        [DefaultValue(true)]
        public bool StatusBarEnabled { get; set; } = true;

        [Category("Notifications")]
        [DisplayName("Milestone notifications")]
        [Description("Show a gentle notification when the project reaches a milestone.")]
        [DefaultValue(true)]
        public bool MilestoneNotifications { get; set; } = true;

        [Category("Refreshing")]
        [DisplayName("Refresh when the history changes")]
        [Description("Refresh when the repository's HEAD moves — after a commit, a merge or a checkout.")]
        [DefaultValue(true)]
        public bool RefreshOnGitChange { get; set; } = true;

        [Category("Refreshing")]
        [DisplayName("Maximum commits")]
        [Description("Stop reading after this many commits, so a very large repository does not slow the IDE.")]
        [DefaultValue(5000)]
        public int MaxCommits { get; set; } = 5000;

        public EgehanSettings ToSettings() => new EgehanSettings
        {
            Language = LanguageCode(Language),
            Tone = Tone == ChronicleTone.Auto ? EgehanSettings.Auto : Tone.ToString().ToLowerInvariant(),
            StatusBarEnabled = StatusBarEnabled,
            MilestoneNotifications = MilestoneNotifications,
            RefreshOnGitChange = RefreshOnGitChange,
            MaxCommits = MaxCommits < 100 ? 100 : MaxCommits,
        };

        public static string LanguageCode(ChronicleLanguage language)
        {
            switch (language)
            {
                case ChronicleLanguage.Turkish: return "tr";
                case ChronicleLanguage.English: return "en";
                default: return EgehanSettings.Auto;
            }
        }

        protected override void OnApply(PageApplyEventArgs e)
        {
            base.OnApply(e);
            if (e.ApplyBehavior == ApplyKind.Apply) EgehanPackage.Current?.SettingsChanged();
        }
    }
}
