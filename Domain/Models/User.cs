namespace Auction.Domain.Models;

public class User
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Username { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public Role Role { get; set; } = Role.User; 
    public bool IsBanned { get; set; } = false;
}