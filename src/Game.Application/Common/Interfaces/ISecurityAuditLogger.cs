namespace Game.Application.Common.Interfaces;

/// <summary>
/// Стандартизовані рівні важливості подій аудиту та безпеки.
/// </summary>
public enum AuditEventSeverity
{
    Debug = 0,
    Information = 1,
    Warning = 2,
    Error = 3,
    Critical = 4
}

/// <summary>
/// Структурована модель події аудиту безпеки для фіксації суб'єкта, характеру, часу та результату операції.
/// </summary>
public sealed record SecurityAuditEvent(
    string EventType,
    AuditEventSeverity Severity,
    string Outcome,
    string Message,
    Guid? ActorUserId = null,
    string? ActorRole = null,
    string? MaskedEmail = null,
    string? TargetResource = null,
    string? FailureReason = null,
    IReadOnlyDictionary<string, object?>? Metadata = null);

/// <summary>
/// Порт структурованого аудиту подій безпеки та критичних бізнес-операцій.
/// </summary>
public interface ISecurityAuditLogger
{
    void LogEvent(SecurityAuditEvent auditEvent);
}
