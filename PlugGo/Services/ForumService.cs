using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

using PlugGo.Data;
using PlugGo.Models.Forum;

namespace PlugGo.Services.Forums
{
    public class ForumService : IForumService
    {
        private readonly ApplicationDbContext _db;
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<ForumService> _log;

        private static readonly string UploadRoot = "uploads/forum"; // относително към wwwroot

        public ForumService(ApplicationDbContext db, IWebHostEnvironment env, ILogger<ForumService> log)
        {
            _db = db;
            _env = env;
            _log = log;
        }

        public async Task<(IEnumerable<ForumTopic> topics, int total)> GetTopicsAsync(
            string? q, int page, int pageSize, bool includePending, CancellationToken ct)
        {
            if (page < 1) page = 1;
            if (pageSize <= 0 || pageSize > 200) pageSize = 20;

            var query = _db.ForumTopics.AsNoTracking().Where(t => !t.IsDeleted);

            if (!includePending)
                query = query.Where(t => t.IsApproved);

            if (!string.IsNullOrWhiteSpace(q))
            {
                q = q.Trim();
                query = query.Where(t =>
                    EF.Functions.Like(t.Title, $"%{q}%") ||
                    EF.Functions.Like(t.Body, $"%{q}%"));
            }

            var total = await query.CountAsync(ct);

            var topics = await query
                .OrderByDescending(t => t.LastPostUtc ?? t.CreatedUtc)
                .ThenByDescending(t => t.CreatedUtc)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(ct);

            return (topics, total);
        }

        public Task<ForumTopic?> GetTopicAsync(int id, bool includeDeleted = false, CancellationToken ct = default)
            => _db.ForumTopics
                  .Include(t => t.Posts)
                    .ThenInclude(p => p.Attachments)
                  .FirstOrDefaultAsync(t => t.Id == id && (includeDeleted || !t.IsDeleted), ct);

        public async Task<int> CreateTopicAsync(string authorId, string authorDisplay, string title, string body, CancellationToken ct)
        {
            var topic = new ForumTopic
            {
                Title = title.Trim(),
                Body = body.Trim(),
                AuthorId = authorId,
                AuthorDisplayName = authorDisplay,
                CreatedUtc = DateTime.UtcNow,
                IsApproved = false
            };

            _db.ForumTopics.Add(topic);
            await _db.SaveChangesAsync(ct);
            return topic.Id;
        }

        public async Task ApproveTopicAsync(int id, string moderatorId, CancellationToken ct)
        {
            var t = await _db.ForumTopics.FindAsync(new object?[] { id }, ct)
                    ?? throw new KeyNotFoundException($"Topic {id} not found");
            t.IsApproved = true;
            t.ApprovedUtc = DateTime.UtcNow;
            // при одобрение началният пост е „последен“
            t.LastPostUtc = t.CreatedUtc;
            await _db.SaveChangesAsync(ct);
        }

        public async Task LockTopicAsync(int id, bool isLocked, CancellationToken ct)
        {
            var t = await _db.ForumTopics.FindAsync(new object?[] { id }, ct)
                    ?? throw new KeyNotFoundException($"Topic {id} not found");
            t.IsLocked = isLocked;
            await _db.SaveChangesAsync(ct);
        }

        public async Task SoftDeleteTopicAsync(int id, CancellationToken ct)
        {
            var t = await _db.ForumTopics.FindAsync(new object?[] { id }, ct)
                    ?? throw new KeyNotFoundException($"Topic {id} not found");
            t.IsDeleted = true;
            await _db.SaveChangesAsync(ct);
        }

        public async Task<ForumPost> CreatePostAsync(
            int topicId,
            string authorId,
            string authorDisplay,
            string content,
            IEnumerable<(Stream stream, string fileName, string contentType, long size)> files,
            CancellationToken ct)
        {
            var topic = await _db.ForumTopics.FirstAsync(t => t.Id == topicId, ct);
            if (!topic.IsApproved || topic.IsLocked)
                throw new InvalidOperationException("Topic is not writable.");

            var post = new ForumPost
            {
                TopicId = topicId,
                AuthorId = authorId,
                AuthorDisplayName = authorDisplay,
                Content = content.Trim(),
                CreatedUtc = DateTime.UtcNow,
            };

            _db.ForumPosts.Add(post);
            await _db.SaveChangesAsync(ct);

            // attachments
            if (files != null)
            {
                var webRoot = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
                var targetDir = Path.Combine(webRoot, UploadRoot, topicId.ToString());
                Directory.CreateDirectory(targetDir);

                foreach (var f in files)
                {
                    if (f.size <= 0) continue;

                    var safeName = Path.GetFileName(f.fileName);
                    var idName = $"{Guid.NewGuid():N}_{safeName}";
                    var full = Path.Combine(targetDir, idName);

                    using (var outStream = File.Create(full))
                        await f.stream.CopyToAsync(outStream, ct);

                    var isImage = f.contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase);

                    _db.ForumAttachments.Add(new ForumAttachment
                    {
                        PostId = post.Id,
                        FileName = safeName,
                        StoredPath = Path.Combine(UploadRoot, topicId.ToString(), idName).Replace("\\", "/"),
                        ContentType = f.contentType,
                        SizeBytes = f.size,
                        IsImage = isImage
                    });
                }

                await _db.SaveChangesAsync(ct);
            }

