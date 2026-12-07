FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["Auction.Bots/Auction.Bots.csproj", "Auction.Bots/"]
COPY ["Auction.Domain/Auction.Domain.csproj", "Auction.Domain/"]
COPY ["Auction.Infrastructure/Auction.Infrastructure.csproj", "Auction.Infrastructure/"]
COPY ["Auction.Contracts/Auction.Contracts.csproj", "Auction.Contracts/"]
COPY ["Auction.Observability/Auction.Observability.csproj", "Auction.Observability/"]
COPY ["Directory.Packages.props", "./"]

RUN dotnet restore "Auction.Bots/Auction.Bots.csproj"

COPY . .
WORKDIR "/src/Auction.Bots"
RUN dotnet publish "Auction.Bots.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=80
EXPOSE 80
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Auction.Bots.dll"]