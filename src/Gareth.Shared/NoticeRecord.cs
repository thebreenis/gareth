namespace Gareth.Shared;

public sealed record NoticeRecord(
    string Id,
    string Title,
    string Html,
    DateTimeOffset StartsAt,
    DateTimeOffset? EndsAt);
