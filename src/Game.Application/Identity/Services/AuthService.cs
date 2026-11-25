using Game.Application.Common.Interfaces;
using Game.Application.Common.Security;
using Game.Application.Identity.Commands;
using Game.Application.Identity.DTOs;
using Game.Domain.Entities;
using Game.Domain.Exceptions;

namespace Game.Application.Identity.Services;

/// <summary>
/// Реалізація сценаріїв автентифікації та розмежування доступу (RBAC + OBAC) із аудитом критичних подій.
/// </summary>
public class AuthService : IAuthService
{
    private readonly IUserRepository _userRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITokenService _tokenService;
    private readonly ICurrentUserService _currentUserService;
    private readonly IBlindIndexService _blindIndexService;
    private readonly ISecurityAuditLogger _auditLogger;

    public AuthService(
        IUserRepository userRepository,
        IPasswordHasher passwordHasher,
        ITokenService tokenService,
        ICurrentUserService currentUserService,
        IBlindIndexService blindIndexService,
        ISecurityAuditLogger auditLogger)
    {
        _userRepository = userRepository;
        _passwordHasher = passwordHasher;
        _tokenService = tokenService;
        _currentUserService = currentUserService;
        _blindIndexService = blindIndexService;
        _auditLogger = auditLogger;
    }

    public async Task<UserResponseDto> RegisterAsync(RegisterUserAC command, CancellationToken cancellationToken = default)
    {
        string maskedEmail = SensitiveDataMasker.MaskEmail(command.Email);

        if (string.IsNullOrWhiteSpace(command.Email))
        {
            _auditLogger.LogEvent(new SecurityAuditEvent(
                SecurityEventTypes.AuthRegisterRejected,
                AuditEventSeverity.Warning,
                "Rejected",
                "Відхилено реєстрацію: порожній email.",
                MaskedEmail: maskedEmail,
                FailureReason: "EmptyEmail"));
            throw new DomainValidationException("Email не може бути порожнім.");
        }

        if (string.IsNullOrWhiteSpace(command.Password))
        {
            _auditLogger.LogEvent(new SecurityAuditEvent(
                SecurityEventTypes.AuthRegisterRejected,
                AuditEventSeverity.Warning,
                "Rejected",
                "Відхилено реєстрацію: порожній пароль.",
                MaskedEmail: maskedEmail,
                FailureReason: "EmptyPassword"));
            throw new DomainValidationException("Пароль не може бути порожнім.");
        }

        if (command.Password.Length < 6)
        {
            _auditLogger.LogEvent(new SecurityAuditEvent(
                SecurityEventTypes.AuthRegisterRejected,
                AuditEventSeverity.Warning,
                "Rejected",
                "Відхилено реєстрацію: слабкий пароль.",
                MaskedEmail: maskedEmail,
                FailureReason: "WeakPassword"));
            throw new WeakPasswordException("довжина пароля має складати не менше 6 символів.");
        }

        string normalizedEmail = command.Email.Trim().ToLowerInvariant();
        maskedEmail = SensitiveDataMasker.MaskEmail(normalizedEmail);

        var existingUser = await _userRepository.GetByEmailAsync(normalizedEmail, cancellationToken);
        if (existingUser != null)
        {
            _auditLogger.LogEvent(new SecurityAuditEvent(
                SecurityEventTypes.AuthRegisterRejected,
                AuditEventSeverity.Warning,
                "Rejected",
                "Відхилено реєстрацію: email вже використовується.",
                MaskedEmail: maskedEmail,
                FailureReason: "EmailAlreadyExists"));
            throw new UserAlreadyExistsException(normalizedEmail);
        }

        string passwordHash = _passwordHasher.HashPassword(command.Password);
        // Обчислення сліпого індексу для безпечного пошуку без дешифрування
        string emailBlindIndex = _blindIndexService.ComputeIndex(normalizedEmail);

        // За замовчуванням призначається роль Player (політика безпеки: заборона самопризначення Admin)
        var user = new UserAccount(normalizedEmail, passwordHash, UserRole.Player, emailBlindIndex);

        await _userRepository.AddAsync(user, cancellationToken);
        await _userRepository.SaveChangesAsync(cancellationToken);

        _auditLogger.LogEvent(new SecurityAuditEvent(
            SecurityEventTypes.AuthRegisterSuccess,
            AuditEventSeverity.Information,
            "Success",
            "Зареєстровано нового користувача з роллю Player.",
            ActorUserId: user.Id,
            ActorRole: user.Role.ToString(),
            MaskedEmail: maskedEmail,
            TargetResource: $"User:{user.Id}"));

        return new UserResponseDto(user.Id, user.Email, user.Role, user.CreatedAt);
    }

