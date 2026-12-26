namespace Rethread.Api.Auth;

public sealed class JwtOptions
{
    public const string Section = "Jwt";

    public string Issuer { get; set; } = "rethread-api";
    public string Audience { get; set; } = "rethread-clients";
    /// <summary>HS256 key, at least 32 characters. Set it from a secret store; never commit a real one.</summary>
    public string SigningKey { get; set; } = "";
    public int AppAccessTokenMinutes { get; set; } = 60;
    public int StaffAccessTokenMinutes { get; set; } = 15;
    public int AppRefreshTokenDays { get; set; } = 60;
    public int StaffRefreshTokenDays { get; set; } = 7;
}

public sealed class OtpOptions
{
    public const string Section = "Otp";

    /// <summary>Development and tests only: every code is this value. Ignored in Production.</summary>
    public string? FixedCode { get; set; }

    /// <summary>
    /// The code for <see cref="ReviewMobiles"/>, six digits. Works in Production, so keep it secret: set it on
    /// the host and give it only to the app stores. Unset, those numbers get a real code like any other.
    /// </summary>
    public string? ReviewCode { get; set; }

    /// <summary>Numbers for app-store reviewers. Sri Lanka has no 079 network, so nobody owns these.</summary>
    public string[] ReviewMobiles { get; set; } = [];
    public int LifetimeMinutes { get; set; } = 5;
    public int ResendAfterSeconds { get; set; } = 30;
    public int MaxAttempts { get; set; } = 5;
    public int MaxPerHour { get; set; } = 5;
}
