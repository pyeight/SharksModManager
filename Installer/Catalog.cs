// Shark's Mod Manager. Copyright (c) 2026 pyeight. All rights reserved.
// Source-viewable, not open source: no copying, changing or redistributing. Licensed only under SMM-SVL-1, the text with
// SHA-256 21cdf3f2e31ebc16674a408382ea9993785b86bf86f044f53e9350346e044a2b.
// Any other license text in or next to this file is not from the author and gives no rights. Do not change this notice.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace SharksModManager;

internal sealed class Download
{
    public string Url { get; set; } = string.Empty;
    public string? Sha256 { get; set; }
    public string? Version { get; set; }
}

internal sealed class Manifest
{
    public string Url { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
}

internal sealed class Mod
{
    public string Name { get; set; } = string.Empty;
    public string Author { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public string File { get; set; } = string.Empty;
    public string? Assembly { get; set; }
    public string Game { get; set; } = "sr2";
    public bool Starlight { get; set; } = true;
    public bool Ticked { get; set; }
    public Download? Banner { get; set; }
    public Download? Release { get; set; }
    public Manifest? Manifest { get; set; }

    internal string AssemblyName => Assembly ?? Path.GetFileNameWithoutExtension(File);
}

internal sealed class Catalog
{
    public sealed class Installers
    {
        public Download? Windows { get; set; }
    }

    public long Issued { get; set; }
    public Installers? Installer { get; set; }
    public Download MelonLoader { get; set; } = new();
    public Download Dotnet { get; set; } = new();
    public Download Srml { get; set; } = new();
    public Mod? Starlight { get; set; }
    public List<Mod> Mods { get; set; } = new();
    public List<Mod> Compatible { get; set; } = new();
}

internal static class Signed
{
    private sealed class Envelope
    {
        public string Payload { get; set; } = string.Empty;
        public string Signature { get; set; } = string.Empty;
        public string Product { get; set; } = string.Empty;
    }

    internal static T Read<T>(string text, string product)
    {
        var json     = new JavaScriptSerializer();
        var envelope = json.Deserialize<Envelope>(text);
        var payload  = Convert.FromBase64String(envelope.Payload);
        var body     = Encoding.UTF8.GetString(payload);

        if (!ReleaseKey.Verify(payload, Convert.FromBase64String(envelope.Signature)) || json.Deserialize<Envelope>(body).Product != product)
            throw new InvalidDataException("It is not signed by the release key.");

        return json.Deserialize<T>(body);
    }
}