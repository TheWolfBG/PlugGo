using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using PlugGo.Data;
using PlugGo.Models.Forum;
using PlugGo.Services.Forums;
using Xunit;

namespace PlugGo.Tests.Services
{
    public class ForumServiceAdditionalTests
    {
        [Fact]
        public async Task GetTopicsAsync_NormalizesInvalidPageAndPageSize()
        {
            using var db = CreateDbContext();
            var service = CreateService(db);

            for (int i = 1; i <= 25; i++)
            {
                db.ForumTopics.Add(new ForumTopic
                {
                    Id = i,
                    Title = $"Topic {i}",
                    Body = $"Body {i}",
                    RawBody = $"Raw {i}",
                    AuthorId = "u1",
                    AuthorDisplayName = "User",
                    CreatedUtc = DateTime.UtcNow.AddMinutes(-i),
                    IsApproved = true,
                    IsDeleted = false
                });
            }

            await db.SaveChangesAsync();

            var (topics, total) = await service.GetTopicsAsync(null, 0, 999, false, CancellationToken.None);

            Assert.Equal(25, total);
            Assert.Equal(20, topics.Count());
        }

        [Fact]
        public async Task GetTopicsAsync_WhenIncludePendingFalse_ExcludesPendingTopics()
        {
            using var db = CreateDbContext();
            var service = CreateService(db);

            db.ForumTopics.AddRange(
                new ForumTopic
                {
                    Id = 1,
                    Title = "Approved",
                    Body = "Body",
                    RawBody = "Body",
                    AuthorId = "u1",
                    AuthorDisplayName = "User",
                    CreatedUtc = DateTime.UtcNow,
                    IsApproved = true,
                    IsDeleted = false
                },
                new ForumTopic
                {
                    Id = 2,
                    Title = "Pending",
                    Body = "Body",
                    RawBody = "Body",
                    AuthorId = "u1",
                    AuthorDisplayName = "User",
                    CreatedUtc = DateTime.UtcNow.AddMinutes(-1),
                    IsApproved = false,
                    IsDeleted = false
                });

            await db.SaveChangesAsync();

            var (topics, total) = await service.GetTopicsAsync(null, 1, 20, false, CancellationToken.None);

            Assert.Single(topics);
            Assert.Equal(1, total);
            Assert.Equal("Approved", topics.Single().Title);
        }

        [Fact]
        public async Task GetTopicsAsync_SearchesInTitleBodyAndRawBody()
        {
            using var db = CreateDbContext();
            var service = CreateService(db);

            db.ForumTopics.AddRange(
                new ForumTopic
                {
                    Id = 1,
                    Title = "No match",
                    Body = "Nothing",
                    RawBody = "Hidden keyword",
                    AuthorId = "u1",
                    AuthorDisplayName = "User",
                    CreatedUtc = DateTime.UtcNow,
                    IsApproved = true,
                    IsDeleted = false
                },
                new ForumTopic
                {
                    Id = 2,
                    Title = "Another",
                    Body = "Nope",
                    RawBody = "Nope",
                    AuthorId = "u1",
                    AuthorDisplayName = "User",
                    CreatedUtc = DateTime.UtcNow.AddMinutes(-1),
                    IsApproved = true,
                    IsDeleted = false
                });

            await db.SaveChangesAsync();

            var (topics, total) = await service.GetTopicsAsync(" keyword ", 1, 20, true, CancellationToken.None);

            Assert.Single(topics);
            Assert.Equal(1, total);
            Assert.Equal(1, topics.Single().Id);
        }

        [Fact]
        public async Task ApproveTopicAsync_WhenTopicMissing_Throws()
        {
            using var db = CreateDbContext();
            var service = CreateService(db);

            await Assert.ThrowsAsync<KeyNotFoundException>(() =>
                service.ApproveTopicAsync(999, "mod-1", CancellationToken.None));
        }

        [Fact]
        public async Task LockTopicAsync_WhenTopicMissing_Throws()
        {
            using var db = CreateDbContext();
            var service = CreateService(db);

            await Assert.ThrowsAsync<KeyNotFoundException>(() =>
                service.LockTopicAsync(999, true, CancellationToken.None));
        }

