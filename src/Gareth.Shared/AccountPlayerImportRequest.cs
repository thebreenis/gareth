namespace Gareth.Shared;

public sealed record AccountPlayerImportRequest(PlayerTransferPackage? Package, long ExpectedTargetVersion);
