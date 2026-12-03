using Microsoft.EntityFrameworkCore;
using UfgPay.WalletService.Application.Interfaces;
using UfgPay.WalletService.Application.Services;
using UfgPay.WalletService.Domain.Interfaces;
using UfgPay.WalletService.Grpc;
using UfgPay.WalletService.Infrastructure.Data;
using UfgPay.WalletService.Infrastructure.Repositories;

var builder = WebApplication.CreateBuilder(args);

var cloudRunPort = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(cloudRunPort))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{cloudRunPort}");
}

// Configuração DbContext PostgreSQL com Resiliência (Retry Automático)
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Host=localhost;Port=5434;Database=ufg_wallet_db;Username=postgres;Password=postgrespassword";

builder.Services.AddDbContext<WalletDbContext>(options =>
    options.UseNpgsql(connectionString, npgsqlOptions =>
    {
        npgsqlOptions.EnableRetryOnFailure(
            maxRetryCount: 3,
            maxRetryDelay: TimeSpan.FromSeconds(5),
            errorCodesToAdd: null);
    }));

// Injeção de Dependências seguindo SOLID (DIP / SRP)
builder.Services.AddSingleton<WalletChaosState>();
builder.Services.AddScoped<IWalletRepository, WalletRepository>();
builder.Services.AddScoped<IWalletService, WalletService>();

// gRPC
builder.Services.AddGrpc();

var app = builder.Build();

app.MapGrpcService<WalletGrpcServiceImpl>();

app.MapGet("/", () => "[UFG Pay - WalletService] Serviço gRPC de Carteira ativo e operacional.");

app.Run();
