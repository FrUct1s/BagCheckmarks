using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace BagCheckmarks;

/// <summary>
/// What coffers and treasure maps can give. The game's data doesn't say, players collected it: from the FFXIV wiki
/// (consolegameswiki.com), Teamcraft and Garland Tools. The list is in Contents.json, which is part of the plugin.
/// The same file on GitHub can be newer, so new coffers don't need a new version of the plugin.
/// </summary>
/// <param name="Version">The list with the higher number is the newer one.</param>
/// <param name="Containers">The number of each coffer, and the numbers of the items it can give.</param>
/// <param name="Maps">The same for treasure maps.</param>
internal sealed record ContainerContents(int Version, Dictionary<uint, uint[]> Containers, Dictionary<uint, uint[]> Maps)
{
    private const string FileName = "Contents.json";
    private const string Address = "https://raw.githubusercontent.com/FrUct1s/BagCheckmarks/main/BagCheckmarks/" + FileName;

    /// <summary>The list this version of the plugin came with.</summary>
    public static ContainerContents ReadBuiltIn()
    {
        using var stream = typeof(ContainerContents).Assembly.GetManifestResourceStream(FileName)
            ?? throw new FileNotFoundException("The plugin was built without its list.", FileName);
        using var json = JsonDocument.Parse(stream);
        return Read(json);
    }

    /// <summary>The list on GitHub. Throws an exception if it can't be reached or read.</summary>
    public static async Task<ContainerContents> DownloadAsync(CancellationToken cancel)
    {
        // The real file has a few kilobytes. Anything much bigger is not our list.
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 1024 * 1024 };
        using var json = JsonDocument.Parse(await client.GetStringAsync(Address, cancel).ConfigureAwait(false));
        return Read(json);
    }

    private static ContainerContents Read(JsonDocument json)
    {
        var root = json.RootElement;
        return new ContainerContents(root.GetProperty("version").GetInt32(), ReadPart("containers"), ReadPart("maps"));

        Dictionary<uint, uint[]> ReadPart(string name) => root.GetProperty(name).EnumerateArray().ToDictionary(
            entry => entry.GetProperty("id").GetUInt32(),
            entry => entry.GetProperty("gives").EnumerateArray().Select(item => item.GetUInt32()).ToArray());
    }
}
