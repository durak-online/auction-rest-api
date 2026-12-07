FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["Auction.Worker/Auction.Worker.csproj", "Auction.Worker/"]
COPY ["Auction.Domain/Auction.Domain.csproj", "Auction.Domain/"]
COPY ["Auction.Infrastructure/Auction.Infrastructure.csproj", "Auction.Infrastructure/"]
COPY ["Auction.Contracts/Auction.Contracts.csproj", "Auction.Contracts/"]
COPY ["Auction.Observability/Auction.Observability.csproj", "Auction.Observability/"]
COPY ["Directory.Packages.props", "./"]

RUN dotnet restore "Auction.Worker/Auction.Worker.csproj"

COPY . .
WORKDIR "/src/Auction.Worker"
RUN dotnet publish "Auction.Worker.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
ENV ASPNETCORE_HTTP_PORTS=80
EXPOSE 80
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Auction.Worker.dll"] 