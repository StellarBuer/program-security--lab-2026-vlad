namespace Game.Domain.Entities;

/// <summary>
/// Сутність зашифрованого повідомлення або тактичного наказу для наскрізного шифрування (E2EE).
/// Сервер виступає виключно як транзитний ретранслятор (Relay) і не володіє ключами для дешифрування.
/// </summary>
public class EncryptedTacticalMessage
{
    public Guid MessageId { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Ідентифікатор відправника (наприклад, позивний або ID гравця).
    /// </summary>
    public string SenderId { get; set; } = string.Empty;

    /// <summary>
    /// Ідентифікатор отримувача.
    /// </summary>
    public string RecipientId { get; set; } = string.Empty;

    /// <summary>
    /// Публічний ключ відправника (ECDH P-256) у форматі Base64.
    /// </summary>
    public string SenderPublicKeyBase64 { get; set; } = string.Empty;

    /// <summary>
    /// Одноразовий вектор ініціалізації (12 байт Nonce для AES-GCM) у форматі Base64.
    /// </summary>
    public string NonceBase64 { get; set; } = string.Empty;

    /// <summary>
    /// Зашифрований корисний зміст повідомлення (Ciphertext) у форматі Base64.
    /// </summary>
    public string CiphertextBase64 { get; set; } = string.Empty;

    /// <summary>
    /// Автентифікаційний тег цілісності (16 байт Tag для AES-GCM) у форматі Base64.
    /// </summary>
    public string TagBase64 { get; set; } = string.Empty;

    /// <summary>
    /// Часова мітка створення повідомлення (UTC).
    /// </summary>
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
}
