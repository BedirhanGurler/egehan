using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Egehan.Core;

/// <summary>
/// The handful of places where the modern runtimes and .NET Framework have to be told apart.
/// </summary>
/// <remarks>
/// The engine targets <c>netstandard2.0</c> for exactly one host: Visual Studio, which runs
/// extensions inside <c>devenv.exe</c> on .NET Framework. Everything that differs between the two
/// worlds is gathered here, behind one name each, so the engine itself reads the same on every
/// target and nothing else in it carries an <c>#if</c>.
///
/// "Differs" includes behaviour, not just missing APIs — see <see cref="ConfigureJson"/>, which
/// exists because the two runtimes write the same number differently.
/// </remarks>
internal static class Compat
{
    public static bool IsWindows => RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

    /// <summary>Lower-case hexadecimal SHA-256 of a UTF-8 string.</summary>
    public static string Sha256Hex(string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
#if NETSTANDARD2_0
        using var sha = SHA256.Create();
        var digest = sha.ComputeHash(bytes);
        var text = new StringBuilder(digest.Length * 2);
        foreach (var b in digest) text.Append(b.ToString("x2", CultureInfo.InvariantCulture));
        return text.ToString();
#else
        return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
#endif
    }

    /// <summary>Parses a run of decimal digits out of a longer string.</summary>
    public static int ParseInt(string text, int start, int length)
#if NETSTANDARD2_0
        => int.Parse(text.Substring(start, length), NumberStyles.Integer, CultureInfo.InvariantCulture);
#else
        => int.Parse(text.AsSpan(start, length), CultureInfo.InvariantCulture);
#endif

