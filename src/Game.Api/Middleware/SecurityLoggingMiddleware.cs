using Game.Application.Common.Interfaces;
using System.Diagnostics;

namespace Game.Api.Middleware;

/// <summary>
/// Middleware журналювання безпеки: генерація CorrelationId, вимірювання затримки,
/// аудит JWT 401 помилок та запис HTTP-метрик у ISecurityMonitoringService.
/// </summary>
public class SecurityLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<SecurityLoggingMiddleware> _logger;

    public SecurityLoggingMiddleware(RequestDelegate next, ILogger<SecurityLoggingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(
        HttpContext context,
        ISecurityAuditLogger auditLogger,
        ISecurityMonitoringService monitoringService)
    {
        // 1. Генерація CorrelationId
        var correlationId = Guid.NewGuid().ToString("N")[..16];
        context.Items["CorrelationId"] = correlationId;
        context.Response.Headers["X-Correlation-ID"] = correlationId;

        // 2. Вимірювання часу обробки запиту
        var sw = Stopwatch.StartNew();
        await _next(context);
        sw.Stop();

        var statusCode = context.Response.StatusCode;
        var durationMs = sw.Elapsed.TotalMilliseconds;
        var path = context.Request.Path.Value ?? "/";

        // 3. Аудит JWT 401 помилок
        if (statusCode == 401)
        {
            auditLogger.LogEvent(new SecurityAuditEvent(
                EventType: "JWT_AUTH_FAILED",
                Severity: AuditEventSeverity.Warning,
                Outcome: "FAILURE",
                Message: $"Автентифікація JWT не пройдена для {context.Request.Method} {path}",
                TargetResource: path));

            monitoringService.RecordSecurityEvent("JWT_AUTH_FAILED", GetClientIp(context), null);
        }

        // 4. Запис HTTP-метрик
        monitoringService.RecordHttpRequest(statusCode, durationMs, path);

        _logger.LogDebug("[REQUEST] {Method} {Path} -> {StatusCode} ({DurationMs:F1}ms) CorrelationId={CorrelationId}",
            context.Request.Method, path, statusCode, durationMs, correlationId);
    }

    private static string? GetClientIp(HttpContext context) =>
        context.Connection.RemoteIpAddress?.ToString();
}
