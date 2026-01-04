using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PlugGo.Models.Forum
{
    public class ForumPost
    {
        public long Id { get; set; }

        public int TopicId { get; set; }
        public ForumTopic Topic { get; set; } = default!;

        [Required] public string AuthorId { get; set; } = string.Empty;
        [MaxLength(80)] public string? AuthorDisplayName { get; set; }

        /// <summary>
        /// Оригиналното съдържание (НЕцензурирано) – използва се за динамично рендериране.
        /// </summary>
        [Required, Column(TypeName = "nvarchar(max)")]
        public string RawContent { get; set; } = string.Empty;

        /// <summary>
        /// Legacy поле (по-старите версии го ползват). Оставяме го за съвместимост,
        /// но вече реалният източник е RawContent.
        /// </summary>
        [Required, Column(TypeName = "nvarchar(max)")]
        public string Content { get; set; } = string.Empty;

        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
        public DateTime? EditedUtc { get; set; }

        public bool IsDeleted { get; set; } = false;

        public ICollection<ForumAttachment> Attachments { get; set; } = new List<ForumAttachment>();
    }
}
