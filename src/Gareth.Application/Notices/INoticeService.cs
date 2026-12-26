using Gareth.Domain.Notices;

namespace Gareth.Application.Notices;

public interface INoticeService
{
    Task<IReadOnlyList<Notice>> ListAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Notice>> ListActiveAsync(DateTimeOffset now, CancellationToken cancellationToken = default);
    Task<Notice?> GetAsync(string id, CancellationToken cancellationToken = default);
    Task<Notice> CreateAsync(string title, string html, DateTimeOffset startsAt, DateTimeOffset? endsAt,
        CancellationToken cancellationToken = default);
    Task<Notice?> UpdateAsync(string id, string title, string html, DateTimeOffset startsAt, DateTimeOffset? endsAt,
        CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default);
    Task<NoticeImage?> UploadImageAsync(string noticeId, string contentType, byte[] data,
        CancellationToken cancellationToken = default);
    Task<NoticeImage?> GetImageAsync(string noticeId, string imageId, CancellationToken cancellationToken = default);
    Task<IReadOnlySet<string>> GetImageIdsAsync(string noticeId, CancellationToken cancellationToken = default);
}
