using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using DiTakel.Application.Modules.Identity;
using DiTakel.Contracts.V1.Auth;
using DiTakel.Domain.Modules.Identity;
using DiTakel.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DiTakel.Infrastructure.Modules.Identity;

public sealed class SimulationAuthOptions
{
    public bool Enabled { get; init; }
    public string OtpHmacKey { get; init; } = "";
    public string RateLimitHmacKey { get; init; } = "";
}

public sealed class SimulationAuthService(DiTakelDbContext db, SimulationAuthOptions options) : ISimulationAuth
{
    private static readonly Regex PhonePattern = new(@"^\+[1-9][0-9]{7,14}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public async Task<OtpResponse> RequestAsync(OtpRequest request, string remoteAddress, CancellationToken cancellationToken)
    {
        var phone = request.Phone.Trim();
        if (!PhonePattern.IsMatch(phone) || !TryBinding(request.BindingToken, out var binding))
            throw new AuthRequestException(400, "INVALID_REQUEST");

        var now = DateTime.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        var user = await db.Users.AsNoTracking().Where(x => x.Phone == phone && x.IsActive)
            .Select(x => new { x.UserId }).SingleOrDefaultAsync(cancellationToken);
        var phoneKey = ScopeHash("PHONE", phone);
        var ipKey = ScopeHash("IP", remoteAddress);
        var globalKey = ScopeHash("GLOBAL", "all");
        await EnforceAndRecordAsync("REQUEST", "PHONE", phoneKey, 5, now, TimeSpan.FromMinutes(15), cancellationToken);
        await EnforceAndRecordAsync("REQUEST", "IP", ipKey, 30, now, TimeSpan.FromMinutes(15), cancellationToken);
        await EnforceAndRecordAsync("REQUEST", "GLOBAL", globalKey, 100, now, TimeSpan.FromMinutes(15), cancellationToken);

        var resendAfter = await db.OtpChallenges.AsNoTracking().Where(x => x.Phone == phone && x.BindingHash == binding && x.CreatedUtc > now.AddSeconds(-60))
            .OrderByDescending(x => x.CreatedUtc).Select(x => (DateTime?)x.CreatedUtc).FirstOrDefaultAsync(cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        if (resendAfter is not null)
        {
            await tx.CommitAsync(cancellationToken);
            throw new AuthRequestException(429, "RATE_LIMIT", Math.Max(1, 60 - (int)(now - resendAfter.Value).TotalSeconds));
        }

        var otp = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
        var challengeId = Guid.NewGuid();
        var bindingHash = SHA256.HashData(binding);
        var challenge = new OtpChallenge
        {
            ChallengeId = challengeId, Phone = phone, UserId = user?.UserId, BindingHash = bindingHash,
            CodeMac = CodeMac(challengeId, phone, otp), CreatedUtc = now, ExpiresUtc = now.AddSeconds(120)
        };
        var prior = await db.OtpChallenges.Where(x => x.Phone == phone && x.BindingHash == bindingHash && x.ConsumedUtc == null && x.RevokedUtc == null)
            .ExecuteUpdateAsync(update => update.SetProperty(x => x.RevokedUtc, now), cancellationToken);
        _ = prior;
        db.OtpChallenges.Add(challenge);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return new OtpResponse(challengeId, 120, 60, otp);
    }

    public async Task<AuthSession?> VerifyAsync(OtpVerify request, string remoteAddress, CancellationToken cancellationToken)
    {
        if (request.Code.Length != 6 || request.Code.Any(c => c is < '0' or > '9') || !TryBinding(request.BindingToken, out var binding))
            throw new AuthRequestException(400, "INVALID_OTP");

        var now = DateTime.UtcNow;
        var bindingHash = SHA256.HashData(binding);
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        var challenge = await db.OtpChallenges.FromSqlInterpolated($"SELECT * FROM [auth].[OtpChallenges] WITH (UPDLOCK, ROWLOCK, HOLDLOCK) WHERE [ChallengeId] = {request.ChallengeId}")
            .SingleOrDefaultAsync(cancellationToken);
        if (challenge is null || challenge.ConsumedUtc is not null || challenge.RevokedUtc is not null || challenge.ExpiresUtc <= now ||
            !CryptographicOperations.FixedTimeEquals(challenge.BindingHash, bindingHash) || challenge.Attempts >= 5)
        {
            await tx.CommitAsync(cancellationToken);
            return null;
        }

        var user = challenge.UserId is long userId
            ? await db.Users.Include(x => x.Dealer).SingleOrDefaultAsync(x => x.UserId == userId && x.IsActive &&
                (x.RoleCode != "DEALER" || x.Dealer != null && x.Dealer.IsActive), cancellationToken)
            : null;
        var phoneKey = ScopeHash("PHONE", challenge.Phone);
        var ip = ScopeHash("IP", remoteAddress);
        await EnforceAndRecordAsync("VERIFY", "PHONE", phoneKey, 10, now, TimeSpan.FromMinutes(15), cancellationToken);
        await EnforceAndRecordAsync("VERIFY", "IP", ip, 60, now, TimeSpan.FromMinutes(15), cancellationToken);
        await EnforceAndRecordAsync("VERIFY", "GLOBAL", ScopeHash("GLOBAL", "all"), 200, now, TimeSpan.FromMinutes(15), cancellationToken);
        await EnforceAndRecordAsync("VERIFY_CHALLENGE", "CHALLENGE", ScopeHash("CHALLENGE", request.ChallengeId.ToString("N")), 5, now, TimeSpan.FromMinutes(15), cancellationToken);

        var supplied = CodeMac(challenge.ChallengeId, challenge.Phone, request.Code);
        var valid = CryptographicOperations.FixedTimeEquals(challenge.CodeMac, supplied) && user is not null;
        challenge.Attempts++;
        if (valid)
        {
            challenge.ConsumedUtc = now;
            var token = RandomNumberGenerator.GetBytes(32);
            var accessToken = Base64Url(token);
            var expires = now.AddHours(8);
            db.Sessions.Add(new ApiSession { SessionKeyHash = SHA256.HashData(token), UserId = user!.UserId,
                CreatedUtc = now, LastSeenUtc = now, AbsoluteExpiresUtc = expires });
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            var permissions = await db.RolePermissions.AsNoTracking().Where(x => x.RoleCode == user.RoleCode && x.IsAllowed)
                .Select(x => x.PermissionCode).ToListAsync(cancellationToken);
            var actor = new Actor(user.UserId, user.DisplayName, user.RoleCode, user.DealerId, user.Dealer?.Address, permissions);
            return new AuthSession(accessToken, "Bearer", new DateTimeOffset(expires, TimeSpan.Zero), actor);
        }

        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return null;
    }

    public async Task<Actor?> GetActorAsync(string accessToken, CancellationToken cancellationToken)
    {
        if (!TryTokenHash(accessToken, out var hash)) return null;
        var now = DateTime.UtcNow;
        var session = await db.Sessions.AsNoTracking().Where(x => x.SessionKeyHash == hash && x.RevokedUtc == null &&
                x.LastSeenUtc > now.AddMinutes(-30) && x.AbsoluteExpiresUtc > now && x.User.IsActive &&
                (x.User.RoleCode != "DEALER" || x.User.Dealer != null && x.User.Dealer.IsActive))
            .Select(x => new { x.User.UserId, x.User.DisplayName, x.User.RoleCode, x.User.DealerId,
                DealerAddress = x.User.RoleCode == "DEALER" ? x.User.Dealer!.Address : null }).SingleOrDefaultAsync(cancellationToken);
        if (session is null) return null;
        var permissions = await db.RolePermissions.AsNoTracking().Where(x => x.RoleCode == session.RoleCode && x.IsAllowed)
            .Select(x => x.PermissionCode).ToListAsync(cancellationToken);
        await db.Sessions.Where(x => x.SessionKeyHash == hash && x.RevokedUtc == null)
            .ExecuteUpdateAsync(update => update.SetProperty(x => x.LastSeenUtc, now), cancellationToken);
        return new Actor(session.UserId, session.DisplayName, session.RoleCode, session.DealerId, session.DealerAddress, permissions);
    }

    public async Task<bool> RevokeAsync(string accessToken, CancellationToken cancellationToken)
    {
        if (!TryTokenHash(accessToken, out var hash)) return false;
        return await db.Sessions.Where(x => x.SessionKeyHash == hash && x.RevokedUtc == null)
            .ExecuteUpdateAsync(update => update.SetProperty(x => x.RevokedUtc, DateTime.UtcNow), cancellationToken) == 1;
    }

    private async Task EnforceAndRecordAsync(string kind, string scope, byte[] key, int limit, DateTime now, TimeSpan window, CancellationToken ct)
    {
        var since = now.Subtract(window);
        var events = db.RateLimitEvents.Where(x => x.EventKind == kind && x.ScopeKind == scope && x.ScopeKey == key && x.OccurredUtc > since);
        var count = await events.CountAsync(ct);
        if (count >= limit)
        {
            var oldest = await events.MinAsync(x => x.OccurredUtc, ct);
            var retryAfter = Math.Max(1, (int)Math.Ceiling((oldest.Add(window) - now).TotalSeconds));
            throw new AuthRequestException(429, "RATE_LIMIT", retryAfter);
        }
        db.RateLimitEvents.Add(new RateLimitEvent { EventKind = kind, ScopeKind = scope, ScopeKey = key, OccurredUtc = now });
    }

    private byte[] ScopeHash(string scope, string value) => HMACSHA256.HashData(Convert.FromBase64String(options.RateLimitHmacKey), Encoding.UTF8.GetBytes(scope + "\0" + value));
    private byte[] CodeMac(Guid challengeId, string phone, string otp) => HMACSHA256.HashData(Convert.FromBase64String(options.OtpHmacKey), Encoding.UTF8.GetBytes(challengeId.ToString("N") + "\0" + phone + "\0" + otp));
    private static bool TryBinding(string value, out byte[] bytes) => TryBase64Url(value, 32, out bytes);
    private static bool TryTokenHash(string value, out byte[] hash)
    {
        hash = [];
        if (!TryBase64Url(value, 32, out var bytes)) return false;
        hash = SHA256.HashData(bytes); return true;
    }
    private static bool TryBase64Url(string value, int length, out byte[] bytes)
    {
        bytes = [];
        try { var padded = value.Replace('-', '+').Replace('_', '/'); padded += new string('=', (4 - padded.Length % 4) % 4); bytes = Convert.FromBase64String(padded); return bytes.Length == length; }
        catch (FormatException) { return false; }
    }
    private static string Base64Url(byte[] value) => Convert.ToBase64String(value).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}

public sealed class AuthRequestException(int status, string code, int? retryAfterSeconds = null) : Exception
{
    public int Status { get; } = status;
    public string Code { get; } = code;
    public int? RetryAfterSeconds { get; } = retryAfterSeconds;
}
