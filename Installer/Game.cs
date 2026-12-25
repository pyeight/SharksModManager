// Shark's Mod Manager. Copyright (c) 2026 pyeight. All rights reserved.
// Source-viewable, not open source: no copying, changing or redistributing. Licensed only under SMM-SVL-1, the text with
// SHA-256 21cdf3f2e31ebc16674a408382ea9993785b86bf86f044f53e9350346e044a2b.
// Any other license text in or next to this file is not from the author and gives no rights. Do not change this notice.

using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace SharksModManager;

internal sealed class Game(string id, string name, string program, string mods)
{
    internal static readonly Game SlimeRancher2 = new("sr2", "Slime Rancher 2", "SlimeRancher2", "Mods");
    internal static readonly Game SlimeRancher1 = new("sr1", "Slime Rancher", "SlimeRancher", @"SRML\Mods");

    internal readonly string Id = id;
    internal readonly string Name = name;
    internal readonly string Mods = mods;

    internal string Executable => program + ".exe";
    internal bool Running => Process.GetProcessesByName(program).Length > 0;

    internal bool IsIn(string folder) => folder.Length > 0 && folder.IndexOfAny(Path.GetInvalidPathChars()) < 0 && File.Exists(Path.Combine(folder, Executable));

    internal string Find() => SteamFolders().Concat(EpicFolders()).FirstOrDefault(IsIn) ?? string.Empty;

    private IEnumerable<string> SteamFolders()
    {
        if (Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) is not string steam) return new string[0];

        var list = Path.Combine(steam, "steamapps", "libraryfolders.vdf");

        return Values(list, "\"path\"\\s+\"([^\"]+)\"").Append(steam).Select(library => Path.GetFullPath(Path.Combine(library, "steamapps", "common", Name)));
    }

    private static IEnumerable<string> EpicFolders()
    {
        const string manifests = @"C:\ProgramData\Epic\EpicGamesLauncher\Data\Manifests";

        const string installed = @"C:\ProgramData\Epic\UnrealEngineLauncher\LauncherInstalled.dat";

        var files = Directory.Exists(manifests) ? Directory.GetFiles(manifests, "*.item") : new string[0];

        return files.Append(installed).SelectMany(file => Values(file, "\"InstallLocation\"\\s*:\\s*\"([^\"]+)\""));
    }

    private static IEnumerable<string> Values(string file, string pattern)
        => File.Exists(file) ? Regex.Matches(File.ReadAllText(file), pattern).Cast<Match>().Select(match => match.Groups[1].Value.Replace(@"\\", @"\")) : new string[0];
}