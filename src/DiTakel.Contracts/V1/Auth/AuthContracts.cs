namespace DiTakel.Contracts.V1.Auth;

public sealed record OtpRequest(
    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.RegularExpression(@"^\+[1-9][0-9]{7,14}$")] string Phone,
    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.RegularExpression(@"^[A-Za-z0-9_-]{43}$")] string BindingToken);
public sealed record OtpResponse(Guid ChallengeId, int ExpiresInSeconds, int ResendAfterSeconds, string SimulationOtp);
public sealed record OtpVerify(
    [DiTakel.Contracts.V1.Common.NonEmptyGuid] Guid ChallengeId,
    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.RegularExpression("^[0-9]{6}$")] string Code,
    [System.ComponentModel.DataAnnotations.Required, System.ComponentModel.DataAnnotations.RegularExpression(@"^[A-Za-z0-9_-]{43}$")] string BindingToken);
public sealed record Actor(long UserId, string DisplayName, string Role, long? DealerId,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? DealerAddress,
    IReadOnlyList<string> Permissions);
public sealed record AuthSession(string AccessToken, string TokenType, DateTimeOffset ExpiresUtc, Actor Actor);

