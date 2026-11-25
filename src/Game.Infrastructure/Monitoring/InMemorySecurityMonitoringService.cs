using Game.Application.Common.Interfaces;
using Game.Application.Monitoring.DTOs;

namespace Game.Infrastructure.Monitoring;

/// <summary>
/// Реалізація моніторингу безпеки в оперативній пам'яті з потокобезпечними лічильниками
/// та ковзним вікном виявлення аномалій (brute-force, access anomaly, error spike).
/// </summary>
public sealed class InMemorySecurityMonitoringService : ISecurityMonitoringService
{
    private readonly MonitoringOptions _options;
    private readonly DateTime _startedAt = DateTime.UtcNow;

    // --- HTTP метрики ---
    private long _totalRequests;
    private long _status2xx;
    private long _status4xx;
    private long _status5xx;
    private long _totalLatencyMsLong;

    // --- Security event counters ---
    private long _authLoginSuccess;
    private long _authLoginFailed;
    private long _authRegisterSuccess;
    private long _authRegisterRejected;
    private long _accessDeniedRbac;
    private long _accessDeniedObac;
    private long _jwtAuthFailed;
    private long _integrityViolation;
    private long _licenseViolation;
    private long _unhandledException;

    // --- Sliding window для ковзного аналізу ---
    private readonly Dictionary<string, Queue<DateTime>> _loginFailsByIp = new();
    private readonly Dictionary<string, Queue<DateTime>> _accessDeniedByKey = new();
    private readonly Queue<DateTime> _errorSpike5xx = new();

    // --- Алерти ---
    private readonly List<MonitoringAlertDto> _recentAlerts = new();
    private readonly object _syncLock = new();

    public InMemorySecurityMonitoringService(MonitoringOptions options)
    {
        _options = options;
    }

    public void RecordHttpRequest(int statusCode, double durationMs, string path)
    {
        Interlocked.Increment(ref _totalRequests);
        Interlocked.Add(ref _totalLatencyMsLong, (long)durationMs);

        if (statusCode is >= 200 and < 300)
            Interlocked.Increment(ref _status2xx);
        else if (statusCode is >= 400 and < 500)
            Interlocked.Increment(ref _status4xx);
        else if (statusCode >= 500)
            Interlocked.Increment(ref _status5xx);
    }

    public IReadOnlyList<MonitoringAlertDto> RecordSecurityEvent(string eventType, string? clientIp, string? actorKey)
    {
        var now = DateTime.UtcNow;
        var alerts = new List<MonitoringAlertDto>();

        switch (eventType)
        {
            case "AUTH_LOGIN_FAILED":
                Interlocked.Increment(ref _authLoginFailed);
                CheckBruteForce(clientIp, now, alerts);
                break;

            case "AUTH_LOGIN_SUCCESS":
                Interlocked.Increment(ref _authLoginSuccess);
                break;

            case "AUTH_REGISTER_SUCCESS":
                Interlocked.Increment(ref _authRegisterSuccess);
                break;

            case "AUTH_REGISTER_REJECTED":
                Interlocked.Increment(ref _authRegisterRejected);
                break;

            case "ACCESS_DENIED_RBAC":
                Interlocked.Increment(ref _accessDeniedRbac);
                CheckAccessAnomaly(actorKey ?? clientIp, clientIp, now, alerts);
                break;

            case "ACCESS_DENIED_OBAC":
                Interlocked.Increment(ref _accessDeniedObac);
                CheckAccessAnomaly(actorKey ?? clientIp, clientIp, now, alerts);
                break;

            case "JWT_AUTH_FAILED":
                Interlocked.Increment(ref _jwtAuthFailed);
                break;

            case "INTEGRITY_VIOLATION":
                Interlocked.Increment(ref _integrityViolation);
                break;

            case "LICENSE_VIOLATION":
                Interlocked.Increment(ref _licenseViolation);
                break;

            case "UNHANDLED_EXCEPTION":
                Interlocked.Increment(ref _unhandledException);
                CheckErrorSpike(clientIp, now, alerts);
                break;
        }

        return alerts.AsReadOnly();
    }

