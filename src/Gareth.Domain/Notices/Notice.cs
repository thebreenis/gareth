namespace Gareth.Domain.Notices;

public sealed record Notice(
    string Id,
    string Title,
    string Html,
    DateTimeOffset StartsAt,
    DateTimeOffset? EndsAt);
