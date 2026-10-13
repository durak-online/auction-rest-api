namespace Auction.Domain.Dtos;

public sealed record CreateLotDto(string Title, decimal StartPrice, int DurationSeconds);
