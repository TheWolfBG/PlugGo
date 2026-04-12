using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using PlugGo.Models.Forum;
using PlugGo.Services.Forums;
using PlugGo.Tests.Common;
using Xunit;

namespace PlugGo.Tests.Services
{
    public class ForumServiceTests
    {
        [Fact]
        public async Task CreateTopicAsync_CreatesTopic_WithRawBodyAndBody()
        {
            using var db = TestDbFactory.CreateDbContext();
            var service = new ForumService(db, NullLogger<ForumService>.Instance);

            var topicId = await service.CreateTopicAsync(
                "user1",
                "User One",
                " Test title ",
                " Test body ",
                CancellationToken.None);

            var topic = await db.ForumTopics.FindAsync(topicId);

            Assert.NotNull(topic);
            Assert.Equal("Test title", topic!.Title);
            Assert.Equal("Test body", topic.Body);
            Assert.Equal("Test body", topic.RawBody);
            Assert.False(topic.IsApproved);
        }

        [Fact]
        public async Task GetTopicsAsync_WhenIncludePendingIsFalse_ReturnsOnlyApprovedTopics()
        {
            using var db = TestDbFactory.CreateDbContext();
            db.ForumTopics.AddRange(
                new ForumTopic
                {
                    Title = "Approved topic",
                    Body = "Body",
                    RawBody = "Body",
                    AuthorId = "u1",
                    IsApproved = true,
                    CreatedUtc = DateTime.UtcNow
                },
                new ForumTopic
                {
                    Title = "Pending topic",
                    Body = "Body",
                    RawBody = "Body",
                    AuthorId = "u2",
                    IsApproved = false,
                    CreatedUtc = DateTime.UtcNow
                });
            await db.SaveChangesAsync();

            var service = new ForumService(db, NullLogger<ForumService>.Instance);

            var (topics, total) = await service.GetTopicsAsync(
                null,
                1,
                20,
                includePending: false,
                CancellationToken.None);

            Assert.Equal(1, total);
            Assert.Single(topics);
            Assert.Equal("Approved topic", topics.First().Title);
        }

        [Fact]
        public async Task GetTopicsAsync_WhenPageAndPageSizeAreInvalid_NormalizesThem()
        {
            using var db = TestDbFactory.CreateDbContext();

            for (int i = 1; i <= 30; i++)
            {
                db.ForumTopics.Add(new ForumTopic
                {
                    Title = $"Topic {i}",
                    Body = "Body",
                    RawBody = "Body",
                    AuthorId = "u",
                    IsApproved = true,
                    CreatedUtc = DateTime.UtcNow.AddMinutes(-i)
                });
            }

            await db.SaveChangesAsync();

            var service = new ForumService(db, NullLogger<ForumService>.Instance);

            var (topics, total) = await service.GetTopicsAsync(
                null,
                0,
                0,
                includePending: true,
                CancellationToken.None);

            Assert.Equal(30, total);
            Assert.Equal(20, topics.Count());
        }

        [Fact]
        public async Task ApproveTopicAsync_SetsApprovedFlagsAndLastPostUtc()
        {
            using var db = TestDbFactory.CreateDbContext();
            var createdUtc = DateTime.UtcNow.AddHours(-1);

            var topic = new ForumTopic
            {
                Title = "Topic",
                Body = "Body",
                RawBody = "Body",
                AuthorId = "u1",
                CreatedUtc = createdUtc,
                IsApproved = false
            };

            db.ForumTopics.Add(topic);
            await db.SaveChangesAsync();

            var service = new ForumService(db, NullLogger<ForumService>.Instance);

            await service.ApproveTopicAsync(topic.Id, "moderator1", CancellationToken.None);

            var refreshed = await db.ForumTopics.FindAsync(topic.Id);

            Assert.NotNull(refreshed);
            Assert.True(refreshed!.IsApproved);
            Assert.NotNull(refreshed.ApprovedUtc);
            Assert.Equal(createdUtc, refreshed.LastPostUtc);
        }

