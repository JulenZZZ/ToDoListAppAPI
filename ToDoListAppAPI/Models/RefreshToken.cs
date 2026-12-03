namespace ToDoListAppAPI.Models
{
    /// <summary>
    /// A long-lived session. Only a SHA-256 hash of the token is stored, so a copy of the
    /// database cannot be used to sign in. Each use replaces it with a new one.
    /// </summary>
    public class RefreshToken
    {
        public int Id { get; set; }
        public required string UserId { get; set; }
        public required string TokenHash { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime ExpiresAt { get; set; }
        public DateTime? RevokedAt { get; set; }

        public bool IsActive(DateTime now) => RevokedAt == null && ExpiresAt > now;
    }
}
