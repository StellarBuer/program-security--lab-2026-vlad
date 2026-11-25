namespace Game.Infrastructure.Monitoring;

/// <summary>
/// Конфігурація порогових значень та вікон спостереження для системи базового моніторингу.
/// </summary>
public sealed class MonitoringOptions
{
    /// <summary>Розмір ковзного вікна для виявлення brute-force (секунди).</summary>
    public int BruteForceWindowSeconds { get; set; } = 60;

    /// <summary>Мінімальна кількість невдалих входів за вікно для тригера BRUTE_FORCE_SUSPECTED.</summary>
    public int BruteForceThreshold { get; set; } = 5;

    /// <summary>Розмір ковзного вікна для виявлення ACCESS_ANOMALY (секунди).</summary>
    public int AccessAnomalyWindowSeconds { get; set; } = 60;

    /// <summary>Мінімальна кількість відмов у доступі за вікно для тригера ACCESS_ANOMALY.</summary>
    public int AccessAnomalyThreshold { get; set; } = 5;

    /// <summary>Розмір ковзного вікна для виявлення ERROR_SPIKE (секунди).</summary>
    public int ErrorSpikeWindowSeconds { get; set; } = 60;

    /// <summary>Мінімальна кількість 5xx помилок за вікно для тригера ERROR_SPIKE.</summary>
    public int ErrorSpikeThreshold { get; set; } = 3;

    /// <summary>Максимальна кількість алертів у пам'яті.</summary>
    public int MaxStoredAlerts { get; set; } = 50;
}
