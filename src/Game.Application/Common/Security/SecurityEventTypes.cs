namespace Game.Application.Common.Security;

/// <summary>
/// Єдиний реєстр кодів подій журналювання та моніторингу безпеки.
/// </summary>
public static class SecurityEventTypes
{
    public const string HttpRequest = "HTTP_REQUEST";
    public const string AuthRegisterSuccess = "AUTH_REGISTER_SUCCESS";
    public const string AuthRegisterRejected = "AUTH_REGISTER_REJECTED";
    public const string AuthLoginSuccess = "AUTH_LOGIN_SUCCESS";
    public const string AuthLoginFailed = "AUTH_LOGIN_FAILED";
    public const string ProfileAccessed = "PROFILE_ACCESSED";
    public const string ProfileNotFound = "PROFILE_NOT_FOUND";
    public const string AdminUsersListed = "ADMIN_USERS_LISTED";
    public const string AccessDeniedObac = "ACCESS_DENIED_OBAC";
    public const string AccessDeniedRbac = "ACCESS_DENIED_RBAC";
    public const string JwtAuthFailed = "JWT_AUTH_FAILED";
    public const string JwtUnauthorized = "JWT_UNAUTHORIZED";
    public const string RbacForbidden = "RBAC_FORBIDDEN";
    public const string IntegrityConfigSampleRead = "INTEGRITY_CONFIG_SAMPLE_READ";
    public const string IntegrityConfigVerifySuccess = "INTEGRITY_CONFIG_VERIFY_SUCCESS";
    public const string IntegrityConfigVerifyFailed = "INTEGRITY_CONFIG_VERIFY_FAILED";
    public const string IntegrityActionSigned = "INTEGRITY_ACTION_SIGNED";
    public const string IntegrityActionVerifySuccess = "INTEGRITY_ACTION_VERIFY_SUCCESS";
    public const string IntegrityActionVerifyFailed = "INTEGRITY_ACTION_VERIFY_FAILED";
    public const string LicenseInfoRead = "LICENSE_INFO_READ";
    public const string LicenseVerifySuccess = "LICENSE_VERIFY_SUCCESS";
    public const string LicenseVerifyFailed = "LICENSE_VERIFY_FAILED";
    public const string LicenseFeatureChecked = "LICENSE_FEATURE_CHECKED";
    public const string HealthCheckDbFailed = "HEALTH_CHECK_DB_FAILED";
    public const string DomainException = "DOMAIN_EXCEPTION";
    public const string UnhandledException = "UNHANDLED_EXCEPTION";
    public const string MonitoringAlert = "MONITORING_ALERT";
}
