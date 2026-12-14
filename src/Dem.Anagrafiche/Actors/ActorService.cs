using Dem.Anagrafiche.Registry;

namespace Dem.Anagrafiche.Actors;

public sealed class ActorService(IActorProcedures procedures)
{
    public Task<IReadOnlyList<Actor>> ListAsync(CancellationToken cancellationToken) =>
        procedures.ListAsync(cancellationToken);

    public Task<Actor?> FindAsync(string code, CancellationToken cancellationToken)
    {
        var errors = new FieldErrors();
        var normalized = errors.RequireMax(
            RegistryFields.Code,
            code,
            RegistryLimits.ActorCode,
            "Il codice è obbligatorio.",
            "Il codice può avere al massimo 10 caratteri.");
        errors.ThrowIfAny();
        return procedures.FindAsync(normalized, cancellationToken);
    }

    public Task CreateAsync(CreateActor command, CancellationToken cancellationToken)
    {
        var normalized = Normalize(command.CompanyCode, command.Code, command.Description);
        return procedures.CreateAsync(
            new CreateActor(normalized.CompanyCode, normalized.Code, normalized.Description, command.Active),
            cancellationToken);
    }

    public Task UpdateAsync(string code, UpdateActor command, CancellationToken cancellationToken)
    {
        var normalized = Normalize(command.CompanyCode, code, command.Description);
        return procedures.UpdateAsync(
            normalized.Code,
            new UpdateActor(normalized.CompanyCode, normalized.Description, command.Active),
            cancellationToken);
    }

    private static (string? CompanyCode, string Code, string Description) Normalize(
        string? companyCode,
        string? code,
        string? description)
    {
        var errors = new FieldErrors();
        var normalizedCompany = errors.OptionalMax(
            RegistryFields.CompanyCode,
            companyCode,
            RegistryLimits.CompanyCode,
            "Il codice azienda può avere al massimo 50 caratteri.");
        var normalizedCode = errors.RequireMax(
            RegistryFields.Code,
            code,
            RegistryLimits.ActorCode,
            "Il codice è obbligatorio.",
            "Il codice può avere al massimo 10 caratteri.");
        var normalizedDescription = errors.RequireMax(
            RegistryFields.Description,
            description,
            RegistryLimits.ActorDescription,
            "La descrizione è obbligatoria.",
            "La descrizione può avere al massimo 255 caratteri.");
        errors.ThrowIfAny();
        return (normalizedCompany, normalizedCode, normalizedDescription);
    }
}
