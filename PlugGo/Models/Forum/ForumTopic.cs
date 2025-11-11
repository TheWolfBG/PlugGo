using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PlugGo.Models.Forum
{
    public class ForumTopic
    {
        public int Id { get; set; }
        [Required, MaxLength(160)] public string Title { get; set; } = string.Empty;
        [Required, Column(TypeName = "nvarchar(max)")]
        public string Body { get; set; } = string.Empty;
        [Required] public string AuthorId { get; set; } = string.Empty;
        [MaxLength(80)] public string? AuthorDisplayName { get; set; }
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
        public DateTime? ApprovedUtc { get; set; }
        public bool IsApproved { get; set; } = false;
        public bool IsLocked { get; set; } = false;
        public bool IsDeleted { get; set; } = false;
        public int PostsCount { get; set; } = 0;
        public DateTime? LastPostUtc { get; set; }
        public ICollection<ForumPost> Posts { get; set; } = new List<ForumPost>();
    }
}
