using Microsoft.EntityFrameworkCore;
using UfgPay.UserService.Application.Interfaces;
using UfgPay.UserService.Application.Services;
using UfgPay.UserService.Domain.Interfaces;
using UfgPay.UserService.Grpc;
using UfgPay.UserService.Infrastructure.Data;
using UfgPay.UserService.Infrastructure.Repositories;
using UfgPay.UserService.Infrastructure.Security;

var builder = WebApplication.CreateBuilder(args);

var cloudRunPort = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(cloudRunPort))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{cloudRunPort}");
}

// Configuração do DbContext PostgreSQL com Resiliência (Retry Automático)
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Host=localhost;Port=5433;Database=ufg_user_db;Username=postgres;Password=postgrespassword";

builder.Services.AddDbContext<UserDbContext>(options =>
    options.UseNpgsql(connectionString, npgsqlOptions =>
    {
        npgsqlOptions.EnableRetryOnFailure(
            maxRetryCount: 3,
            maxRetryDelay: TimeSpan.FromSeconds(5),
            errorCodesToAdd: null);
    }));

// Injeção de Dependências seguindo SOLID (DIP / SRP)
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddSingleton<IPasswordHasher, PasswordHasher>();
builder.Services.AddScoped<IUserService, UserService>();

// Serviços gRPC
builder.Services.AddGrpc();

var app = builder.Build();

app.MapGrpcService<UserGrpcServiceImpl>();

app.MapGet("/", () => "[UFG Pay - UserService] Serviço gRPC ativo e operacional.");

app.Run();
