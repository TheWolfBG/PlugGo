using System.ComponentModel.DataAnnotations;

namespace PlugGo.Models.Forum
{
    public class ForumAttachment
    {
        public long Id { get; set; }
        public long PostId { get; set; }
        public ForumPost Post { get; set; } = default!;
        [Required, MaxLength(260)] public string FileName { get; set; } = string.Empty;
        [Required, MaxLength(260)] public string StoredPath { get; set; } = string.Empty; // относителен към wwwroot/uploads/forum
        [Required, MaxLength(128)] public string ContentType { get; set; } = string.Empty;
        public long SizeBytes { get; set; }
        public DateTime UploadedUtc { get; set; } = DateTime.UtcNow;
        public bool IsImage { get; set; }
    }
}
