using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Egehan.Core.Config;
using Egehan.Core.Model;
using Egehan.Core.Spec;
using Egehan.VisualStudio.Core;
using Xunit;

namespace Egehan.Core.Tests;

/// <summary>
/// The Visual Studio extension, as far as it can be tested without Visual Studio.
/// </summary>
/// <remarks>
/// The extension cannot be run here — or on any machine that is not Windows with Visual Studio
/// installed. What can be run is everything it decides: what the status bar says, which
/// milestones are worth a notification, how the page is locked down before it is shown. Those
/// live in <c>extensions/visual-studio/Core</c>, free of the IDE, and are held to the same
/// behaviour as their VS Code counterparts.
/// </remarks>
public sealed class VisualStudioExtensionTests
{
    private static string ExtensionDirectory()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            var candidate = Path.Combine(current.FullName, "extensions", "visual-studio");
            if (Directory.Exists(candidate)) return candidate;
            current = current.Parent;
        }
        throw new InvalidOperationException("Could not find extensions/visual-studio above " + AppContext.BaseDirectory);
    }

    private static EgehanReport Report(string language = "tr")
        => FixtureReports.Build(
            Fixtures.Read(Path.Combine(Fixtures.Directory(), "01-frontend-saas", "input.json")).AsObject(),
            language,
            "poetic");

    /* ---------------------------------------------------------------- settings */

    [Fact]
    public void Auto_leaves_the_projects_language_and_tone_alone()
    {
        var project = EgehanConfig.Default(EgehanRules.Load()) with { Language = "tr", Tone = "humorous" };

        var applied = new EgehanSettings().Apply(project);

        Assert.Equal("tr", applied.Language);
        Assert.Equal("humorous", applied.Tone);
    }

    [Fact]
    public void An_explicit_setting_overrides_only_what_it_names()
    {
        var project = EgehanConfig.Default(EgehanRules.Load()) with { Language = "tr", Tone = "humorous", ProjectName = "demo" };

        var applied = new EgehanSettings { Language = "en" }.Apply(project);

        Assert.Equal("en", applied.Language);
        Assert.Equal("humorous", applied.Tone);
        Assert.Equal("demo", applied.ProjectName);
        Assert.Equal(project.RedactEmails, applied.RedactEmails);
    }

    /* -------------------------------------------------------------- status bar */

    [Theory]
    [InlineData("tr")]
    [InlineData("en")]
    public void The_status_bar_speaks_the_chronicles_language(string language)
    {
        var report = Report(language);
        var dictionary = NarrativeDictionary.Load(language);

        var text = StatusText.Text(report, dictionary);

        Assert.Contains(report.Range.Days.ToString(System.Globalization.CultureInfo.InvariantCulture), text, StringComparison.Ordinal);
        Assert.Contains(report.Totals.Commits.ToString(System.Globalization.CultureInfo.InvariantCulture), text, StringComparison.Ordinal);
        Assert.DoesNotContain("{", text, StringComparison.Ordinal);
        Assert.Contains(language == "tr" ? "Gün" : "Day", text, StringComparison.Ordinal);
    }

    [Fact]
    public void The_tooltip_names_the_project_and_its_pulse()
    {
        var report = Report();
        var tooltip = StatusText.Tooltip(report, NarrativeDictionary.Load("tr"));

        Assert.StartsWith(report.Project.Name, tooltip, StringComparison.Ordinal);
        Assert.Contains(report.Pulse.ChronotypeLabel, tooltip, StringComparison.Ordinal);
        Assert.Contains(":00", tooltip, StringComparison.Ordinal);
    }

    [Fact]
    public void An_unknown_placeholder_is_left_visible_rather_than_swallowed()
    {
        var filled = StatusText.Fill("{days} · {nope}", new Dictionary<string, string> { ["days"] = "3" });
        Assert.Equal("3 · {nope}", filled);
    }

    /* -------------------------------------------------------------- milestones */

    [Fact]
    public void The_first_run_records_history_and_announces_nothing()
    {
        var report = Report();
        Assert.NotEmpty(report.Milestones);

        var diff = Milestones.Compare(report, previouslySeen: null);

        Assert.True(diff.Seeded);
        Assert.Empty(diff.Announce);
        Assert.Equal(report.Milestones.Count, diff.Seen.Count);
    }

    [Fact]
    public void Only_a_new_milestone_is_announced()
    {
        var report = Report();
        var allButLast = report.Milestones.Take(report.Milestones.Count - 1).Select(Milestones.Key).ToList();

        var diff = Milestones.Compare(report, allButLast);

        Assert.False(diff.Seeded);
        Assert.Equal(report.Milestones[report.Milestones.Count - 1].Narrative, Assert.Single(diff.Announce).Narrative);
        Assert.Equal(report.Milestones.Count, diff.Seen.Count);
    }

    [Fact]
    public void A_rewritten_history_does_not_replay_the_story()
    {
        var report = Report();
        var seen = report.Milestones.Select(Milestones.Key).ToList();

        // A rebase gives every commit a new sha and leaves the dates alone.
        var rebased = report with
        {
            Milestones = report.Milestones.Select(milestone => milestone with { Sha = new string('f', 40) }).ToList(),
        };

        Assert.Empty(Milestones.Compare(rebased, seen).Announce);
    }

    [Fact]
    public void Several_milestones_become_one_notification()
    {
        var report = Report();
        Assert.True(report.Milestones.Count >= 2, "the fixture is expected to carry several milestones");

        var text = Milestones.Celebration(report.Milestones, "Kutlama!");

        Assert.NotNull(text);
        Assert.StartsWith("Kutlama! ", text, StringComparison.Ordinal);
        Assert.Contains(report.Milestones[report.Milestones.Count - 1].Narrative, text, StringComparison.Ordinal);
        Assert.EndsWith($"(+{report.Milestones.Count - 1})", text, StringComparison.Ordinal);
        Assert.Null(Milestones.Celebration([], "Kutlama!"));
    }

    [Fact]
    public void The_store_remembers_per_repository_and_survives_a_damaged_file()
    {
        var path = Path.Combine(Path.GetTempPath(), "egehan-vs-" + Guid.NewGuid().ToString("N"), "milestones.json");
        try
        {
            var store = new MilestoneStore(path);
            Assert.Null(store.Read(@"C:\src\one"));

            store.Write(@"C:\src\one", ["a", "b"]);
            store.Write(@"C:\src\two", ["c"]);

            // Read back through a new instance, and through the other spelling of the same path.
            var reopened = new MilestoneStore(path);
            Assert.Equal(new[] { "a", "b" }, reopened.Read("c:/src/one/"));
            Assert.Equal(new[] { "c" }, reopened.Read(@"C:\src\two"));

            File.WriteAllText(path, "{ this is not json");
            Assert.Null(new MilestoneStore(path).Read(@"C:\src\one"));
        }
        finally
        {
            var directory = Path.GetDirectoryName(path)!;
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    /* ----------------------------------------------------------------- webview */

    private const string Nonce = "0123456789abcdef0123456789abcdef";

    private static string Page()
        => Render.HtmlRenderer.Render(Report(), NarrativeDictionary.Load("tr"), EgehanRules.Load());

    [Fact]
    public void The_page_is_served_under_a_policy_that_forbids_the_network()
    {
        var hardened = WebViewHtml.Harden(Page(), Nonce);

        Assert.Contains("default-src 'none'", hardened, StringComparison.Ordinal);
        Assert.Contains("connect-src 'none'", hardened, StringComparison.Ordinal);
        Assert.Contains($"script-src 'nonce-{Nonce}'", hardened, StringComparison.Ordinal);
        Assert.DoesNotContain("unsafe-inline", hardened, StringComparison.Ordinal);
        Assert.DoesNotContain("unsafe-eval", hardened, StringComparison.Ordinal);
    }

    [Fact]
    public void Every_script_and_style_element_carries_the_nonce()
    {
        var hardened = WebViewHtml.Harden(Page(), Nonce);

        foreach (Match tag in Regex.Matches(hardened, @"<(script|style)\b[^>]*>"))
        {
            Assert.Contains($"nonce=\"{Nonce}\"", tag.Value, StringComparison.Ordinal);
        }
        var scripts = hardened.Split(new[] { "<script" }, StringSplitOptions.None).Length - 1;
        Assert.True(scripts >= 4, "the data blocks and the renderer should all be there");
    }

    [Fact]
    public void The_page_has_no_inline_style_attribute_for_the_policy_to_block()
    {
        // style-src with a nonce blocks style="" attributes in markup; one of those would render
        // as a broken page inside the IDE and a perfectly good one on disk.
        var markup = Regex.Replace(Page(), @"<script\b[\s\S]*?</script>", "");
        Assert.DoesNotMatch(new Regex(@"<[a-z][^>]*\sstyle="), markup);
    }

    [Fact]
    public void Inside_the_ide_the_page_follows_the_ides_theme()
    {
        var report = Report() with { Config = Report().Config with { Theme = "dark" } };
        var page = Render.HtmlRenderer.Render(report, NarrativeDictionary.Load("tr"), EgehanRules.Load());
        Assert.Contains("data-theme=\"dark\"", page, StringComparison.Ordinal);

        var hardened = WebViewHtml.Harden(page, Nonce);

        Assert.Contains("<html lang=\"tr\" data-theme=\"auto\">", hardened, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("short")]
    [InlineData("has\"quote0123456789abcdef")]
    [InlineData("has space 0123456789abcdef")]
    public void A_nonce_that_could_break_out_of_the_attribute_is_refused(string nonce)
        => Assert.Throws<ArgumentException>(() => WebViewHtml.Harden(Page(), nonce));

    [Fact]
    public void Something_that_is_not_a_chronicle_is_refused()
        => Assert.Throws<ArgumentException>(() => WebViewHtml.Harden("<html><body>hello</body></html>", Nonce));

    /* ---------------------------------------------------------------- manifest */

    [Fact]
    public void The_command_table_and_the_code_agree_on_every_identifier()
    {
        var directory = ExtensionDirectory();
        var code = File.ReadAllText(Path.Combine(directory, "Ids.cs"));
        var table = XDocument.Load(Path.Combine(directory, "EgehanCommands.vsct"));
        XNamespace ns = "http://schemas.microsoft.com/VisualStudio/2005-10-18/CommandTable";

        string Guid(string name)
            => table.Descendants(ns + "GuidSymbol").Single(symbol => (string)symbol.Attribute("name")! == name)
                .Attribute("value")!.Value.Trim('{', '}');

        Assert.Contains($"PackageString = \"{Guid("guidEgehanPackage")}\"", code, StringComparison.Ordinal);
        Assert.Contains($"CommandSetString = \"{Guid("guidEgehanCmdSet")}\"", code, StringComparison.Ordinal);

        var symbols = table.Descendants(ns + "IDSymbol")
            .ToDictionary(symbol => (string)symbol.Attribute("name")!, symbol => (string)symbol.Attribute("value")!);

        var buttons = table.Descendants(ns + "Button").Select(button => (string)button.Attribute("id")!).ToList();
        Assert.Equal(9, buttons.Count);

        foreach (var button in buttons)
        {
            // A button the code never registers is a menu item that does nothing when clicked.
            Assert.True(symbols.ContainsKey(button), $"{button} has no IDSymbol");
            Assert.Matches(new Regex($@"public const int {button} = {symbols[button]};"), code);
        }

        var package = File.ReadAllText(Path.Combine(directory, "EgehanPackage.cs"));
        foreach (var button in buttons)
        {
            Assert.Contains($"Ids.{button}", package, StringComparison.Ordinal);
        }

        // Every Parent must point at something this table (or the shell) declares.
        foreach (var parent in table.Descendants(ns + "Parent").Where(parent => (string)parent.Attribute("guid")! == "guidEgehanCmdSet"))
        {
            Assert.True(symbols.ContainsKey((string)parent.Attribute("id")!), $"Parent {(string)parent.Attribute("id")!} is not declared");
        }
    }

    [Fact]
    public void The_manifest_and_the_code_carry_the_same_version()
    {
        var directory = ExtensionDirectory();
        XNamespace ns = "http://schemas.microsoft.com/developer/vsx-schema/2011";

        var manifest = XDocument.Load(Path.Combine(directory, "source.extension.vsixmanifest"));
        var version = manifest.Descendants(ns + "Identity").Single().Attribute("Version")!.Value;

        var code = File.ReadAllText(Path.Combine(directory, "Ids.cs"));
        Assert.Contains($"public const string Version = \"{version}\";", code, StringComparison.Ordinal);

        // And both agree with the version every other artifact ships under.
        var props = File.ReadAllText(Path.Combine(directory, "..", "..", "packages", "dotnet-tool", "Directory.Build.props"));
        Assert.Contains($"<Version>{version}</Version>", props, StringComparison.Ordinal);
    }

    [Fact]
    public void The_manifest_names_the_publisher_exactly_as_the_marketplace_does()
    {
        // The Marketplace refuses an upload whose author differs from the publisher's display
        // name by a single character — and "Gurler" for "Gürler" is exactly the difference an
        // ASCII habit produces.
        XNamespace ns = "http://schemas.microsoft.com/developer/vsx-schema/2011";
        var manifest = XDocument.Load(Path.Combine(ExtensionDirectory(), "source.extension.vsixmanifest"));

        Assert.Equal("Bedirhan Gürler", manifest.Descendants(ns + "Identity").Single().Attribute("Publisher")!.Value);
    }

    [Fact]
    public void The_manifest_ships_the_files_it_points_at()
    {
        var directory = ExtensionDirectory();
        XNamespace ns = "http://schemas.microsoft.com/developer/vsx-schema/2011";
        var metadata = XDocument.Load(Path.Combine(directory, "source.extension.vsixmanifest")).Descendants(ns + "Metadata").Single();

        foreach (var element in new[] { "License", "Icon", "PreviewImage" })
        {
            var relative = metadata.Element(ns + element)!.Value.Replace('\\', Path.DirectorySeparatorChar);
            Assert.True(File.Exists(Path.Combine(directory, relative)), $"{element} points at {relative}, which does not exist");
        }
    }
}
