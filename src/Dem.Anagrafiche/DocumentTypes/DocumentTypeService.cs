using Dem.Anagrafiche.Registry;

namespace Dem.Anagrafiche.DocumentTypes;

public sealed class DocumentTypeService(IDocumentTypeProcedures procedures)
{
    public Task<IReadOnlyList<DocumentType>> ListAsync(CancellationToken cancellationToken) =>
        procedures.ListAsync(cancellationToken);

    public Task<DocumentType?> FindAsync(string code, CancellationToken cancellationToken)
    {
        var errors = new FieldErrors();
        var normalized = errors.RequireMax(
            RegistryFields.Code,
            code,
            RegistryLimits.DocumentCode,
            "Il codice è obbligatorio.",
            "Il codice può avere al massimo 50 caratteri.");
        errors.ThrowIfAny();
        return procedures.FindAsync(normalized, cancellationToken);
    }

    public Task CreateAsync(CreateDocumentType command, CancellationToken cancellationToken)
    {
        var normalized = Normalize(command.Code, command.Description);
        return procedures.CreateAsync(
            new CreateDocumentType(normalized.Code, normalized.Description, command.Active),
            cancellationToken);
    }

    public Task UpdateAsync(string code, UpdateDocumentType command, CancellationToken cancellationToken)
    {
        var normalized = Normalize(code, command.Description);
        return procedures.UpdateAsync(
            normalized.Code,
            new UpdateDocumentType(normalized.Description, command.Active),
            cancellationToken);
    }

    private static (string Code, string Description) Normalize(string? code, string? description)
    {
        var errors = new FieldErrors();
        var normalizedCode = errors.RequireMax(
            RegistryFields.Code,
            code,
            RegistryLimits.DocumentCode,
            "Il codice è obbligatorio.",
            "Il codice può avere al massimo 50 caratteri.");
        var normalizedDescription = errors.RequireMax(
            RegistryFields.Description,
            description,
            RegistryLimits.DocumentDescription,
            "La descrizione è obbligatoria.",
            "La descrizione può avere al massimo 255 caratteri.");
        errors.ThrowIfAny();
        return (normalizedCode, normalizedDescription);
    }
}
