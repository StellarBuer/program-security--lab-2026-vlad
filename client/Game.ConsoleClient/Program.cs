using Game.Application.Common.Interfaces;
using Game.ConsoleClient.Security;
using Game.Domain.Exceptions;
using Game.Infrastructure.Security;

Console.OutputEncoding = System.Text.Encoding.UTF8;

if (args.Length > 0 && args[0] == "--e2ee")
{
    RunE2EEDemo();
    return;
}

Console.WriteLine("=================================================");
Console.WriteLine("  Tactics Game Engine — Захищений консольний клієнт");
Console.WriteLine("  (Лабораторна робота №9: Протидія реверс-інжинірингу)");
Console.WriteLine("=================================================");

// 1. Перевірка наявності відладчика (Anti-Debugging)
Console.Write("[1] Перевірка середовища на наявність налагоджувача... ");
if (AntiDebugGuard.DetectDebugger())
{
    Console.ForegroundColor = ConsoleColor.Red;
    Console.WriteLine("ВИЯВЛЕНО ВІДЛАДЧИК!");
    Console.ResetColor();
    Console.WriteLine("Помилка безпеки: виконання заблоковано через виявлення інструментів динамічного аналізу.");
    return;
}
Console.ForegroundColor = ConsoleColor.Green;
Console.WriteLine("OK (Безпечно)");
Console.ResetColor();

// 2. Динамічне розкриття прихованих рядків (String Obfuscation)
Console.Write("[2] Динамічне формування ендпоінтів сервера... ");
var apiUrl = ObfuscatedStrings.GetApiUrl();
var model = ObfuscatedStrings.GetModelName();
var feature = ObfuscatedStrings.GetRequiredFeature();
Console.ForegroundColor = ConsoleColor.Green;
Console.WriteLine("OK");
Console.ResetColor();
Console.WriteLine($"    -> API URL: {apiUrl}");
Console.WriteLine($"    -> Очікувана модель ліцензії: {model}");
Console.WriteLine($"    -> Обов'язковий ігровий модуль: {feature}");

// 3. Завантаження ліцензії та перевірка через обфускований автомат станів
Console.Write("[3] Завантаження та валідація ліцензії (Control Flow Flattening)... ");
var baseDir = AppContext.BaseDirectory;
var candidatePaths = new[]
{
    Path.Combine(baseDir, "license.json"),
    Path.Combine(baseDir, "..", "..", "..", "..", "..", "license", "license.json"),
    Path.Combine(Directory.GetCurrentDirectory(), "license", "license.json"),
    Path.Combine(Directory.GetCurrentDirectory(), "..", "license", "license.json")
};

string? licensePath = null;
string? sigPath = null;

foreach (var cp in candidatePaths)
{
    var sp = Path.ChangeExtension(cp, ".sig");
    if (File.Exists(cp) && File.Exists(sp))
    {
        licensePath = Path.GetFullPath(cp);
        sigPath = Path.GetFullPath(sp);
        break;
    }
}

if (licensePath != null && sigPath != null)
{
    var licenseJson = File.ReadAllText(licensePath);
    var signature = File.ReadAllBytes(sigPath);

    var isValid = ObfuscatedLicenseValidator.ValidateClientLicense(licenseJson, signature);

    if (isValid)
    {
        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine("УСПІХ (Дійсна)");
        Console.ResetColor();
        Console.WriteLine("    -> Цифровий підпис RSA-PSS SHA-256 підтверджено.");
        Console.WriteLine("    -> Усі обов'язкові компоненти ліцензії Freeware активовані.");
        Console.WriteLine("\nІгровий сеанс успішно ініціалізовано. Бойовий рушій 5х5 готовий до роботи!");
    }
    else
    {
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine("ВІДМОВА!");
        Console.ResetColor();
        Console.WriteLine("Помилка: ліцензія була модифікована або пошкоджена. Запуск скасовано.");
    }
}
else
{
    Console.ForegroundColor = ConsoleColor.Yellow;
    Console.WriteLine("ПОПЕРЕДЖЕННЯ: Файли ліцензії не знайдено.");
    Console.ResetColor();
}

