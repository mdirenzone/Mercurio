namespace Dem.Anagrafiche.DocumentTypes;

public interface IDocumentTypeProcedures
{
    Task<IReadOnlyList<DocumentType>> ListAsync(CancellationToken cancellationToken);

    Task<DocumentType?> FindAsync(string code, CancellationToken cancellationToken);

    Task CreateAsync(CreateDocumentType command, CancellationToken cancellationToken);

    Task UpdateAsync(string code, UpdateDocumentType command, CancellationToken cancellationToken);
}
