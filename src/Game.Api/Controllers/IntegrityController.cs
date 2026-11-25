using Game.Application.Common.Interfaces;
using Game.Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace Game.Api.Controllers;

public record VerifyConfigDto(string Content, string ExpectedHash);
public record SignActionDto(string ActionPayload, string SessionKey);
public record VerifyActionDto(string ActionPayload, string SessionKey, string Signature);

/// <summary>
/// Контролер перевірки цілісності (SHA-256) та автентичності (HMAC-SHA256) даних ігрового рушія.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class IntegrityController : ControllerBase
{
    private readonly IIntegrityService _integrityService;
    private readonly ISecurityAuditLogger _auditLogger;

    public IntegrityController(IIntegrityService integrityService, ISecurityAuditLogger auditLogger)
    {
        _integrityService = integrityService;
        _auditLogger = auditLogger;
    }

    /// <summary>
    /// Отримує еталонну конфігурацію ігрового поля 5x5 та її еталонний SHA-256 хеш цілісності.
    /// </summary>
    [HttpGet("sample-config")]
    public IActionResult GetSampleConfig()
    {
        var canonicalConfig = "GridSize:5x5;MaxCharacters:4;PlacementZone:3x3;AllowedRoles:Player,Admin";
        var hash = _integrityService.ComputeSha256(canonicalConfig);

        _auditLogger.LogEvent(new SecurityAuditEvent(
            EventType: "INTEGRITY_CONFIG_SAMPLE_READ",
            Severity: AuditEventSeverity.Information,
            Outcome: "SUCCESS",
            Message: "Еталонна конфігурація ігрового поля прочитана.",
            TargetResource: "api/integrity/sample-config"));

        return Ok(new
        {
            Configuration = canonicalConfig,
            Sha256Hash = hash
        });
    }

    /// <summary>
    /// Перевіряє цілісність конфігурації. У разі розбіжності відхиляє запит.
    /// </summary>
    [HttpPost("verify-config")]
    public IActionResult VerifyConfig([FromBody] VerifyConfigDto request)
    {
        var isValid = _integrityService.VerifySha256(request.Content, request.ExpectedHash);

        if (!isValid)
        {
            _auditLogger.LogEvent(new SecurityAuditEvent(
                EventType: "INTEGRITY_CONFIG_VERIFY_FAILED",
                Severity: AuditEventSeverity.Warning,
                Outcome: "FAILURE",
                Message: "Невідповідність контрольної суми конфігурації — можлива підробка.",
                TargetResource: "api/integrity/verify-config",
                FailureReason: "SHA256_MISMATCH"));
            throw new DataIntegrityViolationException("Невідповідність контрольної суми: конфігурація була модифікована або пошкоджена.");
        }

        _auditLogger.LogEvent(new SecurityAuditEvent(
            EventType: "INTEGRITY_CONFIG_VERIFY_SUCCESS",
            Severity: AuditEventSeverity.Information,
            Outcome: "SUCCESS",
            Message: "Цілісність конфігурації підтверджена.",
            TargetResource: "api/integrity/verify-config"));

        return Ok(new { Status = "Valid", Message = "Цілісність конфігурації успішно підтверджено." });
    }

    /// <summary>
    /// Генерує HMAC-SHA256 підпис для дії гравця з використанням сесійного ключа.
    /// </summary>
    [HttpPost("sign-action")]
    public IActionResult SignAction([FromBody] SignActionDto request)
    {
        var signature = _integrityService.ComputeHmacSha256(request.ActionPayload, request.SessionKey);

        _auditLogger.LogEvent(new SecurityAuditEvent(
            EventType: "INTEGRITY_ACTION_SIGNED",
            Severity: AuditEventSeverity.Information,
            Outcome: "SUCCESS",
            Message: $"HMAC-SHA256 підпис дії гравця згенерований.",
            TargetResource: "api/integrity/sign-action"));

        return Ok(new
        {
            Payload = request.ActionPayload,
            Signature = signature
        });
    }

    /// <summary>
    /// Перевіряє автентичність та незмінність дії гравця через HMAC-SHA256 (Constant-Time).
    /// </summary>
    [HttpPost("verify-action")]
    public IActionResult VerifyAction([FromBody] VerifyActionDto request)
    {
        var isValid = _integrityService.VerifyHmacSha256(request.ActionPayload, request.SessionKey, request.Signature);

        if (!isValid)
        {
            _auditLogger.LogEvent(new SecurityAuditEvent(
                EventType: "INTEGRITY_ACTION_VERIFY_FAILED",
                Severity: AuditEventSeverity.Warning,
                Outcome: "FAILURE",
                Message: "HMAC-підпис дії не збігається — можлива підробка або replay-атака.",
                TargetResource: "api/integrity/verify-action",
                FailureReason: "HMAC_MISMATCH"));
            throw new DataIntegrityViolationException("Помилка автентичності: підпис дії не збігається. Можливо спроба підробки або атака повторного відтворення.");
        }

        _auditLogger.LogEvent(new SecurityAuditEvent(
            EventType: "INTEGRITY_ACTION_VERIFY_SUCCESS",
            Severity: AuditEventSeverity.Information,
            Outcome: "SUCCESS",
            Message: "HMAC-підпис дії гравця верифіковано.",
            TargetResource: "api/integrity/verify-action"));

        return Ok(new { Status = "Valid", Message = "Автентичність та цілісність дії гравця підтверджено." });
    }
}
