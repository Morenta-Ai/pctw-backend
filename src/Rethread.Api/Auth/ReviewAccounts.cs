using Microsoft.Extensions.Options;

namespace Rethread.Api.Auth;

/// <summary>
/// The accounts app-store reviewers sign in with. They can't receive a Sri Lankan SMS, so these numbers get
/// a fixed code and no text, in Production too. Their pickups and jobs are kept apart from real ones: a
/// reviewer never sees a real customer's address, and no real collector is sent to a reviewer's pickup.
/// </summary>
public sealed class ReviewAccounts(IOptions<OtpOptions> options)
{
    private readonly OtpOptions _otp = options.Value;

    public bool Includes(string? mobile) => mobile is not null && _otp.ReviewMobiles.Contains(mobile);

    /// <summary>The fixed code for <paramref name="mobile"/>, or null when it gets a real one by SMS.</summary>
    public string? CodeFor(string mobile) =>
        Includes(mobile) && _otp.ReviewCode is { Length: 6 } code && code.All(char.IsAsciiDigit) ? code : null;

    /// <summary>Whether a collector may see a customer's pickup: both are reviewers, or neither is.</summary>
    public bool CanServe(string? collectorMobile, string? customerMobile) =>
        Includes(collectorMobile) == Includes(customerMobile);
}
