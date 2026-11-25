namespace Game.Application.Common.Interfaces;

/// <summary>
/// Порт контексту поточного мережевого запиту для кореляції подій між шарами системи.
/// </summary>
public interface IRequestContext
{
    string CorrelationId { get; }
    string? ClientIp { get; }
    string? UserAgent { get; }
    string? HttpMethod { get; }
    string? RequestPath { get; }
}
