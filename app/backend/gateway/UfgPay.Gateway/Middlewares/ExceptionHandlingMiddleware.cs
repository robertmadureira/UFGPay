using System.Net;
using System.Text.Json;
using Grpc.Core;
using Microsoft.Extensions.Logging;

namespace UfgPay.Gateway.Middlewares;

/// <summary>
/// Middleware global para captura, tradução de falhas gRPC (503 Service Unavailable após retries) e padronização de erros.
/// </summary>
public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (RpcException rpcEx) when (rpcEx.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded)
        {
            _logger.LogError(rpcEx,
                "[ExceptionHandlingMiddleware] Microsserviço indisponível após esgotar as tentativas automáticas de Retry ({StatusCode}): {Detail}",
                rpcEx.StatusCode, rpcEx.Status.Detail);

            await WriteJsonResponseAsync(
                context,
                HttpStatusCode.ServiceUnavailable,
                new
                {
                    sucesso = false,
                    codigo = "MICROSSERVICO_INDISPONIVEL",
                    tentativasRetry = 3,
                    mensagem = $"Serviço temporariamente indisponível mesmo após 3 tentativas automáticas de reconexão (Retry). Detalhe: {rpcEx.Status.Detail}",
                    detalhes = rpcEx.Status.Detail
                });
        }
        catch (RpcException rpcEx)
        {
            _logger.LogWarning(rpcEx, "[ExceptionHandlingMiddleware] Erro de negócio gRPC ({StatusCode})", rpcEx.StatusCode);

            var statusCode = rpcEx.StatusCode switch
            {
                StatusCode.Unauthenticated => HttpStatusCode.Unauthorized,
                StatusCode.PermissionDenied => HttpStatusCode.Forbidden,
                StatusCode.NotFound => HttpStatusCode.NotFound,
                _ => HttpStatusCode.BadRequest
            };

            await WriteJsonResponseAsync(
                context,
                statusCode,
                new
                {
                    sucesso = false,
                    mensagem = string.IsNullOrWhiteSpace(rpcEx.Status.Detail)
                        ? "Não foi possível concluir a operação solicitada."
                        : rpcEx.Status.Detail
                });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[ExceptionHandlingMiddleware] Exceção não tratada capturada");
            await WriteJsonResponseAsync(
                context,
                HttpStatusCode.InternalServerError,
                new
                {
                    sucesso = false,
                    mensagem = "Ocorreu um erro interno no servidor ao processar a requisição.",
                    detalhes = ex.Message
                });
        }
    }

    private static Task WriteJsonResponseAsync(HttpContext context, HttpStatusCode statusCode, object payload)
    {
        context.Response.ContentType = "application/json";
        context.Response.StatusCode = (int)statusCode;
        return context.Response.WriteAsync(JsonSerializer.Serialize(payload));
    }
}