    public async Task<AuthResultDto> LoginAsync(LoginUserAC command, CancellationToken cancellationToken = default)
    {
        string maskedEmail = SensitiveDataMasker.MaskEmail(command.Email);

        if (string.IsNullOrWhiteSpace(command.Email) || string.IsNullOrWhiteSpace(command.Password))
        {
            _auditLogger.LogEvent(new SecurityAuditEvent(
                SecurityEventTypes.AuthLoginFailed,
                AuditEventSeverity.Warning,
                "Failure",
                "Невдала спроба входу: відсутній email або пароль.",
                MaskedEmail: maskedEmail,
                FailureReason: "MissingCredentials"));
            throw new DomainValidationException("Email та пароль є обов'язковими.");
        }

        string normalizedEmail = command.Email.Trim().ToLowerInvariant();
        maskedEmail = SensitiveDataMasker.MaskEmail(normalizedEmail);

        var user = await _userRepository.GetByEmailAsync(normalizedEmail, cancellationToken);
        if (user is null)
        {
            _auditLogger.LogEvent(new SecurityAuditEvent(
                SecurityEventTypes.AuthLoginFailed,
                AuditEventSeverity.Warning,
                "Failure",
                "Невдала спроба автентифікації: обліковий запис не знайдено.",
                MaskedEmail: maskedEmail,
                FailureReason: "UserNotFound"));
            throw new InvalidCredentialsException();
        }

        bool isPasswordValid = _passwordHasher.VerifyPassword(command.Password, user.PasswordHash);
        if (!isPasswordValid)
        {
            _auditLogger.LogEvent(new SecurityAuditEvent(
                SecurityEventTypes.AuthLoginFailed,
                AuditEventSeverity.Warning,
                "Failure",
                "Невдала спроба автентифікації: невірний пароль.",
                ActorUserId: user.Id,
                ActorRole: user.Role.ToString(),
                MaskedEmail: maskedEmail,
                TargetResource: $"User:{user.Id}",
                FailureReason: "InvalidPassword"));
            throw new InvalidCredentialsException();
        }

        string token = _tokenService.GenerateToken(user);
        var userDto = new UserResponseDto(user.Id, user.Email, user.Role, user.CreatedAt);

        _auditLogger.LogEvent(new SecurityAuditEvent(
            SecurityEventTypes.AuthLoginSuccess,
            AuditEventSeverity.Information,
            "Success",
            "Успішна автентифікація користувача та видача JWT-токена.",
            ActorUserId: user.Id,
            ActorRole: user.Role.ToString(),
            MaskedEmail: maskedEmail,
            TargetResource: $"User:{user.Id}"));

        return new AuthResultDto(token, userDto);
    }

    /// <summary>
    /// Отримання профілю користувача із застосуванням моделі OBAC (Ownership-Based Access Control).
    /// Гравець має право переглядати лише свій профіль, окрім випадків запиту адміністратором (RBAC).
    /// </summary>
    public async Task<UserResponseDto> GetProfileAsync(Guid targetUserId, CancellationToken cancellationToken = default)
    {
        // 1. Перевірка OBAC: чи поточний користувач є власником запитуваного профілю
        if (_currentUserService.UserId != targetUserId && !_currentUserService.IsInRole("Admin"))
        {
            _auditLogger.LogEvent(new SecurityAuditEvent(
                SecurityEventTypes.AccessDeniedObac,
                AuditEventSeverity.Warning,
                "Denied",
                "Відмовлено у доступі до чужого профілю (порушення OBAC).",
                ActorUserId: _currentUserService.UserId,
                ActorRole: _currentUserService.Role,
                TargetResource: $"User:{targetUserId}",
                FailureReason: "OwnershipMismatch"));
            throw new ForbiddenActionException("Ви не маєте доступу до чужого профілю користувача (порушення моделі OBAC).");
        }

        var user = await _userRepository.GetByIdAsync(targetUserId, cancellationToken);
        if (user is null)
        {
            _auditLogger.LogEvent(new SecurityAuditEvent(
                SecurityEventTypes.ProfileNotFound,
                AuditEventSeverity.Warning,
                "Failure",
                "Запитуваний профіль користувача не знайдено.",
                ActorUserId: _currentUserService.UserId,
                ActorRole: _currentUserService.Role,
                TargetResource: $"User:{targetUserId}",
                FailureReason: "UserNotFound"));
            throw new UserNotFoundException(targetUserId);
        }

        _auditLogger.LogEvent(new SecurityAuditEvent(
            SecurityEventTypes.ProfileAccessed,
            AuditEventSeverity.Information,
            "Success",
            "Профіль користувача успішно отримано.",
            ActorUserId: _currentUserService.UserId,
            ActorRole: _currentUserService.Role,
            TargetResource: $"User:{targetUserId}"));

        return new UserResponseDto(user.Id, user.Email, user.Role, user.CreatedAt);
    }

    /// <summary>
    /// Отримання списку всіх користувачів із застосуванням моделі RBAC (Role-Based Access Control).
    /// Доступно лише користувачам із роллю Admin.
    /// </summary>
    public async Task<IReadOnlyList<UserResponseDto>> GetAllUsersAdminAsync(CancellationToken cancellationToken = default)
    {
        // Перевірка RBAC: чи володіє користувач адміністративними привілеями
        if (!_currentUserService.IsInRole("Admin"))
        {
            _auditLogger.LogEvent(new SecurityAuditEvent(
                SecurityEventTypes.AccessDeniedRbac,
                AuditEventSeverity.Warning,
                "Denied",
                "Відмовлено у доступі до адміністративного списку користувачів (порушення RBAC).",
                ActorUserId: _currentUserService.UserId,
                ActorRole: _currentUserService.Role,
                TargetResource: "Admin:Users",
                FailureReason: "InsufficientRole"));
            throw new ForbiddenActionException("Ця операція доступна лише адміністраторам системи (порушення моделі RBAC).");
        }

        var users = await _userRepository.GetAllAsync(cancellationToken);

        _auditLogger.LogEvent(new SecurityAuditEvent(
            SecurityEventTypes.AdminUsersListed,
            AuditEventSeverity.Information,
            "Success",
            "Адміністратор отримав список облікових записів користувачів.",
            ActorUserId: _currentUserService.UserId,
            ActorRole: _currentUserService.Role,
            TargetResource: "Admin:Users",
            Metadata: new Dictionary<string, object?> { ["returnedCount"] = users.Count }));

        return users.Select(u => new UserResponseDto(u.Id, u.Email, u.Role, u.CreatedAt)).ToList();
    }
}
