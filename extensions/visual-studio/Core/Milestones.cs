using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Egehan.Core.Model;

namespace Egehan.VisualStudio.Core
{
    /// <summary>
    /// Deciding which milestones are worth interrupting somebody for.
    /// </summary>
    /// <remarks>
    /// The rule that matters is the first-run one. A repository with four years of history has
    /// dozens of milestones, and announcing all of them the moment the extension is installed
    /// would be the single most annoying thing it could do. The first run records what already
    /// happened and says nothing; from then on, only genuinely new milestones are announced.
    /// </remarks>
    public static class Milestones
    {
        /// <summary>
        /// Identity of a milestone, stable across regenerations and across rewritten history.
        /// </summary>
        /// <remarks>
        /// Deliberately not the commit sha. A rebase, an amend or a squash gives every commit a
        /// new sha while the project's story is unchanged — keyed on the sha, the extension would
        /// announce the whole history again the first time somebody rebased a branch. Author
        /// dates survive a rebase, so kind, value and date identify the moment, not the object.
        /// </remarks>
        public static string Key(Milestone milestone)
            => string.Join("|", milestone.Kind, Convert.ToString(milestone.Value, CultureInfo.InvariantCulture) ?? "", milestone.At);

        public sealed class Diff
        {
            public Diff(IReadOnlyList<Milestone> announce, IReadOnlyList<string> seen, bool seeded)
            {
                Announce = announce;
                Seen = seen;
                Seeded = seeded;
            }

            /// <summary>Milestones to announce now. Empty on the first run, by design.</summary>
            public IReadOnlyList<Milestone> Announce { get; }

            /// <summary>The full set to remember, whether announced or not.</summary>
            public IReadOnlyList<string> Seen { get; }

            public bool Seeded { get; }
        }

        public static Diff Compare(EgehanReport report, IReadOnlyCollection<string>? previouslySeen)
        {
            var keys = report.Milestones.Select(Key).ToList();

            if (previouslySeen is null) return new Diff(Array.Empty<Milestone>(), keys, seeded: true);

            var known = new HashSet<string>(previouslySeen, StringComparer.Ordinal);
            var announce = report.Milestones.Where(milestone => !known.Contains(Key(milestone))).ToList();

            return new Diff(announce, previouslySeen.Concat(keys).Distinct(StringComparer.Ordinal).ToList(), seeded: false);
        }

        /// <summary>
        /// One notification, however many milestones arrived.
        /// </summary>
        /// <remarks>
        /// A single commit can cross a commit-count threshold, land a release tag and be an
        /// architectural leap all at once. Three notifications for one commit is three times the
        /// interruption and no extra information, so the newest speaks and the rest are counted.
        /// </remarks>
        public static string? Celebration(IReadOnlyList<Milestone> announce, string title)
        {
            if (announce.Count == 0) return null;

            var latest = announce[announce.Count - 1];
            var others = announce.Count - 1;
            var detail = others == 0
                ? latest.Narrative
                : latest.Narrative + " (+" + others.ToString(CultureInfo.InvariantCulture) + ")";

            return (title + " " + detail).Trim();
        }
    }

    /// <summary>
    /// Remembers which milestones each repository has already been told about.
    /// </summary>
    /// <remarks>
    /// One small JSON file per user, keyed by repository root. A store that cannot be read is
    /// treated as empty — which means the next run re-seeds silently rather than announcing — and
    /// one that cannot be written is ignored: forgetting is annoying, crashing an editor over a
    /// notification is not acceptable.
    /// </remarks>
    public sealed class MilestoneStore
    {
        private readonly string _path;

        public MilestoneStore(string path) => _path = path;

        public IReadOnlyCollection<string>? Read(string repositoryRoot)
        {
            var all = Load();
            return all.TryGetValue(Normalize(repositoryRoot), out var seen) ? seen : null;
        }

        public void Write(string repositoryRoot, IEnumerable<string> seen)
        {
            var all = Load();
            all[Normalize(repositoryRoot)] = seen.ToList();

            try
            {
                var directory = Path.GetDirectoryName(_path);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                File.WriteAllText(_path, JsonSerializer.Serialize(all));
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                // ignored on purpose
            }
        }

        private Dictionary<string, List<string>> Load()
        {
            try
            {
                if (File.Exists(_path))
                {
                    var parsed = JsonSerializer.Deserialize<Dictionary<string, List<string>>>(File.ReadAllText(_path));
                    if (parsed != null) return new Dictionary<string, List<string>>(parsed, StringComparer.OrdinalIgnoreCase);
                }
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is JsonException)
            {
                // fall through to empty
            }

            return new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        }

        private static string Normalize(string root)
            => root.Replace('\\', '/').TrimEnd('/');
    }
}