static void RunE2EEDemo()
{
    Console.WriteLine("================================================================================");
    Console.WriteLine("  Tactics Game Engine — Модуль наскрізного шифрування (E2EE)");
    Console.WriteLine("  (Лабораторна робота №13-14: Завдання 6, 7 — КБЗІ-23-1, Откидач Владислав)");
    Console.WriteLine("================================================================================");

    IE2EEService e2ee = new E2EEService();

    Console.WriteLine("\n[1] Генерація асиметричних ключів ECDH (NIST P-256 / secp256r1):");
    var alice = e2ee.GenerateKeyPair();
    var bob = e2ee.GenerateKeyPair();
    Console.WriteLine($"    -> Клієнт A (Аліса) публічний ключ: {alice.PublicKeyBase64[..28]}... (Base64)");
    Console.WriteLine($"    -> Клієнт B (Боб)   публічний ключ: {bob.PublicKeyBase64[..28]}... (Base64)");

    Console.WriteLine("\n[2] Встановлення спільного симетричного ключа через протокол ECDH + HKDF-SHA256:");
    var aliceSharedKey = e2ee.DeriveSharedKey(alice.PrivateKeyBase64, bob.PublicKeyBase64);
    var bobSharedKey = e2ee.DeriveSharedKey(bob.PrivateKeyBase64, alice.PublicKeyBase64);
    bool keysMatch = aliceSharedKey.SequenceEqual(bobSharedKey);
    Console.ForegroundColor = keysMatch ? ConsoleColor.Green : ConsoleColor.Red;
    Console.WriteLine($"    -> Ключі збігаються: {keysMatch} (Розмір: {aliceSharedKey.Length * 8} біт)");
    Console.ResetColor();
    Console.WriteLine($"    -> Спільний AES-256 ключ: {Convert.ToHexString(aliceSharedKey)[..32]}... (HEX)");

    Console.WriteLine("\n[3] Формування та автентифіковане шифрування наказу (AES-256-GCM AEAD):");
    string secretOrder = "НАКАЗ #10: Наступ штурмового загону Альфа у секторі B-4 о 04:00. Пароль: ПЕРЕМОГА_2026";
    Console.WriteLine($"    -> Відкритий текст: \"{secretOrder}\"");

    var payload = e2ee.EncryptMessage(
        plainText: secretOrder,
        senderPrivateKeyBase64: alice.PrivateKeyBase64,
        recipientPublicKeyBase64: bob.PublicKeyBase64,
        senderId: "Player_Alice_Commander",
        recipientId: "Player_Bob_SquadLeader"
    );

    Console.WriteLine($"    -> Nonce (IV 96-bit): {payload.NonceBase64}");
    Console.WriteLine($"    -> Ciphertext (Base64): {payload.CiphertextBase64}");
    Console.WriteLine($"    -> Auth Tag (128-bit): {payload.TagBase64}");

    Console.WriteLine("\n[4] Передавання конверта через серверний ретранслятор (Relay):");
    Console.WriteLine("    [Сервер TacticsGame API]: Отримано E2EE конверт між Player_Alice -> Player_Bob.");
    Console.WriteLine("    [Сервер TacticsGame API]: Сервер НЕ має доступу до відкритих даних (E2EE)!");
    Console.WriteLine($"    [Сервер бачить лише шифротекст]: {payload.CiphertextBase64}");

    Console.WriteLine("\n[5] Отримання та успішне дешифрування отримувачем (Боб):");
    string decryptedText = e2ee.DecryptMessage(
        encryptedMessage: payload,
        recipientPrivateKeyBase64: bob.PrivateKeyBase64,
        senderPublicKeyBase64: alice.PublicKeyBase64
    );
    Console.ForegroundColor = ConsoleColor.Green;
    Console.WriteLine($"    -> УСПІШНО РОЗШИФРОВАНО: \"{decryptedText}\"");
    Console.ResetColor();

    Console.WriteLine("\n[6] Тестування стійкості до фальсифікації (Tamper-Test):");
    Console.WriteLine("    -> Спроба зловмисника модифікувати 1 байт у шифротексті на рівні сервера...");
    byte[] corruptedBytes = Convert.FromBase64String(payload.CiphertextBase64);
    corruptedBytes[0] ^= 0xFF; // інвертуємо байт
    var tamperedPayload = payload with { CiphertextBase64 = Convert.ToBase64String(corruptedBytes) };

    try
    {
        e2ee.DecryptMessage(
            encryptedMessage: tamperedPayload,
            recipientPrivateKeyBase64: bob.PrivateKeyBase64,
            senderPublicKeyBase64: alice.PublicKeyBase64
        );
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine("    -> ПОМИЛКА БЕЗПЕКИ: модифіковане повідомлення було прийнято!");
        Console.ResetColor();
    }
    catch (DataIntegrityViolationException ex)
    {
        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine($"    -> АТАКУ ВИЯВЛЕНО: {ex.Message}");
        Console.WriteLine("    -> Автентифікаційний тег AES-GCM гарантує абсолютну цілісність даних!");
        Console.ResetColor();
    }
    Console.WriteLine("================================================================================");
}
