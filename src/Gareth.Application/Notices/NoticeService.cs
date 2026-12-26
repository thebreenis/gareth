using Gareth.Domain.Providers;
using Gareth.Domain.Notices;

namespace Gareth.Application.Notices;

internal sealed class NoticeService(INoticeRepository repository, IGuidProvider guidProvider) : INoticeService
{
    public Task<IReadOnlyList<Notice>> ListAsync(CancellationToken cancellationToken = default) =>
        repository.ListAsync(cancellationToken);

    public Task<IReadOnlyList<Notice>> ListActiveAsync(DateTimeOffset now, CancellationToken cancellationToken = default) =>
        repository.ListActiveAsync(now, cancellationToken);

    public Task<Notice?> GetAsync(string id, CancellationToken cancellationToken = default) =>
        repository.GetAsync(id, cancellationToken);

    public async Task<Notice> CreateAsync(string title, string html, DateTimeOffset startsAt, DateTimeOffset? endsAt,
        CancellationToken cancellationToken = default)
    {
        var notice = new Notice(guidProvider.NewGuid().ToString("N"), title, html, startsAt, endsAt);
        await repository.CreateAsync(notice, cancellationToken);
        return notice;
    }

    public async Task<Notice?> UpdateAsync(string id, string title, string html, DateTimeOffset startsAt,
        DateTimeOffset? endsAt, CancellationToken cancellationToken = default)
    {
        var notice = new Notice(id, title, html, startsAt, endsAt);
        return await repository.ReplaceAsync(notice, cancellationToken) ? notice : null;
    }

    public Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default) =>
        repository.DeleteAsync(id, cancellationToken);

    public async Task<NoticeImage?> UploadImageAsync(string noticeId, string contentType, byte[] data,
        CancellationToken cancellationToken = default)
    {
        if (await repository.GetAsync(noticeId, cancellationToken) is null)
        {
            return null;
        }

        var image = new NoticeImage(guidProvider.NewGuid().ToString("N"), noticeId, contentType, data);
        await repository.AddImageAsync(image, cancellationToken);
        return image;
    }

    public Task<NoticeImage?> GetImageAsync(string noticeId, string imageId, CancellationToken cancellationToken = default) =>
        repository.GetImageAsync(noticeId, imageId, cancellationToken);

    public Task<IReadOnlySet<string>> GetImageIdsAsync(string noticeId, CancellationToken cancellationToken = default) =>
        repository.GetImageIdsAsync(noticeId, cancellationToken);
}
