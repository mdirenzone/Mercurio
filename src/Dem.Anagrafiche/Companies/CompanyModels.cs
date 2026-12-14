namespace Dem.Anagrafiche.Companies;

public sealed record Company(string Code, string Description, bool Active);

public sealed record CreateCompany(string Code, string Description, bool Active);

public sealed record UpdateCompany(string Description, bool Active);
