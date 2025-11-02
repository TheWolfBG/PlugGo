namespace PlugGo.Models
{
    public class AppAsset
    {
        public int Id { get; set; }

        public string Key { get; set; } = default!;

        public string FileName { get; set; } = default!;
        public string ContentType { get; set; } = "image/png";

        public byte[] Data { get; set; } = Array.Empty<byte>();

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }
}
