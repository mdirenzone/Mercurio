using Dem.Anagrafiche.Registry;
using Dem.Json;

namespace Dem.Anagrafiche.JsonProfiles;

/// <summary>Contratti dei clienti. Non si modificano: una versione nuova si carica accanto alla vecchia, che resta collegata ai profili che la usano.</summary>
public sealed class JsonContractService(IJsonContractStore store)
{
    public Task<IReadOnlyList<JsonContractSummary>> ListAsync(CancellationToken cancellationToken) => store.ListAsync(cancellationToken);

    public async Task<JsonContractSchemas> SchemasAsync(int id, CancellationToken cancellationToken)
    {
        var stored = await RequireAsync(id, cancellationToken).ConfigureAwait(false);
        return new JsonContractSchemas(id, [.. JsonContract.Describe(stored.Document).Schemas.Select(schema => new JsonContractSchema(schema.Name, schema.Path))]);
    }

    public async Task<int> AddAsync(string? name, byte[] document, CancellationToken cancellationToken)
    {
        var errors = new FieldErrors();
        if (document.Length == 0)
        {
            errors.Fail("file", "Il file del contratto è obbligatorio.");
        }

        if (document.Length > JsonProfileLimits.ContractBytes)
        {
            errors.Fail("file", "Il contratto supera la dimensione massima di 10 MB.");
        }

        ContractDescription? description = null;
        try
        {
            description = JsonContract.Describe(document);
        }
        catch (InvalidContractException exception)
        {
            errors.Fail("file", exception.Message);
        }

        var title = errors.RequireMax("name", string.IsNullOrWhiteSpace(name) ? description!.Title : name, JsonProfileLimits.Name, "Il nome è obbligatorio: il contratto non ha un titolo.", "Il nome supera i 255 caratteri.");
        errors.ThrowIfAny();
        var fingerprint = JsonProfileRules.FingerprintOf(document);
        var same = (await store.ListAsync(cancellationToken).ConfigureAwait(false)).FirstOrDefault(contract => contract.Fingerprint == fingerprint);
        if (same is not null)
        {
            throw new RegistryConstraintException("Questo contratto è già presente con il nome \"" + same.Name + "\".");
        }

        var version = description!.Version is { Length: > JsonProfileLimits.ContractVersion } full ? full[..JsonProfileLimits.ContractVersion] : description.Version;
        return await store.AddAsync(title, version, document, fingerprint, cancellationToken).ConfigureAwait(false);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken)
    {
        _ = await RequireAsync(id, cancellationToken).ConfigureAwait(false);
        var users = await store.UsedByAsync(id, cancellationToken).ConfigureAwait(false);
        if (users.Count > 0)
        {
            throw new RegistryConstraintException("Il contratto è usato da: " + string.Join(", ", users) + ".");
        }

        await store.DeleteAsync(id, cancellationToken).ConfigureAwait(false);
    }

    private async Task<JsonStoredContract> RequireAsync(int id, CancellationToken cancellationToken) =>
        await store.FindAsync(id, cancellationToken).ConfigureAwait(false)
        ?? throw new RegistryNotFoundException("Contratto non trovato", "Nessun contratto corrisponde all'id richiesto.");
}
