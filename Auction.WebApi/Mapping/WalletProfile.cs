using AutoMapper;
using Auction.Domain.Dtos;
using Auction.Domain.Models;

namespace Auction.WebApi.Mapping;

public sealed class WalletProfile : Profile
{
    public WalletProfile()
    {
        CreateMap<Wallet, WalletResponseDto>()
            .ForCtorParam(nameof(WalletResponseDto.UserId), o => o.MapFrom(s => s.UserId))
            .ForCtorParam(nameof(WalletResponseDto.AvailableBalance), o => o.MapFrom(s => s.AvailableBalance))
            .ForCtorParam(nameof(WalletResponseDto.ReservedBalance), o => o.MapFrom(s => s.ReservedBalance))
            .ForCtorParam(nameof(WalletResponseDto.TotalBalance), o => o.MapFrom(s => s.AvailableBalance + s.ReservedBalance));

        CreateMap<WalletReport, WalletReportResponseDto>()
            .ForCtorParam(nameof(WalletReportResponseDto.Id), o => o.MapFrom(s => s.Id))
            .ForCtorParam(nameof(WalletReportResponseDto.Status), o => o.MapFrom(s => s.Status))
            .ForCtorParam(nameof(WalletReportResponseDto.Content), o => o.MapFrom(s => s.CsvContent))
            .ForCtorParam(nameof(WalletReportResponseDto.ErrorMessage), o => o.MapFrom(s => s.ErrorMessage));
    }
}
