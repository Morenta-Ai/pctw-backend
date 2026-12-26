using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Rethread.Api.Common;
using Rethread.Api.Data;
using Rethread.Api.Data.Entities;

namespace Rethread.Api.Hosting;

/// <summary>
/// <c>dotnet run -- staff-password &lt;email&gt;</c>: gives a staff account a new password, then exits. The
/// portal can't change passwords yet, and the seeded ones are public. Runs in every environment.
/// </summary>
public static class StaffPasswordCommand
{
    /// <summary>The same length the portal's set-password endpoint asks for.</summary>
    public const int MinimumLength = 10;
    public const int MaximumLength = 128;

    public static async Task<int> RunStaffPasswordCommandAsync(this WebApplication app, string[] args)
    {
        if (args.Length != 2)
        {
            await Console.Error.WriteLineAsync("Usage: staff-password <email>");
            return 1;
        }

        var password = Prompt("New password: ");
        if (Prompt("Type it again: ") != password)
        {
            await Console.Error.WriteLineAsync("The passwords don't match. Nothing was changed.");
            return 1;
        }

        await using var scope = app.Services.CreateAsyncScope();
        var problem = await SetAsync(scope.ServiceProvider, args[1], password);
        if (problem is not null)
        {
            await Console.Error.WriteLineAsync($"{problem} Nothing was changed.");
            return 1;
        }

        Console.WriteLine($"Changed the password for {args[1]} and signed the account out everywhere.");
        return 0;
    }

    /// <summary>Returns what is wrong, or null once the password has changed.</summary>
    public static async Task<string?> SetAsync(IServiceProvider services, string email, string password,
        CancellationToken ct = default)
    {
        if (password.Length is < MinimumLength or > MaximumLength)
            return $"Use {MinimumLength} to {MaximumLength} characters.";

        var db = services.GetRequiredService<AppDbContext>();
        var address = email.Trim().ToLowerInvariant();
        var staff = await db.Staff.SingleOrDefaultAsync(s => s.Email == address, ct);
        if (staff is null) return $"No staff account uses {address}.";

        staff.PasswordHash = services.GetRequiredService<IPasswordHasher<Staff>>().HashPassword(staff, password);
        staff.InviteTokenHash = null;
        staff.InviteExpiresAt = null;

        // Not TokenService: it needs the signing key, and this has to work with only a database address.
        var now = services.GetRequiredService<TimeProvider>().UtcNow();
        var sessions = await db.RefreshTokens
            .Where(t => t.Audience == Audience.Staff && t.SubjectId == staff.Id && t.RevokedAt == null).ToListAsync(ct);
        foreach (var session in sessions) session.RevokedAt = now;

        await db.SaveChangesAsync(ct);
        return null;
    }

    /// <summary>Reads a line without showing it, so the password stays out of the screen and the shell history.</summary>
    private static string Prompt(string label)
    {
        Console.Write(label);
        if (Console.IsInputRedirected) return Console.ReadLine() ?? "";

        var typed = new System.Text.StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter) break;
            if (key.Key == ConsoleKey.Backspace)
            {
                if (typed.Length > 0) typed.Length--;
            }
            else if (!char.IsControl(key.KeyChar))
            {
                typed.Append(key.KeyChar);
            }
        }

        Console.WriteLine();
        return typed.ToString();
    }
}
