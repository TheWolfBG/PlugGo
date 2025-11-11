// Services/Forum/IForumService.cs
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using PlugGo.Models.Forum;

namespace PlugGo.Services.Forums
{
    /// Домейн интерфейс за форум модула – теми, постове, модерация и забрани.
    public interface IForumService
    {
        // ---- Теми ----
        Task<(IEnumerable<ForumTopic> topics, int total)> GetTopicsAsync(
            string? q, int page, int pageSize, bool includePending, CancellationToken ct);

        Task<ForumTopic?> GetTopicAsync(
            int id, bool includeDeleted = false, CancellationToken ct = default);

        Task<int> CreateTopicAsync(
            string authorId, string authorDisplay, string title, string body, CancellationToken ct);

        Task ApproveTopicAsync(int id, string moderatorId, CancellationToken ct);

        Task LockTopicAsync(int id, bool isLocked, CancellationToken ct);

        Task SoftDeleteTopicAsync(int id, CancellationToken ct);

        // ---- Постове ----
        Task<ForumPost> CreatePostAsync(
            int topicId,
            string authorId,
            string authorDisplay,
            string content,
            IEnumerable<(Stream stream, string fileName, string contentType, long size)> files,
            CancellationToken ct);

        /// Редактира съдържанието на пост (само авторът). Връща null при липса на права/заключена тема/изтрит пост.
        Task<ForumPost?> EditPostAsync(long postId, string authorId, string newContent, CancellationToken ct);

        /// Меко изтриване на пост – само мод/админ.
        Task DeletePostAsync(long postId, CancellationToken ct);

        // ---- Банове ----
        /// Проверка за бан (перманентен или временен).
        Task<bool> IsUserBannedAsync(string userId, CancellationToken ct);

        /// Бан до дата (null = перманентен).
        Task BanUserAsync(string userId, DateTime? expiresUtc, string reason, string byId, CancellationToken ct);

        /// Ревокира бан.
        Task UnbanUserAsync(int banId, CancellationToken ct);
    }
}
