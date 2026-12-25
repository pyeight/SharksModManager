// Shark's Mod Manager. Copyright (c) 2026 pyeight. All rights reserved.
// Source-viewable, not open source: no copying, changing or redistributing. Licensed only under SMM-SVL-1, the text with
// SHA-256 21cdf3f2e31ebc16674a408382ea9993785b86bf86f044f53e9350346e044a2b.
// Any other license text in or next to this file is not from the author and gives no rights. Do not change this notice.

using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using SharksModManager;

internal static class Compatible
{
    private const int MaxBanner = 1024 * 1024;

    internal static IEnumerable<string> FilesIn(string folder)
        => Directory.Exists(Path.Combine(folder, "compatible"))
            ? Directory.GetFiles(Path.Combine(folder, "compatible"), "*.json").Where(file => !Path.GetFileName(file).StartsWith('_')).Order(StringComparer.Ordinal)
            : Array.Empty<string>();

    internal static IEnumerable<JsonObject> Read(string folder) => FilesIn(folder).Select(ReadOne);

    internal static JsonObject ReadOne(string file) => JsonNode.Parse(File.ReadAllText(file))!.AsObject();

    internal static async Task FetchAsync(HttpClient client, string file, string folder)
    {
        var mod    = ReadOne(file);
        var target = Folder(mod, folder);
        var dll    = await client.GetByteArrayAsync(Text(mod["release"], "url"));
        var local  = Text(mod["banner"], "local");
        var banner = local.Length > 0 ? await File.ReadAllBytesAsync(Path.Combine(folder, local)) : await client.GetByteArrayAsync(Text(mod["banner"], "url"));

        if (banner.Length > MaxBanner || !IsPng(banner)) throw new InvalidDataException("the banner has to be a PNG of up to 1 MB");

        Directory.CreateDirectory(target);
        await File.WriteAllBytesAsync(Path.Combine(target, Text(mod, "file")), dll);
        await File.WriteAllBytesAsync(Path.Combine(target, "banner.png"), banner);

        var known = Text(mod["release"], "sha256");
        var hash  = Hash(dll);

        if (known.Length == 0)
        {
            mod["release"]!["sha256"] = hash;
            File.WriteAllText(file, mod.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }) + "\n");
        }
        else if (known != hash)
        {
            throw new InvalidDataException("the file behind the link has another sha256 than the list");
        }
    }

    internal static string Hash(byte[] file) => Convert.ToHexString(SHA256.HashData(file)).ToLowerInvariant();

    internal static JsonObject UseDownloads(JsonObject mod, string folder)
    {
        var dll = Path.Combine(Folder(mod, folder), Text(mod, "file"));

        if (!File.Exists(dll)) throw new InvalidDataException($"{Text(mod, "id")}: not downloaded yet");

        if (Text(mod["release"], "sha256") != Hash(File.ReadAllBytes(dll))) throw new InvalidDataException($"{Text(mod, "id")}: the DLL has another sha256 than the list");

        mod["assembly"]          = AssemblyIn(mod, folder);
        mod["release"]!["local"] = dll;
        mod["banner"]!["local"]  = Path.Combine(Folder(mod, folder), "banner.png");

        return mod;
    }

    private static string Folder(JsonObject mod, string folder)
    {
        var links = Text(mod["release"], "url") + "\n" + Text(mod["banner"], "url");

        return Path.Combine(folder, "downloads", $"{Text(mod, "id")}-{Hash(System.Text.Encoding.UTF8.GetBytes(links))[..12]}");
    }

    private static string AssemblyIn(JsonObject mod, string folder)
        => Dll.AssemblyOf(Path.Combine(Folder(mod, folder), Text(mod, "file"))) ?? throw new InvalidDataException($"{Text(mod, "id")}: the download is not a .NET DLL");

    private static bool IsPng(byte[] file) => file.AsSpan().StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });

    private static string Text(JsonNode? node, string field) => node?[field] is JsonValue value && value.TryGetValue<string>(out var text) ? text : string.Empty;
}
