using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Egehan.Core.Model;
using Egehan.Core.Spec;

namespace Egehan.VisualStudio.Core
{
    /// <summary>
    /// The status bar entry: the project's age and size, in the language the chronicle is written in.
    /// </summary>
    /// <remarks>
    /// The text comes from the dictionary rather than from this file, so a new language gets a
    /// translated status bar with no code change — the same property the CLI and the VS Code
    /// extension have. The two extensions print the same words for the same repository.
    /// </remarks>
    public static class StatusText
    {
        private static readonly Regex Placeholder = new Regex(@"\{([A-Za-z][A-Za-z0-9]*)\}", RegexOptions.CultureInvariant);

        public static string Fill(string template, IReadOnlyDictionary<string, string> values)
            => Placeholder.Replace(
                template ?? "",
                match => values.TryGetValue(match.Groups[1].Value, out var value) ? value : match.Value);

        public static string Text(EgehanReport report, NarrativeDictionary dictionary)
            => Fill(dictionary.UiString("statusBar"), new Dictionary<string, string>
            {
                ["days"] = report.Range.Days.ToString(CultureInfo.InvariantCulture),
                ["commits"] = report.Totals.Commits.ToString(CultureInfo.InvariantCulture),
            }).Trim();

        public static string Tooltip(EgehanReport report, NarrativeDictionary dictionary)
        {
            string Label(string key, string fallback)
            {
                var label = dictionary.Label(key);
                return label.Length > 0 ? label : fallback;
            }

            var percent = (int)Math.Round(report.Pulse.CreationRatio * 100, MidpointRounding.AwayFromZero);
            var open = dictionary.UiString("openChronicle");

            return string.Join("\n", new[]
            {
                report.Project.Name,
                "",
                Label("chronotype", "Chronotype") + ": " + report.Pulse.ChronotypeLabel,
                Label("busiestHour", "Busiest hour") + ": "
                    + report.Pulse.BusiestHour.ToString("00", CultureInfo.InvariantCulture) + ":00",
                Label("creationRatio", "New code") + ": %" + percent.ToString(CultureInfo.InvariantCulture),
                Label("longestStreak", "Longest streak") + ": "
                    + report.Pulse.LongestStreak.Days.ToString(CultureInfo.InvariantCulture),
                "",
                open.Length > 0 ? open : "Open the timeline",
            });
        }
    }
}
