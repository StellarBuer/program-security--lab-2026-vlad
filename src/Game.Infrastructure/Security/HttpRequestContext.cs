using Game.Application.Common.Interfaces;
using Microsoft.AspNetCore.Http;

namespace Game.Infrastructure.Security;

/// <summary>
/// Реалізація порту контексту мережевого запиту на базі IHttpContextAccessor.
/// Забезпечує доступ до CorrelationId, IP-адреси, User-Agent та маршруту запиту для кореляції подій.
/// </summary>
public sealed class HttpRequestContext : IRequestContext
{
    public const string CorrelationIdItemKey = "CorrelationId";

    private readonly IHttpContextAccessor _httpContextAccessor;

    public HttpRequestContext(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public string CorrelationId
    {
        get
        {
            var httpContext = _httpContextAccessor.HttpContext;
            if (httpContext is null)
            {
                return "system";
            }

            if (httpContext.Items.TryGetValue(CorrelationIdItemKey, out var value)
                && value is string correlationId
                && !string.IsNullOrWhiteSpace(correlationId))
            {
                return correlationId;
            }

            return httpContext.TraceIdentifier;
        }
    }

    public string? ClientIp =>
        _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

    public string? UserAgent =>
        _httpContextAccessor.HttpContext?.Request.Headers["User-Agent"].ToString();

    public string? HttpMethod =>
        _httpContextAccessor.HttpContext?.Request.Method;

    public string? RequestPath =>
        _httpContextAccessor.HttpContext?.Request.Path.Value;
}
