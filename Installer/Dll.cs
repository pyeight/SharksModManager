// Shark's Mod Manager. Copyright (c) 2026 pyeight. All rights reserved.
// Source-viewable, not open source: no copying, changing or redistributing. Licensed only under SMM-SVL-1, the text with
// SHA-256 21cdf3f2e31ebc16674a408382ea9993785b86bf86f044f53e9350346e044a2b.
// Any other license text in or next to this file is not from the author and gives no rights. Do not change this notice.

using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace SharksModManager;

internal static class Dll
{
    internal static Version? Parse(string? text)
    {
        var match = Regex.Match(text ?? string.Empty, @"\d+(\.\d+){1,3}");

        if (!match.Success) return null;

        var parts = match.Value.Split('.').Select(int.Parse).Concat(new[] { 0, 0 }).ToArray();

        return new Version(parts[0], parts[1], parts[2]);
    }

    internal static Version? VersionOf(string path) => File.Exists(path) ? Parse(FileVersionInfo.GetVersionInfo(path).ProductVersion) : null;

    internal static Version? SrmlModVersionOf(string path)
    {
        if (!File.Exists(path)) return null;

        var info = Regex.Matches(Text(File.ReadAllBytes(path)), "\\{[^{}]{0,2000}?\"version\"\\s*:\\s*\"([^\"]+)\"[^{}]{0,2000}")
            .Cast<Match>()
            .FirstOrDefault(match => match.Value.Contains("\"id\""));

        return Parse(info?.Groups[1].Value) ?? VersionOf(path);
    }

    internal static Version? MinimumStarlight(byte[] dll)
    {
        const string key = "\u000Bminimum_sce";

        var text = Text(dll);
        var at   = text.IndexOf(key, StringComparison.Ordinal) + key.Length;

        return at < key.Length ? null : Parse(text.Substring(at + 1, text[at]));
    }

    internal static bool Contains(string path, string text) => File.Exists(path) && Text(File.ReadAllBytes(path)).Contains(text);

    internal static string? AssemblyOf(string path)
    {
        try
        {
            return AssemblyName.GetAssemblyName(path).Name;
        }
        catch (BadImageFormatException)
        {
            return null;
        }
    }

    private static string Text(byte[] dll) => Encoding.GetEncoding("ISO-8859-1").GetString(dll);
}
