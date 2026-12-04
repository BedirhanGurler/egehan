using Egehan.Core.Config;

namespace Egehan.VisualStudio.Core
{
    /// <summary>
    /// Editor settings, and what they are allowed to change.
    /// </summary>
    /// <remarks>
    /// Language and tone default to <c>auto</c>, meaning "whatever <c>.egehanrc.json</c> says".
    /// That default is the important part: the chronicle is a project-wide artifact that gets
    /// committed, so if one developer's editor quietly narrated in a different language than
    /// everyone else's, the file would flip back and forth in the diff with every commit. A
    /// personal setting may override it, but only deliberately.
    /// </remarks>
    public sealed class EgehanSettings
    {
        public const string Auto = "auto";

        public string Language { get; set; } = Auto;
        public string Tone { get; set; } = Auto;
        public bool StatusBarEnabled { get; set; } = true;
        public bool MilestoneNotifications { get; set; } = true;
        public bool RefreshOnGitChange { get; set; } = true;
        public int MaxCommits { get; set; } = 5000;

        /// <summary>The project's configuration with only the settings that actually override something.</summary>
        public EgehanConfig Apply(EgehanConfig project)
            => project with
            {
                Language = Language == Auto ? project.Language : Language,
                Tone = Tone == Auto ? project.Tone : Tone,
            };
    }
}
