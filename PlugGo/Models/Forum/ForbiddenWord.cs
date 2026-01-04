using System;
using System.ComponentModel.DataAnnotations;

namespace PlugGo.Models.Forum
{
    public class ForbiddenWord
    {
        public int Id { get; set; }

        [Required]
        [StringLength(80)]
        public string Word { get; set; } = string.Empty;

        // Ако е true -> цензурира само като отделна дума (word boundary)
        public bool MatchWholeWord { get; set; } = true;

        // Ако е true -> case-insensitive
        public bool IgnoreCase { get; set; } = true;

        // Active / Disabled
        public bool IsActive { get; set; } = true;

        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    }
}
