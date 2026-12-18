namespace DiTakel.Domain.Modules.Identity;

public sealed class Dealer
{
    public long DealerId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Address { get; set; } = "";
    public bool IsActive { get; set; }
}

public sealed class User
{
    public long UserId { get; set; }
    public string Phone { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string RoleCode { get; set; } = "";
    public long? DealerId { get; set; }
    public Dealer? Dealer { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class OtpChallenge
{
    public Guid ChallengeId { get; set; }
    public string Phone { get; set; } = "";
    public long? UserId { get; set; }
    public byte[] BindingHash { get; set; } = [];
    public byte[] CodeMac { get; set; } = [];
    public DateTime CreatedUtc { get; set; }
    public DateTime ExpiresUtc { get; set; }
    public DateTime? ConsumedUtc { get; set; }
    public DateTime? RevokedUtc { get; set; }
    public short Attempts { get; set; }
}

public sealed class RateLimitEvent
{
    public long EventId { get; set; }
    public string EventKind { get; set; } = "";
    public string ScopeKind { get; set; } = "";
    public byte[] ScopeKey { get; set; } = [];
    public DateTime OccurredUtc { get; set; }
}

public sealed class ApiSession
{
    public byte[] SessionKeyHash { get; set; } = [];
    public long UserId { get; set; }
    public User User { get; set; } = null!;
    public DateTime CreatedUtc { get; set; }
    public DateTime LastSeenUtc { get; set; }
    public DateTime AbsoluteExpiresUtc { get; set; }
    public DateTime? RevokedUtc { get; set; }
}
