using System.Security.Cryptography;
using System.Text;
using Game.Application.Common.Interfaces;
using Game.Domain.Exceptions;

namespace Game.Infrastructure.Security;

/// <summary>
/// Реалізація протоколу наскрізного шифрування (E2EE) на базі еліптичних кривих ECDH (NIST P-256)
/// та симетричного автентифікованого шифрування AES-256-GCM.
/// Відповідає вимогам Лабораторної роботи №13-14 (Завдання 6, 7).
/// </summary>
public class E2EEService : IE2EEService
{
    private const int NonceSizeBytes = 12; // 96 біт
    private const int TagSizeBytes = 16;   // 128 біт
    private const int KeySizeBytes = 32;   // 256 біт для AES-256
    private static readonly byte[] SharedSalt = Encoding.UTF8.GetBytes("TacticsGame-E2EE-Salt-2026");
    private static readonly byte[] SharedInfo = Encoding.UTF8.GetBytes("TacticsGame-E2EE-AES-GCM-Key");

    /// <inheritdoc />
    public E2EEKeyPairDto GenerateKeyPair()
    {
        using var ecdh = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var pubKey = Convert.ToBase64String(ecdh.ExportSubjectPublicKeyInfo());
        var privKey = Convert.ToBase64String(ecdh.ExportPkcs8PrivateKey());
        return new E2EEKeyPairDto(pubKey, privKey);
    }

    /// <inheritdoc />
    public byte[] DeriveSharedKey(string localPrivateKeyBase64, string remotePublicKeyBase64)
    {
        if (string.IsNullOrWhiteSpace(localPrivateKeyBase64))
            throw new ArgumentException("Локальний приватний ключ не може бути порожнім.", nameof(localPrivateKeyBase64));

        if (string.IsNullOrWhiteSpace(remotePublicKeyBase64))
            throw new ArgumentException("Віддалений публічний ключ не може бути порожнім.", nameof(remotePublicKeyBase64));

        using var localEcdh = ECDiffieHellman.Create();
        localEcdh.ImportPkcs8PrivateKey(Convert.FromBase64String(localPrivateKeyBase64), out _);

        using var remoteEcdh = ECDiffieHellman.Create();
        remoteEcdh.ImportSubjectPublicKeyInfo(Convert.FromBase64String(remotePublicKeyBase64), out _);

        // Обчислення спільного симетричного секрету за протоколом ECDH
        byte[] rawSharedSecret = localEcdh.DeriveKeyMaterial(remoteEcdh.PublicKey);

        // KDF: Формування стійкого 256-бітного ключа за допомогою HKDF-SHA256
        return HKDF.DeriveKey(HashAlgorithmName.SHA256, rawSharedSecret, KeySizeBytes, SharedSalt, SharedInfo);
    }

    /// <inheritdoc />
    public E2EEMessageDto EncryptMessage(
        string plainText,
        string senderPrivateKeyBase64,
        string recipientPublicKeyBase64,
        string senderId,
        string recipientId)
    {
        ArgumentNullException.ThrowIfNull(plainText);

        byte[] sharedKey = DeriveSharedKey(senderPrivateKeyBase64, recipientPublicKeyBase64);

        // Отримуємо публічний ключ відправника з його приватного ключа
        using var senderEcdh = ECDiffieHellman.Create();
        senderEcdh.ImportPkcs8PrivateKey(Convert.FromBase64String(senderPrivateKeyBase64), out _);
        string senderPublicKeyBase64 = Convert.ToBase64String(senderEcdh.ExportSubjectPublicKeyInfo());

        byte[] plainBytes = Encoding.UTF8.GetBytes(plainText);
        byte[] nonce = new byte[NonceSizeBytes];
        byte[] tag = new byte[TagSizeBytes];
        byte[] cipherBytes = new byte[plainBytes.Length];

        // Криптографічно стійкий унікальний Nonce
        RandomNumberGenerator.Fill(nonce);

        using (var aesGcm = new AesGcm(sharedKey, TagSizeBytes))
        {
            aesGcm.Encrypt(nonce, plainBytes, cipherBytes, tag);
        }

        return new E2EEMessageDto(
            MessageId: Guid.NewGuid(),
            SenderId: senderId,
            RecipientId: recipientId,
            SenderPublicKeyBase64: senderPublicKeyBase64,
            NonceBase64: Convert.ToBase64String(nonce),
            CiphertextBase64: Convert.ToBase64String(cipherBytes),
            TagBase64: Convert.ToBase64String(tag),
            TimestampUtc: DateTime.UtcNow
        );
    }

