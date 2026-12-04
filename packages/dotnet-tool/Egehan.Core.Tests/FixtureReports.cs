using System.Text.Json.Nodes;
using Egehan.Core.Engine;
using Egehan.Core.Model;

namespace Egehan.Core.Tests;

/// <summary>
/// Rebuilds the report the fixture generator produced, with its fixed generator values.
/// </summary>
/// <remarks>
/// Its own file because two test projects compile it: the main suite, and the one that runs the
/// engine the way Visual Studio loads it. Both must build the report from the fixture in exactly
/// the same way, or a difference between them would say nothing about the engine.
/// </remarks>
internal static class FixtureReports
{
    private const string GeneratedAt = "2026-01-01T00:00:00+00:00";
    private const string Version = "0.0.0-fixture";

    public static EgehanReport Build(JsonObject input, string language, string tone)
    {
        var project = input["project"]!.AsObject();
        var config = input["config"]!.AsObject();

        var commits = input["commits"]!.AsArray()
            .Select(node =>
            {
                var commit = node!.AsObject();
                return new NormalizedCommit
                {
                    Sha = commit["sha"]!.GetValue<string>(),
                    Parents = commit["parents"]!.AsArray().Select(item => item!.GetValue<string>()).ToList(),
                    AuthorName = commit["authorName"]!.GetValue<string>(),
                    AuthorEmail = commit["authorEmail"]!.GetValue<string>(),
                    AuthoredAt = commit["authoredAt"]!.GetValue<string>(),
                    CommittedAt = commit["committedAt"]!.GetValue<string>(),
                    Subject = commit["subject"]!.GetValue<string>(),
                    Body = commit["body"]?.GetValue<string>() ?? "",
                    Tags = commit["tags"]?.AsArray().Select(item => item!.GetValue<string>()).ToList() ?? [],
                    Files = commit["files"]!.AsArray()
                        .Select(item => new ChangedFile(
                            item!["path"]!.GetValue<string>(),
                            item["insertions"]!.GetValue<int>(),
                            item["deletions"]!.GetValue<int>()))
                        .ToList(),
                };
            })
            .ToList();

        return ReportBuilder.Build(new BuildReportInput
        {
            Commits = commits,
            Project = new ProjectInfo
            {
                Name = project["name"]!.GetValue<string>(),
                Dedication = null,
                DetectedTypes = project["detectedTypes"]!.AsArray().Select(item => item!.GetValue<string>()).ToList(),
                Flavor = project["flavor"]!.GetValue<string>(),
                DefaultBranch = project["defaultBranch"]?.GetValue<string>(),
                RemoteHost = project["remoteHost"]?.GetValue<string>(),
            },
            Config = new ReportConfig
            {
                Language = language,
                Tone = tone,
                RedactEmails = config["redactEmails"]!.GetValue<bool>(),
                AnonymizeAuthors = config["anonymizeAuthors"]!.GetValue<bool>(),
                IncludeMergeCommits = config["includeMergeCommits"]?.GetValue<bool>() ?? false,
                Theme = config["theme"]?.GetValue<string>() ?? "auto",
            },
            Since = null,
            Until = null,
            Truncated = false,
            GeneratorVersion = Version,
            GeneratedAt = GeneratedAt,
        });
    }
}
