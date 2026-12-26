using System.Text.Json;

namespace Gareth.Shared;

public sealed record PlayerTransferPackage(int FormatVersion, long SourceUserId, string? PlayerName, JsonElement Player)
{
    public string Sha256 { get; init; } = string.Empty;
}
