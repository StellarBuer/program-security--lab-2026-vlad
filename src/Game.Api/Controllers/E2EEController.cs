using Game.Application.Common.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Game.Api.Controllers;

public record RelayE2EEMessageRequest(
    string SenderId,
    string RecipientId,
    string SenderPublicKeyBase64,
    string NonceBase64,
    string CiphertextBase64,
    string TagBase64
);

public record SimulateE2EERequest(
    string? CustomMessage
);

/// <summary>
/// Контролер наскрізного шифрування (E2EE) для Лабораторної роботи №13-14 (Завдання 6, 7).
/// Реалізує функціонал сервера як сліпого ретранслятора (Blind Relay) та демонстраційну верифікацію.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class E2EEController : ControllerBase
{
    private readonly IE2EEService _e2eeService;
    private readonly ISecurityAuditLogger _auditLogger;
    private readonly IWebHostEnvironment _env;

    public E2EEController(IE2EEService e2eeService, ISecurityAuditLogger auditLogger, IWebHostEnvironment env)
    {
        _e2eeService = e2eeService;
        _auditLogger = auditLogger;
        _env = env;
    }

    /// <summary>
    /// Генерація пари ключів ECDH (Curve NIST P-256) для клієнтської сторони.
    /// </summary>
    [HttpPost("keys/generate")]
    public ActionResult<E2EEKeyPairDto> GenerateKeyPair()
    {
        var keyPair = _e2eeService.GenerateKeyPair();
        return Ok(keyPair);
    }

    /// <summary>
    /// Серверний ретранслятор (Relay) наскрізних шифротекстів.
    /// Сервер перевіряє службові метадані, фіксує подію в аудиті та ретранслює шифротекст отримувачу,
    /// не маючи технічної змоги прочитати зміст відкритого повідомлення.
    /// </summary>
    [HttpPost("relay")]
    public IActionResult RelayMessage([FromBody] RelayE2EEMessageRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.SenderId) || string.IsNullOrWhiteSpace(request.RecipientId))
        {
            return BadRequest(new { message = "SenderId та RecipientId є обов'язковими полями." });
        }

        if (string.IsNullOrWhiteSpace(request.CiphertextBase64) || string.IsNullOrWhiteSpace(request.TagBase64))
        {
            return BadRequest(new { message = "Зашифрований шифротекст та тег автентифікації є обов'язковими." });
        }

        var messageId = Guid.NewGuid();

        _auditLogger.LogEvent(new SecurityAuditEvent(
            EventType: "E2EE_MESSAGE_RELAYED",
            Severity: AuditEventSeverity.Information,
            Outcome: "Success",
            Message: $"Ретрансляція E2EE конверта {messageId}. Розмір шифротексту: {request.CiphertextBase64.Length} chars. Сервер не має доступу до відкритого тексту.",
            TargetResource: $"Recipient:{request.RecipientId}"
        ));

        return Ok(new
        {
            status = "Relayed",
            messageId,
            sender = request.SenderId,
            recipient = request.RecipientId,
            timestamp = DateTime.UtcNow,
            serverNotice = "Сервер прийняв та ретранслював E2EE повідомлення у зашифрованому вигляді без розшифрування."
        });
    }

    /// <summary>
    /// Демонстраційна симуляція наскрізного обміну тактичними наказами між двома клієнтами (Player Alice -> Player Bob).
    /// </summary>
    [HttpPost("simulate")]
    public ActionResult<E2EESimulationResultDto> Simulate([FromBody] SimulateE2EERequest? request)
    {
        if (!_env.IsDevelopment())
        {
            return NotFound(new { message = "Демонстраційний маршрут вимкнено у робочому середовищі (Production)." });
        }

        string messageText = request?.CustomMessage ?? 
            "ТАЄМНИЙ НАКАЗ ШТАБУ #10: Атака на опорний пункт B-4 о 04:00. Використати димову завісу. Пароль: ПЕРЕМОГА_2026";

        var simulation = _e2eeService.SimulatePeerToPeerExchange(messageText);

        _auditLogger.LogEvent(new SecurityAuditEvent(
            EventType: "E2EE_SIMULATION_SUCCESS",
            Severity: AuditEventSeverity.Information,
            Outcome: "Success",
            Message: $"Успішна верифікація E2EE: повідомлення довжиною {messageText.Length} символів надійно захищене AES-256-GCM.",
            TargetResource: "TacticsGameE2EEChannel"
        ));

        return Ok(simulation);
    }
}
