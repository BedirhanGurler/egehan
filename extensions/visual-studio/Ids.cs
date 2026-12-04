using System;

namespace Egehan.VisualStudio
{
    /// <summary>
    /// The identifiers Visual Studio knows this extension by.
    /// </summary>
    /// <remarks>
    /// Written by hand rather than generated: the values are mirrored in
    /// <c>EgehanCommands.vsct</c>, and a test keeps the two files from drifting apart.
    /// <c>Version</c> is set by <c>scripts/set-version.mjs</c> together with every other manifest.
    /// </remarks>
    internal static class Ids
    {
        public const string Version = "0.2.0";

        public const string PackageString = "8f87ca56-ee08-4bf3-9915-6e9ab32a3fc7";
        public const string CommandSetString = "a8d9ab0d-99fb-4767-9ce0-9e3fe8f695e1";
        public const string ChronicleWindowString = "8414fc9c-c53a-407f-b2bc-257a0a55e91a";

        public static readonly Guid CommandSet = new Guid(CommandSetString);

        public const int OpenTimeline = 0x0100;
        public const int WriteFiles = 0x0101;
        public const int ShowPulse = 0x0102;
        public const int Refresh = 0x0103;
        public const int InstallHooks = 0x0104;
        public const int RemoveHooks = 0x0105;
        public const int LanguageAuto = 0x0110;
        public const int LanguageTurkish = 0x0111;
        public const int LanguageEnglish = 0x0112;
    }
}
