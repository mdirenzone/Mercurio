namespace Dem.Anagrafiche.DocumentTypes;

public sealed record DocumentType(string Code, string Description, bool Active);

public sealed record CreateDocumentType(string Code, string Description, bool Active);

public sealed record UpdateDocumentType(string Description, bool Active);
