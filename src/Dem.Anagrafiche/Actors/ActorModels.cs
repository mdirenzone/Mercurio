namespace Dem.Anagrafiche.Actors;

public sealed record Actor(string CompanyCode, string Code, string Description, bool Active);

public sealed record CreateActor(string? CompanyCode, string Code, string Description, bool Active);

public sealed record UpdateActor(string? CompanyCode, string Description, bool Active);
