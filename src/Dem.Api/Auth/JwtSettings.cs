namespace Dem.Api.Auth;

public sealed class JwtSettings
{
    public const string SectionName = "JwtSettings";

    public string SecretKey { get; set; } = "";

    public string Issuer { get; set; } = "CdtxConnect";

    public string Audience { get; set; } = "CdtxConnectUsers";

    public int ExpiryMinutes { get; set; } = 60;
}
