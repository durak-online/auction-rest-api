namespace Auction.Domain.Dtos;

public sealed record UserResponseDto(Guid Id, string Username, string Role, bool IsBanned, DateTimeOffset CreatedAt);