// Shark's Mod Manager. Copyright (c) 2026 pyeight. All rights reserved.
// Source-viewable, not open source: no copying, changing or redistributing. Licensed only under SMM-SVL-1, the text with
// SHA-256 21cdf3f2e31ebc16674a408382ea9993785b86bf86f044f53e9350346e044a2b.
// Any other license text in or next to this file is not from the author and gives no rights. Do not change this notice.

using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using SharksModManager;

using var client = new HttpClient { MaxResponseContentBufferSize = 128 * 1024 * 1024, Timeout = TimeSpan.FromMinutes(10) };
client.DefaultRequestHeaders.UserAgent.ParseAdd("SharksModManager");

string? Option(string name)
{
    var at = Array.IndexOf(args, name);
    return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
}

switch (args.FirstOrDefault())
{
    case "fetch":
        return await FetchAsync(Source());

    case "sign":
        return Sign(Source());

    case "verify" when args.Length > 1:
        return await VerifyAsync(args[1], args.Contains("--online"));

    default:
        return Fail("Usage: fetch [<catalog.json>] | sign [<catalog.json>] [--out <mods.json>] [--key <file>] | verify <mods.json> [--online]");
}

string Source() => args.Length > 1 && !args[1].StartsWith("--") ? args[1] : Path.Combine("catalog", "catalog.json");

