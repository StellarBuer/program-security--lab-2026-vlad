namespace Game.Application.Monitoring.DTOs;

/// <summary>
/// Сповіщення системи моніторингу про перевищення порогового значення або виявлення аномальної активності.
/// </summary>
public sealed record MonitoringAlertDto(
    string AlertId,
    DateTime TimestampUtc,
    string Severity,
    string RuleCode,
    string Description,
    string? SourceIp,
    int ObservedCount,
    int Threshold,
    int WindowSeconds);

/// <summary>
/// Зведений знімок показників стану та безпеки системи.
/// </summary>
public sealed record MonitoringSnapshotDto(
    DateTime CapturedAtUtc,
    DateTime ServiceStartedAtUtc,
    long UptimeSeconds,
    bool DatabaseHealthy,
    double? DatabaseCheckDurationMs,
    long TotalRequests,
    long Status2xxCount,
    long Status4xxCount,
    long Status5xxCount,
    double AverageLatencyMs,
    long AuthRegisterSuccessCount,
    long AuthRegisterRejectedCount,
    long AuthLoginSuccessCount,
    long AuthLoginFailedCount,
    long AccessDeniedRbacCount,
    long AccessDeniedObacCount,
    long JwtAuthFailedCount,
    long IntegrityViolationCount,
    long LicenseViolationCount,
    long UnhandledExceptionCount,
    IReadOnlyList<MonitoringAlertDto> RecentAlerts);
