namespace Dem.Anagrafiche.Catalog;

public interface ICatalogProcedures
{
    Task<CatalogLookups> LookupsAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<SchemaModel>> ListSchemasAsync(CancellationToken cancellationToken);

    Task<SchemaModel?> FindSchemaAsync(int id, CancellationToken cancellationToken);

    Task<int> SaveSchemaAsync(int? id, SaveSchema command, CancellationToken cancellationToken);

    Task DeleteSchemaAsync(int id, CancellationToken cancellationToken);

    Task<int> CloneSchemaAsync(int id, CancellationToken cancellationToken);

    Task SetSchemaActiveAsync(int id, bool active, bool disableUsingFlows, CancellationToken cancellationToken);

    Task<IReadOnlyList<OutputModel>> ListOutputsAsync(CancellationToken cancellationToken);

    Task<OutputModel?> FindOutputAsync(int id, CancellationToken cancellationToken);

    Task<int> SaveOutputAsync(int? id, SaveOutput command, CancellationToken cancellationToken);

    Task DeleteOutputAsync(int id, CancellationToken cancellationToken);

    Task SetOutputActiveAsync(int id, bool active, CancellationToken cancellationToken);

    Task<IReadOnlyList<FlowListItem>> ListFlowsAsync(CancellationToken cancellationToken, int? operatorUserId = null);

    Task<FlowModel?> FindFlowAsync(int id, CancellationToken cancellationToken, int? operatorUserId = null);

    Task<int> SaveFlowAsync(int? id, SaveFlow command, bool creating, CancellationToken cancellationToken, bool recipientsOnly = false, int operatorUserId = 0);

    Task DeleteFlowAsync(int id, CancellationToken cancellationToken);

    Task<int> CloneFlowAsync(int id, CloneFlow command, CancellationToken cancellationToken);

    Task SetFlowActiveAsync(int id, bool active, CancellationToken cancellationToken);

    Task SetFlowTestAsync(int id, bool test, CancellationToken cancellationToken);

    Task<int> MoveTestStepAsync(int id, int delta, CancellationToken cancellationToken);

    Task<FlowTestResult> RunTestAsync(int id, int buttonId, int? hostStep, CancellationToken cancellationToken);

    Task<FlowConnectionProbe> TestOracleConnectionAsync(int? flowId, int? plantId, string? connectionString, CancellationToken cancellationToken);

    Task<FlowHostProcedures> ListHostProceduresAsync(int? flowId, int? plantId, string? connectionString, CancellationToken cancellationToken);

    Task<IReadOnlyList<MappingView>> MappingAsync(int flowId, CancellationToken cancellationToken);

    Task AddOutputAsync(int flowId, int flowDataId, int? schemaFieldId, CancellationToken cancellationToken);

    Task SaveMappingAsync(int flowId, int flowDataId, SaveMappingRow row, CancellationToken cancellationToken);

    Task DeleteMappingAsync(int flowId, int flowDataId, int flowOutputId, CancellationToken cancellationToken);

    Task ReorderMappingAsync(int flowId, int flowDataId, IReadOnlyList<int> ids, CancellationToken cancellationToken);

    Task<IReadOnlyList<FlowDocumentItem>> DocumentsAsync(int flowId, CancellationToken cancellationToken);

    Task<FlowDocumentItem> AddDocumentAsync(int flowId, string fileName, byte[] content, string? description, string? note, CancellationToken cancellationToken);

    Task UpdateDocumentAsync(int flowId, string guid, SaveFlowDocument command, CancellationToken cancellationToken);

    Task<(string Name, byte[] Content)?> ReadDocumentAsync(int flowId, string guid, CancellationToken cancellationToken);

    Task DeleteDocumentAsync(int flowId, string guid, CancellationToken cancellationToken);

    Task<IReadOnlyList<ExcelTemplateModel>> ListExcelTemplatesAsync(CancellationToken cancellationToken);

    Task<int> CreateExcelTemplateAsync(string fileNameOut, byte[] content, CancellationToken cancellationToken);

    Task ReplaceExcelTemplateAsync(int id, string fileNameOut, byte[] content, CancellationToken cancellationToken);

    Task RenameExcelTemplateAsync(int id, string fileNameOut, CancellationToken cancellationToken);

    Task<(string Name, byte[] Content)?> ReadExcelTemplateAsync(int id, CancellationToken cancellationToken);

    Task DeleteExcelTemplateAsync(int id, CancellationToken cancellationToken);
}