int Sign(string source)
{
    var keyFile = Option("--key") ?? Environment.GetEnvironmentVariable("SMM_RELEASE_KEY");

    if (!File.Exists(source)) return Fail($"No {source}");
    if (string.IsNullOrEmpty(keyFile)) return Fail("No release key, use --key <file> or set SMM_RELEASE_KEY");
    if (!File.Exists(keyFile)) return Fail($"No release key at {keyFile}");

    var folder  = Path.GetDirectoryName(Path.GetFullPath(source))!;
    var catalog = JsonNode.Parse(File.ReadAllText(source), null, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true })!.AsObject();

    try
    {
        catalog["compatible"] = new JsonArray(Compatible.Read(folder).Select(mod => (JsonNode)Compatible.UseDownloads(mod, folder)).ToArray());
        Fill(catalog, folder, "catalog");
        Check(catalog);
    }
    catch (Exception ex) when (ex is InvalidDataException or JsonException or InvalidOperationException)
    {
        return Fail(ex.Message);
    }

    catalog["product"] = "installer";
    catalog["issued"]  = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    using var key = ECDsa.Create();
    key.ImportFromPem(File.ReadAllText(keyFile));

    var payload   = Encoding.UTF8.GetBytes(catalog.ToJsonString(new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
    var signature = key.SignData(payload, HashAlgorithmName.SHA256);
    var signed    = new JsonObject { ["payload"] = Convert.ToBase64String(payload), ["signature"] = Convert.ToBase64String(signature) };
    var output    = Option("--out") ?? Path.Combine(folder, "mods.json");

    File.WriteAllText(output, signed.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n");

    if (Convert.ToBase64String(key.ExportSubjectPublicKeyInfo()) != ReleaseKey.PublicKey)
        Console.WriteLine("Warning: this key is not the one pinned in ReleaseKey.cs, the installers will ignore this list");

    return Ok();
}

async Task<int> FetchAsync(string source)
{
    var folder = Path.GetDirectoryName(Path.GetFullPath(source))!;
    var wrong  = 0;

    foreach (var file in Compatible.FilesIn(folder))
    {
        try
        {
            await Compatible.FetchAsync(client, file, folder);
        }
        catch (Exception ex) when (ex is InvalidDataException or JsonException or HttpRequestException or TaskCanceledException or IOException or InvalidOperationException)
        {
            wrong++;
            Fail($"{Path.GetFileName(file)}: {ex.Message}");
        }
    }

    return wrong == 0 ? Ok() : 1;
}

void Fill(JsonNode? node, string folder, string where)
{
    if (node is JsonArray list)
    {
        foreach (var entry in list) Fill(entry, folder, $"{where}/{entry?["id"] ?? "?"}");
        return;
    }

    if (node is not JsonObject fields) return;

    if (fields["release"] is JsonObject { } release && release["local"] is { } dll && Path.Combine(folder, (string)dll!) is var build && File.Exists(build))
    {
        var real = (string?)fields["game"] == "sr1" ? Dll.SrmlModVersionOf(build)?.ToString() : VersionOf(build);

        if (release["version"] == null && real != null) release["version"] = real;
        if (release["version"] is { } claimed && Padded(real) != Padded((string)claimed!)) throw new InvalidDataException($"{where}: the list says {claimed}, the DLL itself says {real ?? "nothing"}.");
    }

    if (fields["local"] is { } local)
    {
        var path = Path.Combine(folder, (string)local!);

        if (!File.Exists(path)) throw new InvalidDataException($"{where}: there is no {path}");

        var bytes = File.ReadAllBytes(path);

        fields.Remove("local");
        fields["sha256"] = Compatible.Hash(bytes);
        fields["size"]   = bytes.LongLength;

        if (fields["version"] == null && VersionOf(path) is { } version) fields["version"] = version;
        if ((string?)fields["url"] is { } url) fields["url"] = url.Replace("{version}", (string?)fields["version"]);
    }

    foreach (var (name, child) in fields.ToList()) Fill(child, folder, $"{where}/{name}");
}

static Version? Padded(string? text) => Version.TryParse(text, out var version)
    ? new Version(version.Major, version.Minor, Math.Max(version.Build, 0), Math.Max(version.Revision, 0))
    : null;

static string? VersionOf(string path)
{
    var text = Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".exe" or ".dll" => FileVersionInfo.GetVersionInfo(path).ProductVersion,
        _                => null
    };

    var match = Regex.Match(text ?? string.Empty, @"\d+(\.\d+){1,3}");

    return match.Success ? match.Value : null;
}

void Check(JsonObject catalog)
{
    var ids = new HashSet<string>();

    if (catalog["melonloader"]?["version"] == null) throw new InvalidDataException("There is no melonloader with a version in it");
    if (catalog["dotnet"] == null) throw new InvalidDataException("There is no dotnet in it");
    if (catalog["mods"] is not JsonArray { Count: > 0 } mods) throw new InvalidDataException("There are no mods in it");

    var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    var games = mods.Select(mod => (string?)mod!["game"] ?? "sr2").ToHashSet();

    foreach (var mod in mods.Concat(catalog["compatible"]!.AsArray()).OfType<JsonObject>())
    {
        var id = (string?)mod["id"] ?? string.Empty;

        if (!Regex.IsMatch(id, "^[a-z0-9-]{1,64}$") || !ids.Add(id)) throw new InvalidDataException($"'{id}' is no valid id or is there twice");
        if (string.IsNullOrWhiteSpace((string?)mod["name"])) throw new InvalidDataException($"{id}: no name");
        if (string.IsNullOrWhiteSpace((string?)mod["description"])) throw new InvalidDataException($"{id}: no description");
        if ((string?)mod["game"] is not (null or "sr1" or "sr2")) throw new InvalidDataException($"{id}: game has to be sr1 or sr2");
        if ((string?)mod["game"] == "sr1" && catalog["srml"]?["version"] == null) throw new InvalidDataException($"{id}: mods for sr1 need an srml with a version in the list");
        if (!Regex.IsMatch((string?)mod["file"] ?? string.Empty, @"^[A-Za-z0-9][A-Za-z0-9 ._-]{0,80}\.dll$")) throw new InvalidDataException($"{id}: file has to be the name of a DLL");
        if (!files.Add((string)mod["file"]!)) throw new InvalidDataException($"{id}: another mod already uses the file name {mod["file"]}");
        if (!games.Contains((string?)mod["game"] ?? "sr2")) throw new InvalidDataException($"{id}: there is no mod of ours for that game it could be compatible with");
        if (mod["release"] == null && mod["manifest"] == null) throw new InvalidDataException($"{id}: needs a release or a manifest");
        if (mod["release"] is { } release && release["version"] == null) throw new InvalidDataException($"{id}: its DLL has no version");
    }

    foreach (var (name, file) in Files(catalog))
    {
        if (((string?)file["url"])?.StartsWith("https://") != true) throw new InvalidDataException($"{name}: the url must be https");
        if (((string?)file["sha256"])?.Length != 64 || (long?)file["size"] is not > 0) throw new InvalidDataException($"{name}: needs a local file, or sha256 and size");
    }
}

static IEnumerable<(string Name, JsonObject File)> Files(JsonObject catalog)
{
    if (catalog["installer"]?["windows"] is JsonObject installer) yield return ("installer", installer);
    if (catalog["melonloader"] is JsonObject loader) yield return ("MelonLoader", loader);
    if (catalog["dotnet"] is JsonObject dotnet) yield return (".NET", dotnet);
    if (catalog["srml"] is JsonObject srml) yield return ("SRML", srml);
    if (catalog["starlight"]?["banner"] is JsonObject starlight) yield return ("Starlight banner", starlight);

    foreach (var mod in catalog["mods"]!.AsArray().Concat(catalog["compatible"]?.AsArray() ?? new JsonArray()).OfType<JsonObject>())
    {
        if (mod["banner"] is JsonObject banner) yield return ($"{mod["id"]} banner", banner);
        if (mod["release"] is JsonObject release) yield return ($"{mod["id"]}", release);
    }
}

async Task<int> VerifyAsync(string file, bool online)
{
    var outer   = JsonNode.Parse(File.ReadAllText(file))!;
    var payload = Convert.FromBase64String((string?)outer["payload"] ?? string.Empty);

    if (!ReleaseKey.Verify(payload, Convert.FromBase64String((string?)outer["signature"] ?? string.Empty))) return Fail("Not signed by the pinned release key");

    if (!online) return Ok();

    var wrong = 0;

    foreach (var (name, entry) in Files(JsonNode.Parse(payload)!.AsObject()))
    {
        try
        {
            var bytes = await client.GetByteArrayAsync((string)entry["url"]!);

            if (Compatible.Hash(bytes) == (string?)entry["sha256"]) continue;

            wrong++;
            Fail($"{name}: the uploaded file is not the signed one");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            wrong++;
            Fail($"{name}: {ex.Message}");
        }
    }

    return wrong == 0 ? Ok() : 1;
}

static int Ok()
{
    Console.WriteLine("ok");
    return 0;
}

static int Fail(string message)
{
    Console.Error.WriteLine(message);
    return 1;
}