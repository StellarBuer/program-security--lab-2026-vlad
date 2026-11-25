using Microsoft.Extensions.Logging;

namespace Game.Infrastructure.Logging;

/// <summary>
/// Параметри зберігання, ротації та ретенції локальних файлів журналів подій.
/// </summary>
public sealed class LogStorageOptions
{
    public string DirectoryPath { get; set; } = "logs";
    public long MaxFileSizeBytes { get; set; } = 10 * 1024 * 1024;
    public int RetainedFileCountLimit { get; set; } = 30;
    public LogLevel MinimumLevel { get; set; } = LogLevel.Information;
}
