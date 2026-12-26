namespace Gareth.Domain.Notices;

public interface INoticeRepository
{
    Task<IReadOnlyList<Notice>> ListAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Notice>> ListActiveAsync(DateTimeOffset now, CancellationToken cancellationToken = default);
    Task<Notice?> GetAsync(string id, CancellationToken cancellationToken = default);
    Task CreateAsync(Notice notice, CancellationToken cancellationToken = default);
    Task<bool> ReplaceAsync(Notice notice, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default);
    Task AddImageAsync(NoticeImage image, CancellationToken cancellationToken = default);
    Task<NoticeImage?> GetImageAsync(string noticeId, string imageId, CancellationToken cancellationToken = default);
    Task<IReadOnlySet<string>> GetImageIdsAsync(string noticeId, CancellationToken cancellationToken = default);
}
