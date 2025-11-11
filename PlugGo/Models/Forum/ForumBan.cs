using System.ComponentModel.DataAnnotations;

namespace PlugGo.Models.Forum
{
    public class ForumBan
    {
        public int Id { get; set; }
        [Required] public string UserId { get; set; } = string.Empty;
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
        public DateTime? ExpiresUtc { get; set; } // null = перманентно
        [MaxLength(240)] public string? Reason { get; set; }
        [Required] public string IssuedById { get; set; } = string.Empty;
        public bool IsRevoked { get; set; } = false;
    }
}