    /// <inheritdoc />
    public string DecryptMessage(
        E2EEMessageDto encryptedMessage,
        string recipientPrivateKeyBase64,
        string senderPublicKeyBase64)
    {
        ArgumentNullException.ThrowIfNull(encryptedMessage);

        byte[] sharedKey = DeriveSharedKey(recipientPrivateKeyBase64, senderPublicKeyBase64);

        byte[] nonce = Convert.FromBase64String(encryptedMessage.NonceBase64);
        byte[] cipherBytes = Convert.FromBase64String(encryptedMessage.CiphertextBase64);
        byte[] tag = Convert.FromBase64String(encryptedMessage.TagBase64);
        byte[] plainBytes = new byte[cipherBytes.Length];

        try
        {
            using var aesGcm = new AesGcm(sharedKey, TagSizeBytes);
            aesGcm.Decrypt(nonce, cipherBytes, tag, plainBytes);
        }
        catch (CryptographicException ex)
        {
            throw new DataIntegrityViolationException(
                "E2EE Помилка автентифікації: підроблено шифротекст або автентифікаційний тег GCM.", ex);
        }

        return Encoding.UTF8.GetString(plainBytes);
    }

    /// <inheritdoc />
    public E2EESimulationResultDto SimulatePeerToPeerExchange(string secretOrder)
    {
        // 1. Клієнт А (Аліса - Командир) генерує пару ключів
        var aliceKeys = GenerateKeyPair();

        // 2. Клієнт Б (Боб - Підрозділ Альфа) генерує пару ключів
        var bobKeys = GenerateKeyPair();

        // 3. Аліса шифрує наказ для Боба, використовуючи свій приватний ключ і публічний ключ Боба
        var payload = EncryptMessage(
            plainText: secretOrder,
            senderPrivateKeyBase64: aliceKeys.PrivateKeyBase64,
            recipientPublicKeyBase64: bobKeys.PublicKeyBase64,
            senderId: "Player_Commander_Alice",
            recipientId: "Player_SquadLeader_Bob"
        );

        // 4. Повідомлення проходить через сервер-ретранслятор
        // Сервер має лише публічні ключі, Nonce, Ciphertext, Tag. Приватні ключі серверу недоступні.
        bool serverCanAccessPlaintext = false;

        // 5. Боб отримує повідомлення від сервера і розшифровує його
        string decryptedOrder = DecryptMessage(
            encryptedMessage: payload,
            recipientPrivateKeyBase64: bobKeys.PrivateKeyBase64,
            senderPublicKeyBase64: aliceKeys.PublicKeyBase64
        );

        bool matches = string.Equals(secretOrder, decryptedOrder, StringComparison.Ordinal);

        string analysis = "Наскрізне шифрування гарантує конфіденційність тактичних наказів (E2EE). " +
                          "Навіть якщо сервер Tactics Game Engine скомпрометовано, зловмисник не володіє закритими " +
                          "ключами сторін і бачить виключно випадковий шифротекст та тег автентичності AES-GCM.";

        return new E2EESimulationResultDto(
            SenderId: payload.SenderId,
            RecipientId: payload.RecipientId,
            PlaintextOriginal: secretOrder,
            AlicePublicKeyBase64: aliceKeys.PublicKeyBase64,
            BobPublicKeyBase64: bobKeys.PublicKeyBase64,
            CiphertextBase64: payload.CiphertextBase64,
            NonceBase64: payload.NonceBase64,
            TagBase64: payload.TagBase64,
            DecryptedPlaintext: decryptedOrder,
            PlaintextMatches: matches,
            ServerCanAccessPlaintext: serverCanAccessPlaintext,
            SecurityAnalysis: analysis
        );
    }
}
