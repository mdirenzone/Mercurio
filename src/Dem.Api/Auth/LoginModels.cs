namespace Dem.Api.Auth;

public sealed class LoginRequest
{
    public string UserName { get; set; } = "";

    public string Password { get; set; } = "";

    public bool Remember { get; set; }
}

public sealed class LoginResponse
{
    public bool Success { get; set; }

    public string? Token { get; set; }

    public DateTime? Expiration { get; set; }

    public string? UserName { get; set; }

    public string? BusinessName { get; set; }

    public string? Message { get; set; }

    public bool MustChangePassword { get; set; }
}

public sealed class SetInitialPasswordRequest
{
    public string? Password { get; set; }
}