            // bump темата при нов пост
            topic.PostsCount += 1;
            topic.LastPostUtc = post.CreatedUtc;
            await _db.SaveChangesAsync(ct);

            return post;
        }

        public async Task<ForumPost?> EditPostAsync(long postId, string authorId, string newContent, CancellationToken ct)
        {
            var p = await _db.ForumPosts.Include(x => x.Topic).FirstAsync(x => x.Id == postId, ct);
            if (p.AuthorId != authorId) return null;
            if (p.IsDeleted || p.Topic.IsLocked) return null;

            p.Content = newContent.Trim();
            p.EditedUtc = DateTime.UtcNow;

            // ъпдейтни „последно“ – по изискване да се мести при редакция
            p.Topic.LastPostUtc = p.EditedUtc;

            await _db.SaveChangesAsync(ct);
            return p;
        }

        public async Task DeletePostAsync(long postId, CancellationToken ct)
        {
            var p = await _db.ForumPosts.Include(x => x.Topic).FirstAsync(x => x.Id == postId, ct);
            p.IsDeleted = true;

            // пресметни броя и последното време след изтриването
            var topicId = p.TopicId;

            var remaining = _db.ForumPosts
                .Where(x => x.TopicId == topicId && !x.IsDeleted);

            p.Topic.PostsCount = await remaining.CountAsync(ct);

            var last = await remaining
                .OrderByDescending(x => x.EditedUtc ?? x.CreatedUtc)
                .Select(x => (DateTime?)(x.EditedUtc ?? x.CreatedUtc))
                .FirstOrDefaultAsync(ct);

            p.Topic.LastPostUtc = last; // може и да стане null, ако няма постове

            await _db.SaveChangesAsync(ct);
        }

        public async Task<bool> IsUserBannedAsync(string userId, CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            return await _db.ForumBans.AnyAsync(b =>
                b.UserId == userId &&
                !b.IsRevoked &&
                (b.ExpiresUtc == null || b.ExpiresUtc > now),
                ct);
        }

        public async Task BanUserAsync(string userId, DateTime? expiresUtc, string reason, string byId, CancellationToken ct)
        {
            var now = DateTime.UtcNow;

            // Ако искаме таймаут, но има активен пермабан -> грешка.
            if (expiresUtc != null)
            {
                var hasActivePermanent = await _db.ForumBans.AnyAsync(b =>
                    b.UserId == userId &&
                    !b.IsRevoked &&
                    b.ExpiresUtc == null, ct);

                if (hasActivePermanent)
                    throw new InvalidOperationException("Потребителят има активен пермабан и не може да получи таймаут.");
            }

            // Ако това е пермабан – ревокираме всички други активни банове за потребителя.
            if (expiresUtc == null)
            {
                var activeForUser = await _db.ForumBans
                    .Where(b =>
                        b.UserId == userId &&
                        !b.IsRevoked &&
                        (b.ExpiresUtc == null || b.ExpiresUtc > now))
                    .ToListAsync(ct);

                foreach (var b in activeForUser)
                    b.IsRevoked = true;
            }

            _db.ForumBans.Add(new ForumBan
            {
                UserId = userId,
                ExpiresUtc = expiresUtc,
                Reason = reason,
                IssuedById = byId,
                CreatedUtc = now
            });

            await _db.SaveChangesAsync(ct);
        }

        public async Task UnbanUserAsync(int banId, CancellationToken ct)
        {
            var b = await _db.ForumBans.FindAsync(new object?[] { banId }, ct)
                    ?? throw new KeyNotFoundException($"Ban {banId} not found");
            b.IsRevoked = true;
            await _db.SaveChangesAsync(ct);
        }
    }
}
