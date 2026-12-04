using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Egehan.Core.Git;
using Egehan.Core.Render;
using Egehan.Core.Spec;
using Xunit;

namespace Egehan.Core.Tests;

/// <summary>
/// The netstandard2.0 engine — the one Visual Studio loads — against the Node engine's output.
/// </summary>
/// <remarks>
/// The same claims the main suite makes, made again for the build that runs inside devenv.exe.
/// A chronicle written from Visual Studio has to be the file the CLI and the git hook write; if it
/// were merely equivalent, a team using both would watch it change on every commit.
/// </remarks>
public sealed class FrameworkConformanceTests
{
    private static readonly HashSet<string> Ignored = new(StringComparer.Ordinal)
    {
        ".generator.platform",
        ".generator.generatedAt",
    };

    private static string RepositoryRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "docs", "example-chronicle.md"))) return current.FullName;
            current = current.Parent;
        }
        throw new InvalidOperationException("Could not find the repository root above " + AppContext.BaseDirectory);
    }

    private static JsonObject Input()
        => Fixtures.Read(Path.Combine(Fixtures.Directory(), "01-frontend-saas", "input.json")).AsObject();

    [Fact]
    public void This_really_is_the_netstandard_build_of_the_engine()
    {
        // If the project reference ever stopped forcing the asset, every test below would pass
        // against the modern build and prove nothing about Visual Studio.
        var attribute = typeof(EgehanRules).Assembly
            .GetCustomAttributes(typeof(System.Runtime.Versioning.TargetFrameworkAttribute), false)
            .Cast<System.Runtime.Versioning.TargetFrameworkAttribute>()
            .Single();

        Assert.Equal(".NETStandard,Version=v2.0", attribute.FrameworkName);
    }

    [Theory]
    [InlineData("tr", "poetic")]
    [InlineData("tr", "minimalist")]
    [InlineData("tr", "humorous")]
    [InlineData("en", "poetic")]
    [InlineData("en", "minimalist")]
    [InlineData("en", "humorous")]
    public void Reproduces_the_report_the_node_engine_produced(string language, string tone)
    {
        var expectedPath = Path.Combine(
            Fixtures.Directory(), "01-frontend-saas", $"expected.{language}.{tone}.json");

        var report = FixtureReports.Build(Input(), language, tone);
        var actual = JsonNode.Parse(JsonSerializer.Serialize(report, Fixtures.WriteOptions))!;

        var difference = Fixtures.FirstDifference(Fixtures.Read(expectedPath), actual, Ignored);
        Assert.True(difference is null, $"({language}/{tone}) diverges from the Node engine at {difference}");
    }

    [Fact]
    public void The_markdown_matches_the_node_engine_byte_for_byte()
    {
        var expected = File.ReadAllText(Path.Combine(RepositoryRoot(), "docs", "example-chronicle.md"));
        var actual = MarkdownRenderer.Render(
            FixtureReports.Build(Input(), "tr", "poetic"), NarrativeDictionary.Load("tr"), EgehanRules.Load());

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void The_page_matches_the_node_engine_byte_for_byte()
    {
        var expected = File.ReadAllText(
            Path.Combine(Fixtures.Directory(), "01-frontend-saas", "expected.tr.poetic.html"));

        var english = new ChronicleTranslation(
            FixtureReports.Build(Input(), "en", "poetic"), NarrativeDictionary.Load("en"));

        var actual = HtmlRenderer.Render(
            FixtureReports.Build(Input(), "tr", "poetic"),
            NarrativeDictionary.Load("tr"),
            EgehanRules.Load(),
            [english]);

        // The one value the engines are supposed to disagree about — asserted to have been there.
        var normalized = actual.Replace("\"platform\":\"dotnet\"", "\"platform\":\"node\"");
        Assert.NotEqual(actual, normalized);

        if (expected == normalized) return;

        var expectedLines = expected.Split('\n');
        var actualLines = normalized.Split('\n');
        var first = Enumerable.Range(0, Math.Max(expectedLines.Length, actualLines.Length))
            .First(index =>
                index >= expectedLines.Length
                || index >= actualLines.Length
                || expectedLines[index] != actualLines[index]);

        var node = first < expectedLines.Length ? expectedLines[first] : "<end of file>";
        var dotnet = first < actualLines.Length ? actualLines[first] : "<end of file>";
        var column = 0;
        while (column < Math.Min(node.Length, dotnet.Length) && node[column] == dotnet[column]) column += 1;

        Assert.Fail(
            $"The page differs from the Node engine's, first at line {first + 1}, column {column + 1}:\n"
            + $"  node  : …{Excerpt(node, column)}\n"
            + $"  dotnet: …{Excerpt(dotnet, column)}");
    }

    private static string Excerpt(string line, int around)
    {
        var start = Math.Max(0, around - 40);
        var length = Math.Min(120, line.Length - start);
        return length <= 0 ? "" : line.Substring(start, length);
    }

    [Fact]
    public void Numbers_are_written_in_their_shortest_form()
    {
        // .NET Framework's serialiser writes seventeen digits where the modern one writes the
        // shortest that round-trips. The engine corrects for that; this is the proof it does.
        var directory = Path.Combine(Path.GetTempPath(), "egehan-fx-" + Guid.NewGuid().ToString("N"));
        try
        {
            var report = FixtureReports.Build(Input(), "tr", "poetic");
            var written = Artifacts.Write(report, NarrativeDictionary.Load("tr"), EgehanRules.Load(), directory, "json");
            var json = File.ReadAllText(written.Single());

            Assert.DoesNotMatch(new Regex(@"\d\.\d{15,}"), json);

            var ratio = report.Pulse.CreationRatio;
            var token = Regex.Match(json, "\"creationRatio\": ([0-9.eE+-]+)").Groups[1].Value;
            Assert.Equal(ratio, double.Parse(token, System.Globalization.CultureInfo.InvariantCulture));
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }
}

/// <summary>
/// The engine reading a real repository through a real git, on this runtime.
/// </summary>
/// <remarks>
/// Two things only show up here. .NET Framework has no argument list for a child process, so the
/// engine quotes a command line itself — and a quoting bug would mean a tag or a search term with
/// a space in it being read as two arguments. And git's output is decoded as UTF-8 explicitly,
/// because on Windows the console code page would otherwise turn "ş" into mojibake in the one
/// language this project was written for first.
/// </remarks>
public sealed class FrameworkGitTests : IDisposable
{
    private const string Subject = "feat: şifre sıfırlama akışı — \"tırnaklı\" başlık";

    private readonly string _root;

    public FrameworkGitTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "egehan-fx-git-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);

        Git("init -b main");
        Git("config user.name Ada");
        Git("config user.email ada@example.com");
        Git("config commit.gpgsign false");

        File.WriteAllText(Path.Combine(_root, "a.txt"), "bir\n");
        // The message goes through a file, so this test's own quoting is not what is being tested.
        File.WriteAllText(Path.Combine(_root, "message.txt"), Subject + "\n", new UTF8Encoding(false));
        Git("add a.txt");
        Git("commit -F message.txt");
    }

    public void Dispose()
    {
        try
        {
            // git marks its object files read-only, which Directory.Delete refuses on Windows.
            foreach (var file in Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }
            Directory.Delete(_root, recursive: true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // A leftover temp directory is not worth failing a test run over.
        }
    }

    private void Git(string arguments)
    {
        var info = new ProcessStartInfo("git", arguments)
        {
            WorkingDirectory = _root,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        using var process = Process.Start(info)!;
        var stderr = process.StandardError.ReadToEndAsync();
        process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, $"git {arguments} failed: {stderr.Result}");
    }

    [Fact]
    public void A_turkish_subject_survives_the_trip_through_git()
    {
        var produced = Pipeline.Produce(new ProduceOptions { WorkingDirectory = _root, Version = "0.0.0-test" });

        var entry = Assert.Single(produced.Report.Entries);
        Assert.Equal(Subject, entry.Subject);
    }

    [Theory]
    [InlineData("şifre sıfırlama")]
    [InlineData("\"tırnaklı\"")]
    [InlineData("akışı — \"tırnaklı\" başlık")]
    public void An_argument_with_spaces_or_quotes_arrives_as_one_argument(string needle)
    {
        var git = new GitRunner(_root, EgehanRules.Load());

        var found = git.Run("log", "-1", "--format=%s", "--fixed-strings", "--grep=" + needle).Trim();

        Assert.Equal(Subject, found);
    }

    [Fact]
    public void An_argument_ending_in_a_backslash_does_not_swallow_the_next_one()
    {
        var git = new GitRunner(_root, EgehanRules.Load());

        // A trailing backslash before the closing quote is the classic way to get this wrong:
        // unescaped, it escapes the quote and glues the following argument onto this one.
        var found = git.Run("log", "-1", "--format=%s", "--fixed-strings", "--grep=yok böyle bir şey\\", "--invert-grep").Trim();

        Assert.Equal(Subject, found);
    }

    [Fact]
    public void The_timeline_carries_the_other_language()
    {
        var produced = Pipeline.Produce(new ProduceOptions { WorkingDirectory = _root, Version = "0.0.0-test" });

        var html = HtmlRenderer.Render(
            produced.Report,
            NarrativeDictionary.Load(produced.Report.Config.Language),
            EgehanRules.Load(),
            produced.Translations());

        Assert.Contains("\"tr\":{\"strings\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("__EGEHAN_", html, StringComparison.Ordinal);
    }
}
