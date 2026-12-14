namespace Dem.Api.Auth;

public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    /// <summary>
    /// Se true, il login accetta qualsiasi credenziale e emette un JWT di sviluppo.
    /// </summary>
    public bool UseMockLogin { get; set; }
}
