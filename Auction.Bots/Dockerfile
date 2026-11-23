FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["Auction.Bots/Auction.Bots.csproj", "Auction.Bots/"]
COPY ["Auction.Domain/Auction.Domain.csproj", "Auction.Domain/"]
COPY ["Auction.Contracts/Auction.Contracts.csproj", "Auction.Contracts/"]

RUN dotnet restore "Auction.Bots/Auction.Bots.csproj"

COPY . .
WORKDIR "/src/Auction.Bots"
RUN dotnet publish "Auction.Bots.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/runtime:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Auction.Bots.dll"]