        [Fact]
        public async Task SoftDeleteTopicAsync_WhenTopicMissing_Throws()
        {
            using var db = CreateDbContext();
            var service = CreateService(db);

            await Assert.ThrowsAsync<KeyNotFoundException>(() =>
                service.SoftDeleteTopicAsync(999, CancellationToken.None));
        }

        [Fact]
        public async Task CreatePostAsync_WhenTopicNotApproved_Throws()
        {
            using var db = CreateDbContext();
            var service = CreateService(db);

            db.ForumTopics.Add(new ForumTopic
            {
                Id = 1,
                Title = "Pending",
                Body = "Body",
                RawBody = "Body",
                AuthorId = "u1",
                AuthorDisplayName = "User",
                CreatedUtc = DateTime.UtcNow,
                IsApproved = false,
                IsLocked = false
            });

            await db.SaveChangesAsync();

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.CreatePostAsync(1, "u1", "User", "hello", Array.Empty<(Stream, string, string, long)>(), CancellationToken.None));
        }

        [Fact]
        public async Task CreatePostAsync_WhenTopicLocked_Throws()
        {
            using var db = CreateDbContext();
            var service = CreateService(db);

            db.ForumTopics.Add(new ForumTopic
            {
                Id = 1,
                Title = "Locked",
                Body = "Body",
                RawBody = "Body",
                AuthorId = "u1",
                AuthorDisplayName = "User",
                CreatedUtc = DateTime.UtcNow,
                IsApproved = true,
                IsLocked = true
            });

            await db.SaveChangesAsync();

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.CreatePostAsync(1, "u1", "User", "hello", Array.Empty<(Stream, string, string, long)>(), CancellationToken.None));
        }

        [Fact]
        public async Task CreatePostAsync_TrimContent_SavesAttachments_AndUpdatesTopicStats()
        {
            using var db = CreateDbContext();
            var service = CreateService(db);

            db.ForumTopics.Add(new ForumTopic
            {
                Id = 1,
                Title = "Approved",
                Body = "Body",
                RawBody = "Body",
                AuthorId = "u1",
                AuthorDisplayName = "User",
                CreatedUtc = DateTime.UtcNow.AddHours(-1),
                IsApproved = true,
                IsLocked = false,
                PostsCount = 0
            });

            await db.SaveChangesAsync();

            var files = new List<(Stream stream, string fileName, string contentType, long size)>
            {
                (new MemoryStream(new byte[] { 1, 2, 3 }), "../photo.png", "image/png", 3),
                (new MemoryStream(new byte[] { 4, 5 }), "doc.txt", "text/plain", 2),
                (new MemoryStream(Array.Empty<byte>()), "skip.bin", "application/octet-stream", 0)
            };

            var post = await service.CreatePostAsync(1, "u2", "Poster", "  hello world  ", files, CancellationToken.None);

            Assert.Equal("hello world", post.Content);
            Assert.Equal("hello world", post.RawContent);

            var savedPost = await db.ForumPosts.SingleAsync();
            Assert.Equal("hello world", savedPost.Content);

            var attachments = await db.ForumAttachments.OrderBy(x => x.Id).ToListAsync();
            Assert.Equal(2, attachments.Count);
            Assert.Equal("photo.png", attachments[0].FileName);
            Assert.True(attachments[0].IsImage);
            Assert.Equal("doc.txt", attachments[1].FileName);
            Assert.False(attachments[1].IsImage);

            var topic = await db.ForumTopics.SingleAsync();
            Assert.Equal(1, topic.PostsCount);
            Assert.NotNull(topic.LastPostUtc);
        }

        [Fact]
        public async Task EditPostAsync_WhenAuthorMismatch_ReturnsNull()
        {
            using var db = CreateDbContext();
            var service = CreateService(db);

            var topic = new ForumTopic
            {
                Id = 1,
                Title = "Topic",
                Body = "Body",
                RawBody = "Body",
                AuthorId = "u1",
                AuthorDisplayName = "User",
                CreatedUtc = DateTime.UtcNow,
                IsApproved = true,
                IsLocked = false
            };

            db.ForumTopics.Add(topic);
            db.ForumPosts.Add(new ForumPost
            {
                Id = 1,
                TopicId = 1,
                Topic = topic,
                AuthorId = "owner",
                AuthorDisplayName = "Owner",
                Content = "old",
                RawContent = "old",
                CreatedUtc = DateTime.UtcNow
            });

            await db.SaveChangesAsync();

            var result = await service.EditPostAsync(1, "other-user", "new", CancellationToken.None);

            Assert.Null(result);
        }

        [Fact]
        public async Task EditPostAsync_WhenDeletedOrLocked_ReturnsNull()
        {
            using var db = CreateDbContext();
            var service = CreateService(db);

            var lockedTopic = new ForumTopic
            {
                Id = 1,
                Title = "Locked",
                Body = "Body",
                RawBody = "Body",
                AuthorId = "u1",
                AuthorDisplayName = "User",
                CreatedUtc = DateTime.UtcNow,
                IsApproved = true,
                IsLocked = true
            };

            db.ForumTopics.Add(lockedTopic);
            db.ForumPosts.Add(new ForumPost
            {
                Id = 1,
                TopicId = 1,
                Topic = lockedTopic,
                AuthorId = "owner",
                AuthorDisplayName = "Owner",
                Content = "old",
                RawContent = "old",
                CreatedUtc = DateTime.UtcNow
            });

            await db.SaveChangesAsync();

            var result = await service.EditPostAsync(1, "owner", "new", CancellationToken.None);

            Assert.Null(result);
        }

        [Fact]
        public async Task EditPostAsync_WhenValid_UpdatesPostAndTopic()
        {
            using var db = CreateDbContext();
            var service = CreateService(db);

            var topic = new ForumTopic
            {
                Id = 1,
                Title = "Topic",
                Body = "Body",
                RawBody = "Body",
                AuthorId = "u1",
                AuthorDisplayName = "User",
                CreatedUtc = DateTime.UtcNow.AddHours(-2),
                IsApproved = true,
                IsLocked = false
            };

            db.ForumTopics.Add(topic);
            db.ForumPosts.Add(new ForumPost
            {
                Id = 1,
                TopicId = 1,
                Topic = topic,
                AuthorId = "owner",
                AuthorDisplayName = "Owner",
                Content = "old",
                RawContent = "old",
                CreatedUtc = DateTime.UtcNow.AddHours(-1)
            });

            await db.SaveChangesAsync();

            var result = await service.EditPostAsync(1, "owner", "  new content  ", CancellationToken.None);

            Assert.NotNull(result);
            Assert.Equal("new content", result!.Content);
            Assert.Equal("new content", result.RawContent);
            Assert.NotNull(result.EditedUtc);

            var savedTopic = await db.ForumTopics.SingleAsync();
            Assert.Equal(result.EditedUtc, savedTopic.LastPostUtc);
        }

        [Fact]
        public async Task DeletePostAsync_RecomputesPostsCountAndLastPostUtc()
        {
            using var db = CreateDbContext();
            var service = CreateService(db);

            var topic = new ForumTopic
            {
                Id = 1,
                Title = "Topic",
                Body = "Body",
                RawBody = "Body",
                AuthorId = "u1",
                AuthorDisplayName = "User",
                CreatedUtc = DateTime.UtcNow.AddDays(-1),
                IsApproved = true,
                PostsCount = 3
            };

            var p1 = new ForumPost
            {
                Id = 1,
                TopicId = 1,
                Topic = topic,
                AuthorId = "u1",
                AuthorDisplayName = "User",
                Content = "1",
                RawContent = "1",
                CreatedUtc = DateTime.UtcNow.AddHours(-3)
            };

            var p2 = new ForumPost
            {
                Id = 2,
                TopicId = 1,
                Topic = topic,
                AuthorId = "u1",
                AuthorDisplayName = "User",
                Content = "2",
                RawContent = "2",
                CreatedUtc = DateTime.UtcNow.AddHours(-2),
                EditedUtc = DateTime.UtcNow.AddHours(-1)
            };

            var p3 = new ForumPost
            {
                Id = 3,
                TopicId = 1,
                Topic = topic,
                AuthorId = "u1",
                AuthorDisplayName = "User",
                Content = "3",
                RawContent = "3",
                CreatedUtc = DateTime.UtcNow.AddHours(-4)
            };

            db.ForumTopics.Add(topic);
            db.ForumPosts.AddRange(p1, p2, p3);
            await db.SaveChangesAsync();

            await service.DeletePostAsync(2, CancellationToken.None);

            var deleted = await db.ForumPosts.FirstAsync(x => x.Id == 2);
            Assert.True(deleted.IsDeleted);

            var savedTopic = await db.ForumTopics.SingleAsync();
            Assert.Equal(2, savedTopic.PostsCount);
            Assert.Equal(p1.CreatedUtc > p3.CreatedUtc ? p1.CreatedUtc : p3.CreatedUtc, savedTopic.LastPostUtc);
        }

        [Fact]
        public async Task BanUserAsync_TemporaryBan_WhenActivePermanentExists_Throws()
        {
            using var db = CreateDbContext();
            var service = CreateService(db);

            db.ForumBans.Add(new ForumBan
            {
                Id = 1,
                UserId = "u1",
                ExpiresUtc = null,
                IsRevoked = false,
                CreatedUtc = DateTime.UtcNow.AddHours(-1),
                Reason = "perm",
                IssuedById = "mod"
            });

            await db.SaveChangesAsync();

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.BanUserAsync("u1", DateTime.UtcNow.AddHours(5), "temp", "mod", CancellationToken.None));
        }

        [Fact]
        public async Task BanUserAsync_PermanentBan_RevokesOtherActiveBans()
        {
            using var db = CreateDbContext();
            var service = CreateService(db);

            db.ForumBans.AddRange(
                new ForumBan
                {
                    Id = 1,
                    UserId = "u1",
                    ExpiresUtc = DateTime.UtcNow.AddHours(5),
                    IsRevoked = false,
                    CreatedUtc = DateTime.UtcNow.AddHours(-2),
                    Reason = "temp",
                    IssuedById = "mod"
                },
                new ForumBan
                {
                    Id = 2,
                    UserId = "u1",
                    ExpiresUtc = DateTime.UtcNow.AddHours(-1),
                    IsRevoked = false,
                    CreatedUtc = DateTime.UtcNow.AddHours(-10),
                    Reason = "expired",
                    IssuedById = "mod"
                });

            await db.SaveChangesAsync();

            await service.BanUserAsync("u1", null, "perm", "mod2", CancellationToken.None);

            var bans = await db.ForumBans.OrderBy(x => x.Id).ToListAsync();
            Assert.True(bans[0].IsRevoked);
            Assert.False(bans[1].IsRevoked);

            var newBan = bans.Last();
            Assert.Equal("u1", newBan.UserId);
            Assert.Null(newBan.ExpiresUtc);
            Assert.Equal("perm", newBan.Reason);
            Assert.Equal("mod2", newBan.IssuedById);
        }

        [Fact]
        public async Task UnbanUserAsync_WhenBanMissing_Throws()
        {
            using var db = CreateDbContext();
            var service = CreateService(db);

            await Assert.ThrowsAsync<KeyNotFoundException>(() =>
                service.UnbanUserAsync(999, CancellationToken.None));
        }

        [Fact]
        public async Task UnbanUserAsync_WhenBanExists_RevokesIt()
        {
            using var db = CreateDbContext();
            var service = CreateService(db);

            db.ForumBans.Add(new ForumBan
            {
                Id = 1,
                UserId = "u1",
                ExpiresUtc = null,
                IsRevoked = false,
                CreatedUtc = DateTime.UtcNow,
                Reason = "perm",
                IssuedById = "mod"
            });

            await db.SaveChangesAsync();

            await service.UnbanUserAsync(1, CancellationToken.None);

            var ban = await db.ForumBans.SingleAsync();
            Assert.True(ban.IsRevoked);
        }

        private static ForumService CreateService(ApplicationDbContext db)
        {
            return new ForumService(db, Mock.Of<ILogger<ForumService>>());
        }

        private static ApplicationDbContext CreateDbContext()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            return new ApplicationDbContext(options);
        }
    }
}