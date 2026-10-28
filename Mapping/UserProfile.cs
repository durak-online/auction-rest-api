using Auction.Domain.Dtos;
using Auction.Domain.Models;
using AutoMapper;

namespace Auction.Mapping;

public sealed class UserProfile : Profile
{
    public UserProfile()
    {
        CreateMap<User, UserResponseDto>();
    }
}