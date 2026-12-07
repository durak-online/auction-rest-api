FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["Auction.WebApi/Auction.WebApi.csproj", "Auction.WebApi/"]
COPY ["Auction.Domain/Auction.Domain.csproj", "Auction.Domain/"]
COPY ["Auction.Infrastructure/Auction.Infrastructure.csproj", "Auction.Infrastructure/"]
COPY ["Auction.Contracts/Auction.Contracts.csproj", "Auction.Contracts/"]
COPY ["Auction.Observability/Auction.Observability.csproj", "Auction.Observability/"]
COPY ["Directory.Packages.props", "./"]

RUN dotnet restore "Auction.WebApi/Auction.WebApi.csproj"

COPY . .
WORKDIR "/src/Auction.WebApi"
RUN dotnet publish "Auction.WebApi.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
ENV ASPNETCORE_HTTP_PORTS=80
EXPOSE 80
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Auction.WebApi.dll"]