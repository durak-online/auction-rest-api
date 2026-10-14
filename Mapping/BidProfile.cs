using Auction.Domain.Dtos;
using Auction.Domain.Models;
using AutoMapper;

namespace Auction.Mapping;

public sealed class BidProfile : Profile
{
    public BidProfile()
    {
        CreateMap<Bid, BidResponseDto>()
            .ForCtorParam(nameof(BidResponseDto.BidId), opt => opt.MapFrom(src => src.Id))
            .ForCtorParam(nameof(BidResponseDto.LotId), opt => opt.MapFrom(src => src.LotId))
            .ForCtorParam(nameof(BidResponseDto.Status), opt => opt.MapFrom(src => src.Status));
    }
}
