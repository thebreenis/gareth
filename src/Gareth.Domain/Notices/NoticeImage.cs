namespace Gareth.Domain.Notices;

public sealed record NoticeImage(string Id, string NoticeId, string ContentType, byte[] Data);
