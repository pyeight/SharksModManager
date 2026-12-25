// Shark's Mod Manager. Copyright (c) 2026 pyeight. All rights reserved.
// Source-viewable, not open source: no copying, changing or redistributing. Licensed only under SMM-SVL-1, the text with
// SHA-256 21cdf3f2e31ebc16674a408382ea9993785b86bf86f044f53e9350346e044a2b.
// Any other license text in or next to this file is not from the author and gives no rights. Do not change this notice.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.VisualBasic.FileIO;

namespace SharksModManager;

internal sealed class Setup(Game game, string folder, Action<string> log)
{
    private readonly bool srml = game == Game.SlimeRancher1;

    private string Mods => Path.Combine(folder, game.Mods);
    private string Managed => Path.Combine(folder, "SlimeRancher_Data", "Managed");

    private bool HasSrml => File.Exists(Path.Combine(Managed, "SRML.dll")) && Dll.Contains(Path.Combine(Managed, "Assembly-CSharp.dll"), "LoadSRModLoader");

    private string OwnDotnet => Path.Combine(folder, "MelonLoader", "Dependencies", "dotnet");

    private static bool OnWine
    {
        get
        {
            try
            {
                return WineVersion() != IntPtr.Zero;
            }
            catch (EntryPointNotFoundException)
            {
                return false;
            }
        }
    }

    private static bool HasDotnet
    {
        get
        {
            var runtimes = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet", "shared", "Microsoft.NETCore.App");

            return !OnWine && Directory.Exists(runtimes) && Directory.GetDirectories(runtimes, "6.*").Length > 0;
        }
    }

    internal Version? MelonLoader => srml ? null
        : Dll.VersionOf(Path.Combine(folder, "MelonLoader", "net6", "MelonLoader.dll")) ?? Dll.VersionOf(Path.Combine(folder, "MelonLoader", "MelonLoader.dll"));

    internal Version? Installed(string file)
    {
        var path = Path.Combine(Mods, file);

        return srml ? Dll.SrmlModVersionOf(path) : Dll.VersionOf(path);
    }

    [DllImport("ntdll.dll", EntryPoint = "wine_get_version")]
    private static extern IntPtr WineVersion();

    private bool HasLoader(Catalog catalog) => srml ? HasSrml : MelonLoader >= Dll.Parse(catalog.MelonLoader.Version);

    internal bool Ready(Catalog catalog) => HasLoader(catalog) && (srml || HasDotnet || Directory.Exists(OwnDotnet));

    internal async Task RunAsync(Catalog catalog, List<Mod> picked)
    {
        var starlight = catalog.Starlight != null && picked.Remove(catalog.Starlight);

        var loader = srml ? catalog.Srml : catalog.MelonLoader;
        var zip    = HasLoader(catalog) ? null : await Web.GetAsync(loader);
        var dotnet = srml || HasDotnet || (zip == null && Directory.Exists(OwnDotnet)) ? null : await Web.GetAsync(catalog.Dotnet);
        var files  = new Dictionary<string, byte[]>();
        var mods   = new List<Mod>();

        if (MelonLoader > Dll.Parse(catalog.MelonLoader.Version)) log($"Keeping MelonLoader {MelonLoader}, it is newer.");

        foreach (var mod in picked)
        {
            try
            {
                var latest  = await Web.LatestAsync(mod);
                var current = Installed(mod.File);
                var newest  = Dll.Parse(latest.Version);

                if (current > newest) log($"Keeping {mod.Name} {current}, it is newer.");
                else if (current != newest)
                {
                    log($"Downloading {mod.Name} {latest.Version}...");
                    files[mod.File] = await Web.GetAsync(latest);
                }

                mods.Add(mod);
            }
            catch (Exception ex) when (catalog.Compatible.Contains(mod))
            {
                log($"{mod.Name} was skipped: {ex.Message}");
            }
        }

        if (picked.Count > 0 && mods.Count == 0) throw new InvalidOperationException("None of the selected mods could be downloaded.");
        if (!srml && (starlight || mods.Any(mod => mod.Starlight))) await AddStarlightAsync(files, mods);

        if (game.Running) throw new InvalidOperationException($"{game.Name} is running. Close it and try again.");

        if (zip != null)
        {
            log($"Installing {(srml ? "SRML" : "MelonLoader")} {loader.Version}...");
            await Task.Run(() => (srml ? (Action<byte[]>)InstallSrml : InstallMelonLoader)(zip));
        }
        
        if (dotnet != null)
        {
            log($"Installing .NET {catalog.Dotnet.Version}...");
            await Task.Run(() => Unpack(dotnet, OwnDotnet));
        }

        Directory.CreateDirectory(Mods);
        MoveOtherCopies(mods);

        foreach (var file in files) File.WriteAllBytes(Path.Combine(Mods, file.Key), file.Value);

        log($"Done! Start {game.Name} as usual.{(srml ? string.Empty : " The first start takes a bit longer.")}");

        if (OnWine && !srml) log("For Wine and Proton, enter this in Steam under Properties > Launch Options:\r\nWINEDLLOVERRIDES=\"winhttp=n,b\" %command%");
    }