    /// <summary>Parses a run of hexadecimal digits out of a longer string.</summary>
    public static bool TryParseHex(string text, int start, int length, out int value)
#if NETSTANDARD2_0
        => int.TryParse(text.Substring(start, length), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
#else
        => int.TryParse(text.AsSpan(start, length), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
#endif

    /// <summary>The first <paramref name="length"/> characters with trailing whitespace removed, then a suffix.</summary>
    public static string TruncateWith(string text, int length, string suffix)
#if NETSTANDARD2_0
        => text.Substring(0, length).TrimEnd() + suffix;
#else
        => string.Concat(text.AsSpan(0, length).TrimEnd(), suffix);
#endif

    /// <summary>
    /// Adds one argument to a process invocation, as data rather than as command-line syntax.
    /// </summary>
    /// <remarks>
    /// The modern runtimes take a list. .NET Framework only takes a single string, so the argument
    /// is quoted here by the rules <c>CommandLineToArgvW</c> parses with — the same rules the
    /// runtime applies itself where the list exists. This runs on Windows only, which is the only
    /// place .NET Framework does.
    /// </remarks>
    public static void AddArgument(ProcessStartInfo info, string argument)
    {
#if NETSTANDARD2_0
        var line = new StringBuilder(info.Arguments);
        if (line.Length > 0) line.Append(' ');
        AppendQuoted(line, argument);
        info.Arguments = line.ToString();
#else
        info.ArgumentList.Add(argument);
#endif
    }

#if NETSTANDARD2_0
    private static void AppendQuoted(StringBuilder line, string argument)
    {
        var needsQuotes = argument.Length == 0;
        foreach (var c in argument)
        {
            if (char.IsWhiteSpace(c) || c == '"')
            {
                needsQuotes = true;
                break;
            }
        }

        if (!needsQuotes)
        {
            line.Append(argument);
            return;
        }

        line.Append('"');
        var index = 0;
        while (index < argument.Length)
        {
            var c = argument[index++];
            if (c == '\\')
            {
                var backslashes = 1;
                while (index < argument.Length && argument[index] == '\\')
                {
                    index++;
                    backslashes++;
                }

                if (index == argument.Length)
                {
                    // Backslashes before the closing quote must be doubled, or they escape it.
                    line.Append('\\', backslashes * 2);
                }
                else if (argument[index] == '"')
                {
                    line.Append('\\', backslashes * 2 + 1);
                    line.Append('"');
                    index++;
                }
                else
                {
                    line.Append('\\', backslashes);
                }
            }
            else if (c == '"')
            {
                line.Append('\\');
                line.Append('"');
            }
            else
            {
                line.Append(c);
            }
        }
        line.Append('"');
    }
#endif

    /// <summary>Marks a file executable where that means something.</summary>
    public static void MakeExecutable(string path)
    {
#if !NETSTANDARD2_0
        // Windows has no execute bit, and git for Windows runs hooks regardless. Asked of
        // OperatingSystem directly, because that is the guard the platform analyser understands.
        if (OperatingSystem.IsWindows()) return;

        try
        {
            var mode = File.GetUnixFileMode(path);
            File.SetUnixFileMode(
                path,
                mode | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            // ignored on purpose
        }
#else
        // .NET Framework only runs on Windows, where there is no execute bit to set.
        _ = path;
#endif
    }

    /// <summary>
    /// Makes a serialiser write numbers the way every other target does.
    /// </summary>
    /// <remarks>
    /// On the modern runtimes System.Text.Json writes a <c>double</c> as its shortest round-trip
    /// form: <c>0.72</c>. On .NET Framework it writes seventeen significant digits:
    /// <c>0.71999999999999997</c>. Both parse to the same number, and a chronicle written from
    /// Visual Studio would still differ byte for byte from one the CLI wrote — a diff on every
    /// commit, in a file whose whole promise is that it only changes when the history does.
    /// </remarks>
    public static JsonSerializerOptions ConfigureJson(JsonSerializerOptions options)
    {
#if NETSTANDARD2_0
        options.Converters.Add(new ShortestDoubleConverter());
#endif
        return options;
    }

#if NETSTANDARD2_0
    private sealed class ShortestDoubleConverter : JsonConverter<double>
    {
        public override double Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            => reader.GetDouble();

        public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                throw new JsonException("A report cannot carry a number that is not finite.");
            }

            // An integral double is written as an integer everywhere: 2, never 2.0.
            if (value == Math.Floor(value) && Math.Abs(value) < 1e15)
            {
                writer.WriteRawValue(((long)value).ToString(CultureInfo.InvariantCulture), skipInputValidation: true);
                return;
            }

            writer.WriteRawValue(Shortest(value), skipInputValidation: true);
        }

        /// <summary>The fewest significant digits that still parse back to exactly this value.</summary>
        private static string Shortest(double value)
        {
            foreach (var format in new[] { "G15", "G16" })
            {
                var candidate = value.ToString(format, CultureInfo.InvariantCulture);
                if (double.Parse(candidate, NumberStyles.Float, CultureInfo.InvariantCulture) == value) return candidate;
            }
            return value.ToString("G17", CultureInfo.InvariantCulture);
        }
    }
#endif
}

#if NETSTANDARD2_0
/// <summary>
/// The overloads the engine uses that .NET Standard 2.0 lacks, with the modern signatures.
/// </summary>
/// <remarks>
/// Extension methods are only consulted when no instance method applies, so on the modern targets
/// — where this file compiles to nothing — the real methods are called, and here these stand in
/// for them without a single call site changing.
/// </remarks>
internal static class Net20Extensions
{
    public static string Replace(this string text, string oldValue, string newValue, StringComparison comparison)
    {
        if (comparison != StringComparison.Ordinal)
        {
            throw new NotSupportedException("Only ordinal replacement is polyfilled.");
        }
        return text.Replace(oldValue, newValue);
    }

    public static bool Contains(this string text, string value, StringComparison comparison)
        => text.IndexOf(value, comparison) >= 0;

    public static bool Contains(this string text, char value, StringComparison comparison)
        => text.IndexOf(value.ToString(), comparison) >= 0;

    public static bool StartsWith(this string text, char value) => text.Length > 0 && text[0] == value;

    public static bool EndsWith(this string text, char value) => text.Length > 0 && text[text.Length - 1] == value;

    public static string[] Split(this string text, char separator, StringSplitOptions options)
        => text.Split(new[] { separator }, options);

    public static string[] Split(this string text, string separator, StringSplitOptions options = StringSplitOptions.None)
        => text.Split(new[] { separator }, options);

    public static TValue? GetValueOrDefault<TKey, TValue>(this Dictionary<TKey, TValue> dictionary, TKey key)
        where TKey : notnull
        => dictionary.TryGetValue(key, out var value) ? value : default;

    public static IEnumerable<TResult> Select<TResult>(
        this System.Text.RegularExpressions.MatchCollection matches,
        Func<System.Text.RegularExpressions.Match, TResult> selector)
        => matches.Cast<System.Text.RegularExpressions.Match>().Select(selector);
}
#endif
