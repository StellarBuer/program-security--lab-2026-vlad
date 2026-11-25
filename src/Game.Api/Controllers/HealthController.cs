using Game.Application.Common.Interfaces;
using Game.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;

namespace Game.Api.Controllers;

/// <summary>
/// Ендпоінт діагностики стану працездатності сервера (Health Check).
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class HealthController : ControllerBase
{
    private readonly ISecurityMonitoringService _monitoringService;
    private readonly GameDbContext _db;

    public HealthController(ISecurityMonitoringService monitoringService, GameDbContext db)
    {
        _monitoringService = monitoringService;
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Check()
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

        return Ok(new
        {
            Status = dbHealthy ? "Online" : "Degraded",
            Message = "Tactics Game Server is running!",
            DatabaseHealthy = dbHealthy,
            DatabaseCheckDurationMs = dbMs
        });
    }
}

