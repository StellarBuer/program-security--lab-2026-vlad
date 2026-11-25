using Game.Application.Common.Interfaces;
using Game.Domain.Exceptions;
using System.Net;
using System.Text.Json;

namespace Game.Api.Middleware;

/// <summary>
/// Глобальний Middleware перехоплення та стандартизації винятків.
/// Запобігає витоку системних деталей, SQL-запитів та StackTrace клієнту (STRIDE: Information Disclosure).
/// Транслює доменні винятки AGameEngineException у стандартизовані HTTP-відповіді.
/// </summary>
public class GlobalExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionHandlingMiddleware> _logger;

    public GlobalExceptionHandlingMiddleware(RequestDelegate next, ILogger<GlobalExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(
        HttpContext context,
        ISecurityAuditLogger auditLogger,
        ISecurityMonitoringService monitoringService)
    {
        try
        {
            await _next(context);
        }
        catch (AGameEngineException domainEx)
        {
            _logger.LogWarning(domainEx, "Доменний виняток [{Context}:{ErrorCode}]: {Message}",
                domainEx.ContextCode, domainEx.ErrorCode, domainEx.Message);

            var eventType = domainEx switch
            {
                LicenseViolationException    => "LICENSE_VIOLATION",
                DataIntegrityViolationException => "INTEGRITY_VIOLATION",
                ForbiddenActionException     => "ACCESS_DENIED_OBAC",
                InvalidCredentialsException  => "AUTH_LOGIN_FAILED",
                _                            => "DOMAIN_EXCEPTION"
            };

            auditLogger.LogEvent(new SecurityAuditEvent(
                EventType: eventType,
                Severity: AuditEventSeverity.Warning,
                Outcome: "FAILURE",
                Message: $"[{domainEx.ContextCode}:{domainEx.ErrorCode}] {domainEx.Message}",
                FailureReason: domainEx.ErrorCode));

            monitoringService.RecordSecurityEvent(eventType,
                context.Connection.RemoteIpAddress?.ToString(), null);

            await HandleDomainExceptionAsync(context, domainEx);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Неперехоплена системна помилка: {Message}", ex.Message);

            auditLogger.LogEvent(new SecurityAuditEvent(
                EventType: "UNHANDLED_EXCEPTION",
                Severity: AuditEventSeverity.Error,
                Outcome: "FAILURE",
                Message: ex.Message,
                FailureReason: ex.GetType().Name));

            monitoringService.RecordSecurityEvent("UNHANDLED_EXCEPTION",
                context.Connection.RemoteIpAddress?.ToString(), null);

            await HandleGenericExceptionAsync(context);
        }
    }

    private static Task HandleDomainExceptionAsync(HttpContext context, AGameEngineException ex)
    {
        context.Response.ContentType = "application/json";

        var statusCode = ex switch
        {
            LicenseViolationException => HttpStatusCode.Forbidden,                 // 403
            DataIntegrityViolationException => HttpStatusCode.UnprocessableEntity, // 422
            ForbiddenActionException => HttpStatusCode.Forbidden,                 // 403
            UserNotFoundException => HttpStatusCode.NotFound,                     // 404
            UserAlreadyExistsException => HttpStatusCode.Conflict,                // 409
            InvalidCredentialsException => HttpStatusCode.Unauthorized,           // 401
            WeakPasswordException => HttpStatusCode.BadRequest,                   // 400
            DomainValidationException => HttpStatusCode.BadRequest,               // 400
            _ => HttpStatusCode.BadRequest
        };

        context.Response.StatusCode = (int)statusCode;

        var response = new
        {
            context = ex.ContextCode,
            errorCode = ex.ErrorCode,
            message = ex.Message,
            timestamp = DateTime.UtcNow
        };

        return context.Response.WriteAsync(JsonSerializer.Serialize(response));
    }

    private static Task HandleGenericExceptionAsync(HttpContext context)
    {
        context.Response.ContentType = "application/json";
        context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;

        var response = new
        {
            context = "CORE",
            errorCode = "INTERNAL_SERVER_ERROR",
            message = "Сталася непередбачена внутрішня помилка сервера. Зверніться до адміністратора.",
            timestamp = DateTime.UtcNow
        };

        return context.Response.WriteAsync(JsonSerializer.Serialize(response));
    }
}

