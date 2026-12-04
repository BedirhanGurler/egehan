using System;
using System.Collections.Generic;
using System.IO;
using Egehan.Core;
using Egehan.Core.Config;
using Egehan.Core.Git;
using Egehan.Core.Model;
using Egehan.Core.Render;
using Egehan.Core.Spec;

namespace Egehan.VisualStudio.Core
{
    /// <summary>What the extension knows about the open repository at one moment.</summary>
    public sealed class Chronicle
    {
        public Chronicle(
            EgehanReport report,
            NarrativeDictionary dictionary,
            string repositoryRoot,
            Func<IReadOnlyList<ChronicleTranslation>> translations)
        {
            Report = report;
            Dictionary = dictionary;
            RepositoryRoot = repositoryRoot;
            Translations = translations;
        }

        public EgehanReport Report { get; }
        public NarrativeDictionary Dictionary { get; }
        public string RepositoryRoot { get; }

        /// <summary>The other languages, for the timeline's own language switch. Narrated on first use.</summary>
        public Func<IReadOnlyList<ChronicleTranslation>> Translations { get; }

        /// <summary>The timeline page, exactly as <c>egehan generate</c> writes it.</summary>
        public string RenderHtml()
            => HtmlRenderer.Render(Report, Dictionary, EgehanRules.Load(), Translations());

        /// <summary>Writes <c>EGEHAN.md</c> and <c>egehan-chronicle.html</c> into the repository.</summary>
        public IReadOnlyList<string> WriteFiles()
            => Artifacts.Write(Report, Dictionary, EgehanRules.Load(), RepositoryRoot, "both", Translations);
    }

    /// <summary>
    /// The bridge to the engine.
    /// </summary>
    /// <remarks>
    /// The extension uses the library in process rather than spawning the CLI (docs/ARCHITECTURE.md,
    /// ADR-013). A status bar that started a process on every refresh would be unusable, and one
    /// that re-implemented the pipeline would eventually disagree with the file the git hook
    /// writes — which is the one thing the whole architecture is arranged to prevent.
    ///
    /// Nothing here touches Visual Studio, so it can be tested without it.
    /// </remarks>
    public static class ChronicleBuilder
    {
        public static Chronicle Build(string directory, EgehanSettings settings, string version)
        {
            var rules = EgehanRules.Load();
            var cwd = Path.GetFullPath(directory);
            var probe = new GitRunner(cwd, rules);

            // The project's own configuration lives at the repository root, which is not
            // necessarily the folder that is open.
            var root = Repository.IsGitRepository(probe) ? Repository.Read(probe).Root : cwd;
            var config = settings.Apply(EgehanConfig.Load(root, rules));

            var produced = Pipeline.Produce(new ProduceOptions
            {
                WorkingDirectory = cwd,
                ConfigOverride = config,
                // The engine clamps this to its own ceiling, so a large number can only lower it.
                MaxCommits = settings.MaxCommits,
                Version = version,
            });

            return new Chronicle(
                produced.Report,
                NarrativeDictionary.Load(produced.Report.Config.Language),
                produced.RepositoryRoot,
                produced.Translations);
        }
    }
}
