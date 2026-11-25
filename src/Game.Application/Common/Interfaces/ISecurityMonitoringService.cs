using Game.Application.Monitoring.DTOs;

namespace Game.Application.Common.Interfaces;

/// <summary>
/// Порт сервісу оперативного моніторингу показників працездатності та безпеки системи.
/// </summary>
public interface ISecurityMonitoringService
{
    void RecordHttpRequest(int statusCode, double durationMs, string path);
    IReadOnlyList<MonitoringAlertDto> RecordSecurityEvent(string eventType, string? clientIp, string? actorKey);
    MonitoringSnapshotDto GetSnapshot(bool databaseHealthy, double? dbCheckDurationMs);
}
