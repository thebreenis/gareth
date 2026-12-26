namespace Gareth.Shared;

public sealed record NoticeChange(
    string Title,
    string Html,
    DateTimeOffset StartsAt,
    DateTimeOffset? EndsAt);