        [Fact]
        public async Task LockTopicAsync_ChangesLockState()
        {
            using var db = TestDbFactory.CreateDbContext();

            var topic = new ForumTopic
            {
                Title = "Topic",
                Body = "Body",
                RawBody = "Body",
                AuthorId = "u1",
                IsApproved = true
            };

            db.ForumTopics.Add(topic);
            await db.SaveChangesAsync();

            var service = new ForumService(db, NullLogger<ForumService>.Instance);

            await service.LockTopicAsync(topic.Id, true, CancellationToken.None);

            var refreshed = await db.ForumTopics.FindAsync(topic.Id);
            Assert.True(refreshed!.IsLocked);
        }

        [Fact]
        public async Task SoftDeleteTopicAsync_MarksTopicAsDeleted()
        {
            using var db = TestDbFactory.CreateDbContext();

            var topic = new ForumTopic
            {
                Title = "Topic",
                Body = "Body",
                RawBody = "Body",
                AuthorId = "u1",
                IsApproved = true
            };

            db.ForumTopics.Add(topic);
            await db.SaveChangesAsync();

            var service = new ForumService(db, NullLogger<ForumService>.Instance);

            await service.SoftDeleteTopicAsync(topic.Id, CancellationToken.None);

            var refreshed = await db.ForumTopics.FindAsync(topic.Id);
            Assert.True(refreshed!.IsDeleted);
        }

        [Fact]
        public async Task GetTopicAsync_WhenIncludeDeletedIsFalse_DoesNotReturnDeletedTopic()
        {
            using var db = TestDbFactory.CreateDbContext();

            var topic = new ForumTopic
            {
                Title = "Deleted",
                Body = "Body",
                RawBody = "Body",
                AuthorId = "u1",
                IsDeleted = true
            };

            db.ForumTopics.Add(topic);
            await db.SaveChangesAsync();

            var service = new ForumService(db, NullLogger<ForumService>.Instance);

            var result = await service.GetTopicAsync(topic.Id, includeDeleted: false, ct: CancellationToken.None);

            Assert.Null(result);
        }

        [Fact]
        public async Task CreatePostAsync_CreatesPost_Attachments_AndUpdatesTopicCounters()
        {
            using var db = TestDbFactory.CreateDbContext();

            var topic = new ForumTopic
            {
                Title = "Topic",
                Body = "Body",
                RawBody = "Body",
                AuthorId = "u1",
                IsApproved = true,
                IsLocked = false,
                CreatedUtc = DateTime.UtcNow.AddHours(-1)
            };

            db.ForumTopics.Add(topic);
            await db.SaveChangesAsync();

            var service = new ForumService(db, NullLogger<ForumService>.Instance);

            using var stream = new MemoryStream(new byte[] { 1, 2, 3, 4 });

            var post = await service.CreatePostAsync(
                topic.Id,
                "user2",
                "User Two",
                " Hello forum ",
                new[]
                {
                    ((Stream)stream, "test.png", "image/png", 4L)
                },
                CancellationToken.None);

            var dbPost = await db.ForumPosts.FindAsync(post.Id);
            var dbAttachment = db.ForumAttachments.SingleOrDefault(a => a.PostId == post.Id);
            var dbTopic = await db.ForumTopics.FindAsync(topic.Id);

            Assert.NotNull(dbPost);
            Assert.Equal("Hello forum", dbPost!.Content);
            Assert.Equal("Hello forum", dbPost.RawContent);

            Assert.NotNull(dbAttachment);
            Assert.Equal("test.png", dbAttachment!.FileName);
            Assert.Equal("image/png", dbAttachment.ContentType);
            Assert.True(dbAttachment.IsImage);
            Assert.Equal(4, dbAttachment.SizeBytes);

            Assert.NotNull(dbTopic);
            Assert.Equal(1, dbTopic!.PostsCount);
            Assert.NotNull(dbTopic.LastPostUtc);
        }

