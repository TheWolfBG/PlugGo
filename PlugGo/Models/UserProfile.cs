namespace PlugGo.Models
{
    public class UserProfile
    {
        public int Id { get; set; }
        public string ApplicationUserId { get; set; } = default!;
        public string? FullName { get; set; }
        public string? Phone { get; set; }
        public string? CarModel { get; set; }
    }
}