    public MonitoringSnapshotDto GetSnapshot(bool databaseHealthy, double? dbCheckDurationMs)
    {
        lock (_syncLock)
        {
            var now = DateTime.UtcNow;
            var total = Interlocked.Read(ref _totalRequests);
            var totalLatency = Interlocked.Read(ref _totalLatencyMsLong);
            var avgLatency = total > 0 ? (double)totalLatency / total : 0.0;

            return new MonitoringSnapshotDto(
                CapturedAtUtc: now,
                ServiceStartedAtUtc: _startedAt,
                UptimeSeconds: (long)(now - _startedAt).TotalSeconds,
                DatabaseHealthy: databaseHealthy,
                DatabaseCheckDurationMs: dbCheckDurationMs,
                TotalRequests: total,
                Status2xxCount: Interlocked.Read(ref _status2xx),
                Status4xxCount: Interlocked.Read(ref _status4xx),
                Status5xxCount: Interlocked.Read(ref _status5xx),
                AverageLatencyMs: avgLatency,
                AuthRegisterSuccessCount: Interlocked.Read(ref _authRegisterSuccess),
                AuthRegisterRejectedCount: Interlocked.Read(ref _authRegisterRejected),
                AuthLoginSuccessCount: Interlocked.Read(ref _authLoginSuccess),
                AuthLoginFailedCount: Interlocked.Read(ref _authLoginFailed),
                AccessDeniedRbacCount: Interlocked.Read(ref _accessDeniedRbac),
                AccessDeniedObacCount: Interlocked.Read(ref _accessDeniedObac),
                JwtAuthFailedCount: Interlocked.Read(ref _jwtAuthFailed),
                IntegrityViolationCount: Interlocked.Read(ref _integrityViolation),
                LicenseViolationCount: Interlocked.Read(ref _licenseViolation),
                UnhandledExceptionCount: Interlocked.Read(ref _unhandledException),
                RecentAlerts: _recentAlerts.TakeLast(20).ToList().AsReadOnly());
        }
    }

    // ---------------------------------------------------------------------------
    // Sliding-window helpers
    // ---------------------------------------------------------------------------

    private void CheckBruteForce(string? clientIp, DateTime now, List<MonitoringAlertDto> alerts)
    {
        if (clientIp is null) return;
        lock (_syncLock)
        {
            if (!_loginFailsByIp.TryGetValue(clientIp, out var q))
                _loginFailsByIp[clientIp] = q = new Queue<DateTime>();
            q.Enqueue(now);
            PurgeOlder(q, now, _options.BruteForceWindowSeconds);
            if (q.Count >= _options.BruteForceThreshold)
            {
                var alert = MakeAlert("CRITICAL", "BRUTE_FORCE_SUSPECTED",
                    $"Виявлено {q.Count} невдалих спроб входу з IP {clientIp} за {_options.BruteForceWindowSeconds}с.",
                    clientIp, q.Count, _options.BruteForceThreshold, _options.BruteForceWindowSeconds);
                _recentAlerts.Add(alert);
                alerts.Add(alert);
            }
        }
    }

    private void CheckAccessAnomaly(string? key, string? clientIp, DateTime now, List<MonitoringAlertDto> alerts)
    {
        if (key is null) return;
        lock (_syncLock)
        {
            if (!_accessDeniedByKey.TryGetValue(key, out var q))
                _accessDeniedByKey[key] = q = new Queue<DateTime>();
            q.Enqueue(now);
            PurgeOlder(q, now, _options.AccessAnomalyWindowSeconds);
            if (q.Count >= _options.AccessAnomalyThreshold)
            {
                var alert = MakeAlert("WARNING", "ACCESS_ANOMALY",
                    $"Виявлено {q.Count} відмов у доступі для '{key}' за {_options.AccessAnomalyWindowSeconds}с.",
                    clientIp, q.Count, _options.AccessAnomalyThreshold, _options.AccessAnomalyWindowSeconds);
                _recentAlerts.Add(alert);
                alerts.Add(alert);
            }
        }
    }

    private void CheckErrorSpike(string? clientIp, DateTime now, List<MonitoringAlertDto> alerts)
    {
        lock (_syncLock)
        {
            _errorSpike5xx.Enqueue(now);
            PurgeOlder(_errorSpike5xx, now, _options.ErrorSpikeWindowSeconds);
            if (_errorSpike5xx.Count >= _options.ErrorSpikeThreshold)
            {
                var alert = MakeAlert("WARNING", "ERROR_SPIKE",
                    $"Виявлено {_errorSpike5xx.Count} внутрішніх помилок сервера за {_options.ErrorSpikeWindowSeconds}с.",
                    clientIp, _errorSpike5xx.Count, _options.ErrorSpikeThreshold, _options.ErrorSpikeWindowSeconds);
                _recentAlerts.Add(alert);
                alerts.Add(alert);
            }
        }
    }

    private static void PurgeOlder(Queue<DateTime> q, DateTime now, int windowSeconds)
    {
        var cutoff = now.AddSeconds(-windowSeconds);
        while (q.Count > 0 && q.Peek() < cutoff)
            q.Dequeue();
    }

    private static MonitoringAlertDto MakeAlert(
        string severity, string ruleCode, string description,
        string? sourceIp, int observed, int threshold, int windowSeconds) =>
        new(
            AlertId: Guid.NewGuid().ToString("N")[..12],
            TimestampUtc: DateTime.UtcNow,
            Severity: severity,
            RuleCode: ruleCode,
            Description: description,
            SourceIp: sourceIp,
            ObservedCount: observed,
            Threshold: threshold,
            WindowSeconds: windowSeconds);
}