    internal void Uninstall(Mod mod)
    {
        if (game.Running) throw new InvalidOperationException($"{game.Name} is running. Close it and try again.");

        var files = Directory.GetFiles(Mods, "*.dll").ToLookup(path => Dll.AssemblyOf(path) == mod.AssemblyName || Path.GetFileName(path) == mod.File);

        if (mod.AssemblyName == "Starlight" && files[false].FirstOrDefault(path => Dll.Contains(path, "Starlight")) is { } user)
            throw new InvalidOperationException($"{Path.GetFileName(user)} still needs it.");

        foreach (var path in files[true]) FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);

        log($"{mod.Name} was uninstalled.");
    }

    private async Task AddStarlightAsync(Dictionary<string, byte[]> files, List<Mod> mods)
    {
        const string name = "Starlight.dll";

        var version = Installed(name);
        var needed  = mods.Select(mod => Dll.MinimumStarlight(files.TryGetValue(mod.File, out var dll) ? dll : File.ReadAllBytes(Path.Combine(Mods, mod.File)))).Max();

        try
        {
            var newest = await Web.StarlightAsync();

            if (version == null || Dll.Parse(newest.Version) > version)
            {
                log($"Downloading Starlight {newest.Version}...");
                files[name] = await Web.GetUncheckedAsync(newest);
                version     = Dll.Parse(newest.Version);
            }
        }
        catch (Exception) when (version != null && (needed == null || version >= needed))
        {
            log("Could not check for a newer Starlight, keeping the installed one.");
        }

        if (version < needed) throw new InvalidOperationException($"Starlight {needed} is needed, but not released yet.");
    }

    private void InstallMelonLoader(byte[] zip)
    {
        foreach (var proxy in new[] { "version.dll", "winhttp.dll", "winmm.dll" }.Select(name => Path.Combine(folder, name)))
            if (Dll.Contains(proxy, "MelonLoader")) File.Delete(proxy);

        var old = Path.Combine(folder, "MelonLoader");

        if (Directory.Exists(old)) Directory.Delete(old, true);

        Unpack(zip, folder);
    }

    private static void Unpack(byte[] zip, string to)
    {
        using var archive = new ZipArchive(new MemoryStream(zip));

        foreach (var entry in archive.Entries.Where(entry => entry.Name.Length > 0))
        {
            var target = Path.Combine(to, entry.FullName);

            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            entry.ExtractToFile(target, true);
        }
    }

    private void InstallSrml(byte[] zip)
    {
        var program = Path.Combine(folder, "SRMLInstaller-setup.exe");

        try
        {
            using (var archive = new ZipArchive(new MemoryStream(zip))) archive.GetEntry("SRMLInstaller.exe")!.ExtractToFile(program, true);

            using var process = Process.Start(new ProcessStartInfo(program, $"-v \"{folder.TrimEnd('\\', '/')}\"")
            {
                WorkingDirectory = folder, UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true
            })!;

            process.StandardInput.Write("y\ny\n");
            process.StandardInput.Close();

            if (!process.WaitForExit(60_000)) process.Kill();

            process.WaitForExit();
        }
        finally
        {
            File.Delete(program);
        }

        if (!HasSrml) throw new InvalidOperationException("SRML could not be installed. Verify the game files and try again.");
    }

    private void MoveOtherCopies(IEnumerable<Mod> mods)
    {
        var own = mods.ToDictionary(mod => mod.AssemblyName, mod => mod.File);

        if (!srml) (own["Starlight"], own["SR2E"]) = ("Starlight.dll", string.Empty);

        foreach (var path in Directory.GetFiles(Mods, "*.dll"))
        {
            var file = Path.GetFileName(path);

            if (Dll.AssemblyOf(path) is not { } name || !own.TryGetValue(name, out var right) || file.Equals(right, StringComparison.OrdinalIgnoreCase)) continue;

            var disabled = Directory.CreateDirectory(Mods + "-disabled").FullName;

            File.Move(path, Path.Combine(disabled, $"{DateTime.Now:yyyyMMdd-HHmmss} {file}"));
            log($"Moved {file} to Mods-disabled, it is another copy of {name}.");
        }
    }
}