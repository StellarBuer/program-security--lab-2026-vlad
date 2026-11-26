namespace Game.Application.Common.Interfaces;

/// <summary>
/// DTO пари асиметричних ключів ECDH (Elliptic Curve Diffie-Hellman P-256).
/// </summary>
public record E2EEKeyPairDto(
    string PublicKeyBase64,
    string PrivateKeyBase64
);

/// <summary>
/// DTO зашифрованого E2EE повідомлення.
/// </summary>
public record E2EEMessageDto(
    Guid MessageId,
    string SenderId,
    string RecipientId,
    string SenderPublicKeyBase64,
    string NonceBase64,
    string CiphertextBase64,
    string TagBase64,
    DateTime TimestampUtc
);

/// <summary>
/// Результат демонстраційної симуляції наскрізного обміну повідомленнями (E2EE).
/// </summary>
public record E2EESimulationResultDto(
    string SenderId,
    string RecipientId,
    string PlaintextOriginal,
    string AlicePublicKeyBase64,
    string BobPublicKeyBase64,
    string CiphertextBase64,
    string NonceBase64,
    string TagBase64,
    string DecryptedPlaintext,
    bool PlaintextMatches,
    bool ServerCanAccessPlaintext,
    string SecurityAnalysis
);

/// <summary>
/// Інтерфейс сервісу наскрізного шифрування (E2EE) на базі ECDH (P-256) та AES-256-GCM.
/// </summary>
public interface IE2EEService
{
    /// <summary>
    /// Генерує нову асиметричну пару ключів ECDH (Curve NIST P-256).
    /// </summary>
    E2EEKeyPairDto GenerateKeyPair();

    /// <summary>
    /// Обчислює спільний симетричний ключ AES-256 на основі локального приватного та віддаленого публічного ключів за протоколом ECDH + HKDF-SHA256.
    /// </summary>
    byte[] DeriveSharedKey(string localPrivateKeyBase64, string remotePublicKeyBase64);

    /// <summary>
    /// Зашифровує текстове повідомлення за схемою AES-256-GCM з використанням спільного ключа ECDH.
    /// </summary>
    E2EEMessageDto EncryptMessage(string plainText, string senderPrivateKeyBase64, string recipientPublicKeyBase64, string senderId, string recipientId);

    /// <summary>
    /// Розшифровує повідомлення та верифікує його цілісність за допомогою автентифікаційного тегу AES-GCM.
    /// </summary>
    string DecryptMessage(E2EEMessageDto encryptedMessage, string recipientPrivateKeyBase64, string senderPublicKeyBase64);

    /// <summary>
    /// Запускає повну наскрізну симуляцію шифрування, передавання через сервер-ретранслятор та дешифрування.
    /// </summary>
    E2EESimulationResultDto SimulatePeerToPeerExchange(string secretOrder);
}
