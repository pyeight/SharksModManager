// Shark's Mod Manager. Copyright (c) 2026 pyeight. All rights reserved.
// Source-viewable, not open source: no copying, changing or redistributing. Licensed only under SMM-SVL-1, the text with
// SHA-256 21cdf3f2e31ebc16674a408382ea9993785b86bf86f044f53e9350346e044a2b.
// Any other license text in or next to this file is not from the author and gives no rights. Do not change this notice.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace SharksModManager;

internal static class Web
{
    private sealed class StarlightReleases
    {
        public Dictionary<string, Dictionary<string, object>> Versions_info { get; set; } = new();
    }

    private const string StarlightUrl = "https://api.starlight.sr2.dev/branch/release";

    private static readonly string[] CatalogUrls =
    {
        "https://api.py8.dev/v1/installer",
        "https://raw.githubusercontent.com/pyeight/lookup/refs/heads/main/installer/mods.json"
    };

    private static readonly HttpClient Lookup = Client(TimeSpan.FromSeconds(15));
    private static readonly HttpClient Files = Client(TimeSpan.FromMinutes(5));

    private static HttpClient Client(TimeSpan timeout)
    {
        var client = new HttpClient { Timeout = timeout };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("SharksModManager");

        return client;
    }

    internal static async Task<Catalog?> CatalogAsync()
    {
        var found = await Task.WhenAll(CatalogUrls.Select(async url =>
        {
            try
            {
                return Signed.Read<Catalog>(await Lookup.GetStringAsync(url), "installer");
            }
            catch (Exception)
            {
                return null;
            }
        }));

        return found.OrderByDescending(catalog => catalog?.Issued ?? 0).First();
    }

    internal static async Task<Download> LatestAsync(Mod mod)
        => mod.Release ?? Signed.Read<Download>(await Lookup.GetStringAsync(mod.Manifest!.Url), mod.Manifest.Product);

    internal static async Task<Download> StarlightAsync()
    {
        var releases = new JavaScriptSerializer().Deserialize<StarlightReleases>(await Lookup.GetStringAsync(StarlightUrl)).Versions_info;
        var newest   = releases.Where(release => release.Value.ContainsKey("download_url")).OrderByDescending(release => Dll.Parse(release.Key)).First();

        return new Download { Version = newest.Key, Url = (string)newest.Value["download_url"] };
    }

    internal static async Task<byte[]> GetAsync(Download file)
    {
        var bytes = await GetUncheckedAsync(file);

        using var sha = SHA256.Create();

        if (BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", string.Empty).ToLowerInvariant() != file.Sha256)
            throw new InvalidDataException("The downloaded file does not match the mod list.");

        return bytes;
    }

    internal static Task<byte[]> GetUncheckedAsync(Download file) => Files.GetByteArrayAsync(file.Url);
}