        [Fact]
        public async Task CreatePostAsync_WhenTopicIsNotApproved_Throws()
        {
            using var db = TestDbFactory.CreateDbContext();

            var topic = new ForumTopic
            {
                Title = "Topic",
                Body = "Body",
                RawBody = "Body",
                AuthorId = "u1",
                IsApproved = false,
                IsLocked = false
            };

            db.ForumTopics.Add(topic);
            await db.SaveChangesAsync();

            var service = new ForumService(db, NullLogger<ForumService>.Instance);

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.CreatePostAsync(
                    topic.Id,
                    "user2",
                    "User Two",
                    "Content",
                    Array.Empty<(Stream stream, string fileName, string contentType, long size)>(),
                    CancellationToken.None));
        }

        [Fact]
        public async Task EditPostAsync_WhenAuthorMatches_UpdatesContentAndEditedUtc()
        {
            using var db = TestDbFactory.CreateDbContext();

            var topic = new ForumTopic
            {
                Title = "Topic",
                Body = "Body",
                RawBody = "Body",
                AuthorId = "u1",
                IsApproved = true,
                IsLocked = false,
                LastPostUtc = DateTime.UtcNow.AddHours(-3)
            };

            db.ForumTopics.Add(topic);
            await db.SaveChangesAsync();

            var post = new ForumPost
            {
                TopicId = topic.Id,
                AuthorId = "author1",
                AuthorDisplayName = "Author",
                Content = "Old content",
                RawContent = "Old content",
                CreatedUtc = DateTime.UtcNow.AddHours(-2),
                Topic = topic
            };

            db.ForumPosts.Add(post);
            await db.SaveChangesAsync();

            var service = new ForumService(db, NullLogger<ForumService>.Instance);

            var result = await service.EditPostAsync(post.Id, "author1", " New content ", CancellationToken.None);

            Assert.NotNull(result);
            Assert.Equal("New content", result!.Content);
            Assert.Equal("New content", result.RawContent);
            Assert.NotNull(result.EditedUtc);

            var dbTopic = await db.ForumTopics.FindAsync(topic.Id);
            Assert.Equal(result.EditedUtc, dbTopic!.LastPostUtc);
        }

        [Fact]
        public async Task EditPostAsync_WhenAuthorDoesNotMatch_ReturnsNull()
        {
            using var db = TestDbFactory.CreateDbContext();

            var topic = new ForumTopic
            {
                Title = "Topic",
                Body = "Body",
                RawBody = "Body",
                AuthorId = "u1",
                IsApproved = true,
                IsLocked = false
            };

            db.ForumTopics.Add(topic);
            await db.SaveChangesAsync();

            var post = new ForumPost
            {
                TopicId = topic.Id,
                AuthorId = "author1",
                Content = "Old content",
                RawContent = "Old content",
                Topic = topic
            };

            db.ForumPosts.Add(post);
            await db.SaveChangesAsync();

            var service = new ForumService(db, NullLogger<ForumService>.Instance);

            var result = await service.EditPostAsync(post.Id, "another-user", "New content", CancellationToken.None);

            Assert.Null(result);
        }

