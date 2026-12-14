namespace Dem.Anagrafiche.Companies;

public interface ICompanyProcedures
{
    Task<IReadOnlyList<Company>> ListAsync(CancellationToken cancellationToken);

    Task<Company?> FindAsync(string code, CancellationToken cancellationToken);

    Task CreateAsync(CreateCompany command, CancellationToken cancellationToken);

    Task UpdateAsync(string code, UpdateCompany command, CancellationToken cancellationToken);
}
