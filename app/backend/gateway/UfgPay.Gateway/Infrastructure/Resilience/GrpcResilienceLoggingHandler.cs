using System.Diagnostics;

namespace UfgPay.Gateway.Infrastructure.Resilience;

/// <summary>
/// Intercepta chamadas HTTP/2 do cliente gRPC para registrar nos logs do Cloud Run
/// cada tentativa de envio e eventuais retentativas automáticas (Retries) por indisponibilidade.
/// </summary>
public class GrpcResilienceLoggingHandler : DelegatingHandler
{
    private readonly ILogger<GrpcResilienceLoggingHandler> _logger;

    public GrpcResilienceLoggingHandler(ILogger<GrpcResilienceLoggingHandler> logger)
    {
        _logger = logger;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var sw = Stopwatch.StartNew();
        var target = request.RequestUri?.ToString() ?? "unknown-grpc-endpoint";

        try
        {
            var response = await base.SendAsync(request, cancellationToken);
            sw.Stop();

            if (response.Headers.TryGetValues("grpc-status", out var statuses))
            {
                var status = statuses.FirstOrDefault();
                if (status == "14" || status == "4")
                {
                    _logger.LogWarning(
                        "[Resiliência gRPC] Falha transitória detectada (grpc-status={Status}) em {Target} após {ElapsedMs}ms. Política de Retry Automático avaliará nova tentativa.",
                        status, target, sw.ElapsedMilliseconds);
                }
            }

            return response;
        }
        catch (Exception ex)
        {
            sw.Stop();
            _logger.LogWarning(ex,
                "[Resiliência gRPC] Erro de transporte ao chamar {Target} após {ElapsedMs}ms. Acionando política de Retry Automático se aplicável.",
                target, sw.ElapsedMilliseconds);
            throw;
        }
    }
}
