using Auction.Domain.Dtos;
using Auction.Domain.Models;
using AutoMapper;

namespace Auction.WebApi.Mapping;

public sealed class BidProfile : Profile
{
    public BidProfile()
    {
        CreateMap<Bid, BidResponseDto>()
            .ForCtorParam(nameof(BidResponseDto.BidId), opt => opt.MapFrom(src => src.Id))
            .ForCtorParam(nameof(BidResponseDto.LotId), opt => opt.MapFrom(src => src.LotId))
            .ForCtorParam(nameof(BidResponseDto.Amount), opt => opt.MapFrom(src => src.Amount))
            .ForCtorParam(nameof(BidResponseDto.Username), opt => opt.MapFrom(src => src.User != null ? src.User.Username : "Неизвестно"))
            .ForCtorParam(nameof(BidResponseDto.PlacedAt), opt => opt.MapFrom(src => src.PlacedAt))
            .ForCtorParam(nameof(BidResponseDto.Status), opt => opt.MapFrom(src => src.Status));
    }
}
