using PlugGo.Models.Forum;

namespace PlugGo.Services
{
    public interface ForumService
    {
        Task<(IEnumerable<ForumTopic> topics, int total)> GetTopicsAsync(string? q, int page, int pageSize, bool includePending, CancellationToken ct);
        Task<ForumTopic?> GetTopicAsync(int id, bool includeDeleted = false, CancellationToken ct = default);
        Task<int> CreateTopicAsync(string authorId, string authorDisplay, string title, string body, CancellationToken ct);
        Task ApproveTopicAsync(int id, string moderatorId, CancellationToken ct);
        Task LockTopicAsync(int id, bool isLocked, CancellationToken ct);
        Task SoftDeleteTopicAsync(int id, CancellationToken ct);
        Task<ForumPost> CreatePostAsync(int topicId, string authorId, string authorDisplay, string content, IEnumerable<(Stream stream, string fileName, string contentType, long size)> files, CancellationToken ct);
        Task<ForumPost?> EditPostAsync(long postId, string authorId, string newContent, CancellationToken ct);
        Task DeletePostAsync(long postId, CancellationToken ct);
        Task<bool> IsUserBannedAsync(string userId, CancellationToken ct);
        Task BanUserAsync(string userId, DateTime? expiresUtc, string reason, string byId, CancellationToken ct);
        Task UnbanUserAsync(int banId, CancellationToken ct);
    }
}
