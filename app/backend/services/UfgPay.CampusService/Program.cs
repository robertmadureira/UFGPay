using Grpc.Core;
using Grpc.Net.Client.Configuration;
using Microsoft.EntityFrameworkCore;
using UfgPay.CampusService.Application.Interfaces;
using UfgPay.CampusService.Application.Services;
using UfgPay.CampusService.Domain.Interfaces;
using UfgPay.CampusService.Grpc;
using UfgPay.CampusService.Infrastructure.Data;
using UfgPay.CampusService.Infrastructure.Repositories;
using UfgPay.WalletService.Grpc;

var builder = WebApplication.CreateBuilder(args);

var cloudRunPort = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(cloudRunPort))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{cloudRunPort}");
}

// Configuração DbContext PostgreSQL com Resiliência (Retry Automático)
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Host=localhost;Port=5435;Database=ufg_campus_db;Username=postgres;Password=postgrespassword";

builder.Services.AddDbContext<CampusDbContext>(options =>
    options.UseNpgsql(connectionString, npgsqlOptions =>
    {
        npgsqlOptions.EnableRetryOnFailure(
            maxRetryCount: 3,
            maxRetryDelay: TimeSpan.FromSeconds(5),
            errorCodesToAdd: null);
    }));

// Política de Retry Automático gRPC para chamadas Inter-Serviços (CampusService -> WalletService)
var grpcRetryMethodConfig = new MethodConfig
{
    Names = { MethodName.Default },
    RetryPolicy = new RetryPolicy
    {
        MaxAttempts = 3,
        InitialBackoff = TimeSpan.FromMilliseconds(400),
        MaxBackoff = TimeSpan.FromSeconds(2),
        BackoffMultiplier = 2.0,
        RetryableStatusCodes = { StatusCode.Unavailable, StatusCode.DeadlineExceeded }
    }
};

var walletServiceUrl = builder.Configuration["Services:WalletService"] ?? "http://localhost:5002";

builder.Services.AddGrpcClient<WalletGrpcService.WalletGrpcServiceClient>(o =>
{
    o.Address = new Uri(walletServiceUrl);
})
.ConfigureChannel(channelOptions =>
{
    channelOptions.ServiceConfig = new ServiceConfig { MethodConfigs = { grpcRetryMethodConfig } };
});

// Injeção de Dependências seguindo SOLID (DIP / SRP)
builder.Services.AddSingleton<CampusChaosState>();
builder.Services.AddScoped<ICampusRepository, CampusRepository>();
builder.Services.AddScoped<ICampusService, CampusService>();

// gRPC
builder.Services.AddGrpc();

var app = builder.Build();

app.MapGrpcService<CampusGrpcServiceImpl>();

app.MapGet("/", () => "[UFG Pay - CampusService] Serviço gRPC de Catálogo e Vouchers ativo e operacional.");

app.Run();
