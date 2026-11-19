using Auction.Domain.Dtos;
using Auction.Domain.Models;
using AutoMapper;

namespace Auction.WebApi.Mapping;

public sealed class LotProfile : Profile
{
    public LotProfile()
    {
        CreateMap<Lot, LotResponseDto>()
            .ForCtorParam(nameof(LotResponseDto.Id), opt => opt.MapFrom(src => src.Id))
            .ForCtorParam(nameof(LotResponseDto.Title), opt => opt.MapFrom(src => src.Title))
            .ForCtorParam(nameof(LotResponseDto.StartPrice), opt => opt.MapFrom(src => src.StartPrice))
            .ForCtorParam(nameof(LotResponseDto.CurrentPrice), opt => opt.MapFrom(src => src.CurrentPrice))
            .ForCtorParam(nameof(LotResponseDto.LeaderUserId), opt => opt.MapFrom(src => src.LeaderUserId))
            .ForCtorParam(nameof(LotResponseDto.CreatedAt), opt => opt.MapFrom(src => src.CreatedAt))
            .ForCtorParam(nameof(LotResponseDto.EndsAt), opt => opt.MapFrom(src => src.EndsAt))
            .ForCtorParam(nameof(LotResponseDto.Status), opt => opt.MapFrom(src => src.Status))
            .ForCtorParam(nameof(LotResponseDto.LeaderUsername),
                opt => opt.MapFrom(src => src.LeaderUser != null ? src.LeaderUser.Username : null))
            .ForCtorParam(nameof(LotResponseDto.CreatorUserId), opt => opt.MapFrom(src => src.CreatorUserId))
            .ForCtorParam(nameof(LotResponseDto.CreatorUsername), 
                opt => opt.MapFrom(src => src.CreatorUser != null ? src.CreatorUser.Username : null));
    }
}