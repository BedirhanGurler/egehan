using System;
using System.Text.RegularExpressions;

namespace Egehan.VisualStudio.Core
{
    /// <summary>
    /// Preparing the generated chronicle for a browser control inside the IDE.
    /// </summary>
    /// <remarks>
    /// The file the CLI writes is meant to be opened from disk, where it is just a page. Inside
    /// Visual Studio it runs next to the user's source code, so it is served under a
    /// Content-Security-Policy that permits exactly what the page needs and nothing else: no
    /// network of any kind, and scripts and styles only from the nonce issued for this view.
    ///
    /// This is belt and braces rather than a fix for a known hole — the page already writes every
    /// repository-derived string with <c>textContent</c> and escapes <c>&lt;</c> inside its JSON.
    /// The point is that if either of those ever regressed, the policy would still stand between
    /// a commit message and the editor. It is the same policy the VS Code extension applies.
    /// </remarks>
    public static class WebViewHtml
    {
        private const string CharsetMeta = "<meta charset=\"utf-8\" />";

        private static readonly Regex Nonce = new Regex("^[A-Za-z0-9]{16,}$", RegexOptions.CultureInvariant);
        private static readonly Regex Script = new Regex(@"<script(?![^>]*\bnonce=)", RegexOptions.CultureInvariant);
        private static readonly Regex Style = new Regex(@"<style(?![^>]*\bnonce=)", RegexOptions.CultureInvariant);
        private static readonly Regex Theme = new Regex("(<html\\b[^>]*?)\\sdata-theme=\"[^\"]*\"", RegexOptions.CultureInvariant);

        public static string ContentSecurityPolicy(string nonce)
            => string.Join("; ", new[]
            {
                "default-src 'none'",
                "script-src 'nonce-" + nonce + "'",
                "style-src 'nonce-" + nonce + "'",
                "img-src data:",
                "font-src 'none'",
                "connect-src 'none'",
                "form-action 'none'",
                "base-uri 'none'",
            });

        public static string Harden(string html, string nonce)
        {
            if (!Nonce.IsMatch(nonce))
            {
                throw new ArgumentException("A nonce must be at least 16 alphanumeric characters.", nameof(nonce));
            }
            if (html.IndexOf(CharsetMeta, StringComparison.Ordinal) < 0)
            {
                throw new ArgumentException("This does not look like an Egehan page: its charset meta is missing.", nameof(html));
            }

            var index = html.IndexOf(CharsetMeta, StringComparison.Ordinal);
            var result = html.Substring(0, index + CharsetMeta.Length)
                + "\n    <meta http-equiv=\"Content-Security-Policy\" content=\"" + ContentSecurityPolicy(nonce) + "\" />"
                + html.Substring(index + CharsetMeta.Length);

            // Every script and style element gets the nonce, data blocks included: a JSON block is
            // never executed, so the nonce costs nothing and avoids reasoning about which is which.
            result = Script.Replace(result, "<script nonce=\"" + nonce + "\"");
            result = Style.Replace(result, "<style nonce=\"" + nonce + "\"");

            // Inside the IDE the page follows the IDE's theme, not the project's exported preference.
            return Theme.Replace(result, "$1 data-theme=\"auto\"", 1);
        }
    }
}
