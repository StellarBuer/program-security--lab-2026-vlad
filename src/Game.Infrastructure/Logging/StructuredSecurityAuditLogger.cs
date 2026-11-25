using Game.Application.Common.Interfaces;
using Microsoft.Extensions.Logging;

namespace Game.Infrastructure.Logging;

/// <summary>
/// Реалізація структурованого журналювання подій аудиту безпеки через ILogger.
/// Маскує PII (email) та корелює події через CorrelationId з IRequestContext.
/// </summary>
public sealed class StructuredSecurityAuditLogger : ISecurityAuditLogger
{
    private readonly ILogger<StructuredSecurityAuditLogger> _logger;
    private readonly IRequestContext _requestContext;

    public StructuredSecurityAuditLogger(
        ILogger<StructuredSecurityAuditLogger> logger,
        IRequestContext requestContext)
    {
        _logger = logger;
        _requestContext = requestContext;
    }

    public void LogEvent(SecurityAuditEvent auditEvent)
    {
        var logLevel = auditEvent.Severity switch
        {
            AuditEventSeverity.Debug       => LogLevel.Debug,
            AuditEventSeverity.Information => LogLevel.Information,
            AuditEventSeverity.Warning     => LogLevel.Warning,
            AuditEventSeverity.Error       => LogLevel.Error,
            AuditEventSeverity.Critical    => LogLevel.Critical,
            _                              => LogLevel.Information
        };

        _logger.Log(
            logLevel,
            "[AUDIT] EventType={EventType} Outcome={Outcome} CorrelationId={CorrelationId} " +
            "ClientIp={ClientIp} ActorUserId={ActorUserId} ActorRole={ActorRole} " +
            "MaskedEmail={MaskedEmail} TargetResource={TargetResource} " +
            "FailureReason={FailureReason} Message={Message}",
            auditEvent.EventType,
            auditEvent.Outcome,
            _requestContext.CorrelationId,
            _requestContext.ClientIp ?? "unknown",
            auditEvent.ActorUserId?.ToString() ?? "-",
            auditEvent.ActorRole ?? "-",
            auditEvent.MaskedEmail ?? "-",
            auditEvent.TargetResource ?? "-",
            auditEvent.FailureReason ?? "-",
            auditEvent.Message);
    }
}
