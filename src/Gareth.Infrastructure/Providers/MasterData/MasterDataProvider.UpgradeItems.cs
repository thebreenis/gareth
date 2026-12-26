using System.Text.Json;
using Gareth.Domain.Providers;

namespace Gareth.Infrastructure.Providers.MasterData;

internal sealed partial class MasterDataProvider
{
    private readonly Dictionary<long, UpgradeItemRow> upgradeItemRows =
        Load("MasterCharacterExpItem.json", stream => ReadUpgradeItems(stream, "MasterCharacterExpItemId", id => id is >= 1020001 and <= 1020003), options.Directory)
            .Concat(Load("MasterMemoryGemExpItem.json", stream => ReadUpgradeItems(stream, "MasterMemoryGemExpItemId", id => id is >= 1030001 and <= 1030003), options.Directory))
            .Concat(Load("MasterStatusWaterItem.json", stream => ReadUpgradeItems(stream, "MasterStatusWaterItemId", id => id is >= 1120001 and <= 1120007), options.Directory))
            .Concat(Load("MasterCharacterAwakeItem.json", stream => ReadUpgradeItems(stream, "MasterCharacterAwakeItemId", id => id == 1070001), options.Directory))
            .Concat(Load("MasterManaBoardItem.json", stream => ReadUpgradeItems(stream, "MasterManaBoardItemId", IsElementalMetal), options.Directory))
            .ToDictionary();

    public IReadOnlyList<UpgradeItemMasterInfo> UpgradeItems =>
        [.. upgradeItemRows.Values.OrderBy(row => row.MasterItemId).Select(row => new UpgradeItemMasterInfo(
            row.MasterItemId,
            NameOf(row.MasterItemId),
            CategoryOf(row.MasterItemId),
            row.MaxLimit,
            ReleaseOf(row.ReleaseLabel)))];

    private static Dictionary<long, UpgradeItemRow> ReadUpgradeItems(
        Stream stream, string idColumn, Func<long, bool> allowed) =>
        JsonSerializer.Deserialize<List<JsonElement>>(stream, SerializationOptions)!
            .Select(row => new UpgradeItemRow(
                row.GetProperty(idColumn).GetInt64(),
                row.TryGetProperty("ReleaseLabel", out var release) ? release.GetString() : null,
                row.TryGetProperty("MaxLimit", out var limit) ? limit.GetInt32() : 0))
            .Where(row => allowed(row.MasterItemId) && row.MaxLimit > 0)
            .ToDictionary(row => row.MasterItemId);

    private static string NameOf(long id) => id switch
    {
        1020001 => "Small Experience Tome",
        1020002 => "Medium Experience Tome",
        1020003 => "Large Experience Tome",
        1030001 => "Echo Seed",
        1030002 => "Echo Sprout",
        1030003 => "Echo Bloom",
        1120001 => "HP Serum",
        1120002 => "MP Serum",
        1120003 => "STR Serum",
        1120004 => "CON Serum",
        1120005 => "INT Serum",
        1120006 => "SPR Serum",
        1120007 => "LCK Serum",
        1070001 => "Awakening Orb",
        _ when IsElementalMetal(id) => ElementalMetalNameOf(id),
        _ => throw new InvalidOperationException($"Item {id} is not an editable upgrade item."),
    };

    private static string CategoryOf(long id) => id switch
    {
        >= 1020001 and <= 1020003 => "Experience Tomes",
        >= 1030001 and <= 1030003 => "Echo materials",
        >= 1120001 and <= 1120007 => "Serums",
        1070001 => "Awakening Orbs",
        _ when IsElementalMetal(id) => "Elemental materials",
        _ => throw new InvalidOperationException($"Item {id} is not an editable upgrade item."),
    };

    private static bool IsElementalMetal(long id) =>
        id is >= 1041001 and <= 1048003 && id % 1000 is >= 1 and <= 3;

    private static string ElementalMetalNameOf(long id)
    {
        var metal = (id % 1000) switch
        {
            1 => "Copper",
            2 => "Silver",
            3 => "Gold",
            _ => throw new InvalidOperationException($"Item {id} is not an elemental metal."),
        };
        var element = (id / 1000) switch
        {
            1041 => "Earth",
            1042 => "Wind",
            1043 => "Water",
            1044 => "Fire",
            1045 => "Dark",
            1046 => "Light",
            1047 => "Moon",
            1048 => "Wood",
            _ => throw new InvalidOperationException($"Item {id} is not an elemental metal."),
        };
        return $"{metal} ({element})";
    }

    private sealed record UpgradeItemRow(long MasterItemId, string? ReleaseLabel, int MaxLimit);
}
