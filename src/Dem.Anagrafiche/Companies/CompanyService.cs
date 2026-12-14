using Dem.Anagrafiche.Registry;

namespace Dem.Anagrafiche.Companies;

public sealed class CompanyService(ICompanyProcedures procedures)
{
    public Task<IReadOnlyList<Company>> ListAsync(CancellationToken cancellationToken) =>
        procedures.ListAsync(cancellationToken);

    public Task<Company?> FindAsync(string code, CancellationToken cancellationToken)
    {
        var errors = new FieldErrors();
        var normalized = errors.RequireMax(
            RegistryFields.Code,
            code,
            RegistryLimits.CompanyCode,
            "Il codice è obbligatorio.",
            "Il codice può avere al massimo 50 caratteri.");
        errors.ThrowIfAny();
        return procedures.FindAsync(normalized, cancellationToken);
    }

    public Task CreateAsync(CreateCompany command, CancellationToken cancellationToken)
    {
        var normalized = Normalize(command.Code, command.Description);
        return procedures.CreateAsync(new CreateCompany(normalized.Code, normalized.Description, command.Active), cancellationToken);
    }

    public Task UpdateAsync(string code, UpdateCompany command, CancellationToken cancellationToken)
    {
        var normalized = Normalize(code, command.Description);
        return procedures.UpdateAsync(normalized.Code, new UpdateCompany(normalized.Description, command.Active), cancellationToken);
    }

    private static (string Code, string Description) Normalize(string? code, string? description)
    {
        var errors = new FieldErrors();
        var normalizedCode = errors.RequireMax(
            RegistryFields.Code,
            code,
            RegistryLimits.CompanyCode,
            "Il codice è obbligatorio.",
            "Il codice può avere al massimo 50 caratteri.");
        var normalizedDescription = errors.RequireMax(
            RegistryFields.Description,
            description,
            RegistryLimits.CompanyDescription,
            "La descrizione è obbligatoria.",
            "La descrizione può avere al massimo 50 caratteri.");
        errors.ThrowIfAny();
        return (normalizedCode, normalizedDescription);
    }
}
