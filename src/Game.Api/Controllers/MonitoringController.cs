using Game.Application.Common.Interfaces;
using Game.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Game.Api.Controllers;

/// <summary>
/// Контролер оперативного моніторингу безпеки. Доступний лише адміністраторам.
/// GET /api/security/monitoring — повертає знімок метрик та останніх алертів.
/// </summary>
[ApiController]
[Route("api/security/monitoring")]
[Authorize(Policy = "AdminOnly")]
public class MonitoringController : ControllerBase
{
    private readonly ISecurityMonitoringService _monitoringService;
    private readonly GameDbContext _db;

    public MonitoringController(ISecurityMonitoringService monitoringService, GameDbContext db)
    {
        _monitoringService = monitoringService;
        _db = db;
    }

    /// <summary>
    /// Повертає поточний знімок показників безпеки та стану системи.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetSnapshot()
    {
        bool dbHealthy;
        double? dbMs = null;

        try
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            dbHealthy = await _db.Database.CanConnectAsync();
            sw.Stop();
            dbMs = sw.Elapsed.TotalMilliseconds;
        }
        catch
        {
            dbHealthy = false;
        }

        var snapshot = _monitoringService.GetSnapshot(dbHealthy, dbMs);
        return Ok(snapshot);
    }
}