        [Fact]
        public async Task DeletePostAsync_MarksPostDeleted_AndRecalculatesTopicStats()
        {
            using var db = TestDbFactory.CreateDbContext();

            var topic = new ForumTopic
            {
                Title = "Topic",
                Body = "Body",
                RawBody = "Body",
                AuthorId = "u1",
                IsApproved = true,
                IsLocked = false
            };

            db.ForumTopics.Add(topic);
            await db.SaveChangesAsync();

            var olderPost = new ForumPost
            {
                TopicId = topic.Id,
                AuthorId = "u2",
                Content = "Older",
                RawContent = "Older",
                CreatedUtc = DateTime.UtcNow.AddHours(-2)
            };

            var newerPost = new ForumPost
            {
                TopicId = topic.Id,
                AuthorId = "u3",
                Content = "Newer",
                RawContent = "Newer",
                CreatedUtc = DateTime.UtcNow.AddHours(-1)
            };

            db.ForumPosts.AddRange(olderPost, newerPost);
            await db.SaveChangesAsync();

            topic.PostsCount = 2;
            topic.LastPostUtc = newerPost.CreatedUtc;
            await db.SaveChangesAsync();

            var service = new ForumService(db, NullLogger<ForumService>.Instance);

            await service.DeletePostAsync(newerPost.Id, CancellationToken.None);

            var deletedPost = await db.ForumPosts.FindAsync(newerPost.Id);
            var dbTopic = await db.ForumTopics.FindAsync(topic.Id);

            Assert.True(deletedPost!.IsDeleted);
            Assert.Equal(1, dbTopic!.PostsCount);
            Assert.Equal(olderPost.CreatedUtc, dbTopic.LastPostUtc);
        }

        [Fact]
        public async Task IsUserBannedAsync_ReturnsTrue_ForActiveTemporaryBan()
        {
            using var db = TestDbFactory.CreateDbContext();

            db.ForumBans.Add(new ForumBan
            {
                UserId = "user1",
                IssuedById = "mod1",
                ExpiresUtc = DateTime.UtcNow.AddDays(1),
                IsRevoked = false
            });

            await db.SaveChangesAsync();

            var service = new ForumService(db, NullLogger<ForumService>.Instance);

            var result = await service.IsUserBannedAsync("user1", CancellationToken.None);

            Assert.True(result);
        }

        [Fact]
        public async Task BanUserAsync_WhenTemporaryBanButPermanentExists_Throws()
        {
            using var db = TestDbFactory.CreateDbContext();

            db.ForumBans.Add(new ForumBan
            {
                UserId = "user1",
                IssuedById = "mod1",
                ExpiresUtc = null,
                IsRevoked = false
            });

            await db.SaveChangesAsync();

            var service = new ForumService(db, NullLogger<ForumService>.Instance);

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.BanUserAsync(
                    "user1",
                    DateTime.UtcNow.AddHours(2),
                    "timeout",
                    "mod2",
                    CancellationToken.None));
        }

        [Fact]
        public async Task BanUserAsync_WhenPermanentBanIsCreated_RevokesOtherActiveBans()
        {
            using var db = TestDbFactory.CreateDbContext();

            db.ForumBans.Add(new ForumBan
            {
                UserId = "user1",
                IssuedById = "mod1",
                ExpiresUtc = DateTime.UtcNow.AddDays(1),
                IsRevoked = false
            });

            await db.SaveChangesAsync();

            var service = new ForumService(db, NullLogger<ForumService>.Instance);

            await service.BanUserAsync("user1", null, "permaban", "mod2", CancellationToken.None);

            var bans = db.ForumBans.Where(x => x.UserId == "user1").OrderBy(x => x.Id).ToList();

            Assert.Equal(2, bans.Count);
            Assert.True(bans[0].IsRevoked);
            Assert.Null(bans[1].ExpiresUtc);
            Assert.False(bans[1].IsRevoked);
        }

        [Fact]
        public async Task UnbanUserAsync_RevokesSpecifiedBan()
        {
            using var db = TestDbFactory.CreateDbContext();

            var ban = new ForumBan
            {
                UserId = "user1",
                IssuedById = "mod1",
                ExpiresUtc = DateTime.UtcNow.AddDays(1),
                IsRevoked = false
            };

            db.ForumBans.Add(ban);
            await db.SaveChangesAsync();

            var service = new ForumService(db, NullLogger<ForumService>.Instance);

            await service.UnbanUserAsync(ban.Id, CancellationToken.None);

            var dbBan = await db.ForumBans.FindAsync(ban.Id);

            Assert.True(dbBan!.IsRevoked);
        }
    }
}