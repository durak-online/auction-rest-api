using System.Net.Http.Headers;
using System.Net.Http.Json;
using Auction.Domain.Dtos;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;
using Auction.WebApi.Controllers;

namespace Auction.Tests.Integration;

public sealed class IntegrationTestEnvironment : IAsyncDisposable
{
    private readonly PostgreSqlContainer postgres = new PostgreSqlBuilder()
        .WithImage("postgres:18-alpine")
        .Build();

    private readonly RabbitMqContainer rabbitMq = new RabbitMqBuilder()
        .WithImage("rabbitmq:3-management-alpine")
        .WithUsername("guest")
        .WithPassword("guest")
        .Build();

    private readonly Dictionary<string, string?> savedEnv = new();
    public WebApplicationFactory<LotsController> Factory { get; private set; } = null!; //LotsController потому что не придумал другого решения конфликта programm

    public string PostgresConnectionString => postgres.GetConnectionString();
    public string RabbitMqConnectionString => rabbitMq.GetConnectionString();

    public async Task StartAsync()
    {
        await Task.WhenAll(postgres.StartAsync(), rabbitMq.StartAsync());
        
        SetEnv("ConnectionStrings__Postgres", postgres.GetConnectionString());
        SetEnv("RabbitMq__Host", rabbitMq.Hostname);
        SetEnv("RabbitMq__Port", rabbitMq.GetMappedPublicPort(5672).ToString());
        SetEnv("RabbitMq__User", "guest");
        SetEnv("RabbitMq__Password", "guest");
        SetEnv("Jwt__SecretKey", "integration-test-super-secret-key-at-least-32-chars");
        SetEnv("Jwt__Issuer", "AuctionTestIssuer");
        SetEnv("Jwt__Audience", "AuctionTestAudience");
        SetEnv("Jwt__ExpirationHours", "2");
        SetEnv("AdminPassword", "admin123");
        SetEnv("Telemetry__JsonLogs", "false");

        Factory = new WebApplicationFactory<LotsController>();
        using var client = Factory.CreateClient();
        await client.GetAsync("/health");
    }

    public HttpClient CreateClient() => Factory.CreateClient();

    public async Task<AuthResponse> RegisterAndAuthorizeAsync(HttpClient client, string username, string password = "password123")
    {
        var resp = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest(username, password));
        resp.EnsureSuccessStatusCode();
        var auth = (await resp.Content.ReadFromJsonAsync<AuthResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return auth;
    }

    public async Task<AuthResponse> LoginAndAuthorizeAsync(HttpClient client, string username, string password)
    {
        var resp = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(username, password));
        resp.EnsureSuccessStatusCode();
        var auth = (await resp.Content.ReadFromJsonAsync<AuthResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return auth;
    }

    private void SetEnv(string key, string value)
    {
        if (!savedEnv.ContainsKey(key))
            savedEnv[key] = Environment.GetEnvironmentVariable(key);
        Environment.SetEnvironmentVariable(key, value);
    }

    public async ValueTask DisposeAsync()
    {
        if (Factory is not null)
            await Factory.DisposeAsync();

        await Task.WhenAll(postgres.DisposeAsync().AsTask(), rabbitMq.DisposeAsync().AsTask());

        foreach (var (key, oldVal) in savedEnv)
            Environment.SetEnvironmentVariable(key, oldVal);
    }
}