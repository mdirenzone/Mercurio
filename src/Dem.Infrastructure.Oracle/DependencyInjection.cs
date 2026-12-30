using Dem.Anagrafiche.ActorPlants;
using Dem.Anagrafiche.Catalog;
using Dem.Anagrafiche.Actors;
using Dem.Anagrafiche.Companies;
using Dem.Anagrafiche.DocumentTypes;
using Dem.Anagrafiche.JsonProfiles;
using Dem.Anagrafiche.Monitoring;
using Dem.Anagrafiche.Plants;
using Dem.Anagrafiche.Users;
using Dem.Infrastructure.Oracle.ActorPlants;
using Dem.Infrastructure.Oracle.Catalog;
using Dem.Infrastructure.Oracle.Actors;
using Dem.Infrastructure.Oracle.Companies;
using Dem.Infrastructure.Oracle.Data;
using Dem.Infrastructure.Oracle.DocumentTypes;
using Dem.Infrastructure.Oracle.Identity;
using Dem.Infrastructure.Oracle.JsonProfiles;
using Dem.Infrastructure.Oracle.Monitoring;
using Dem.Infrastructure.Oracle.Plants;
using Dem.Infrastructure.Oracle.Registry;
using Dem.Infrastructure.Oracle.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Oracle.EntityFrameworkCore;

namespace Dem.Infrastructure.Oracle;

public static class DependencyInjection
{
    public static IServiceCollection AddOracleInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<OracleOptions>(configuration.GetSection(OracleOptions.SectionName));
        services.Configure<ConsoleRuntimeOptions>(configuration.GetSection(ConsoleRuntimeOptions.SectionName));
        services.Configure<IdentityStoreOptions>(configuration.GetSection(IdentityStoreOptions.SectionName));
        services.Configure<MailOptions>(configuration.GetSection(MailOptions.SectionName));
        services.AddSingleton<OracleProcedureExecutor>();
        services.AddSingleton<IIdentityDirectory, OracleIdentityDirectory>();
        services.AddScoped<IMercurioUserSignIn, MercurioUserSignIn>();
        services.AddScoped<CredentialMailer>();
        services.AddSingleton<OracleHealthProbe>();
        services.AddHttpContextAccessor();
        services.AddScoped<RegistryGateway>();
        services.AddScoped<ICompanyProcedures, CompanyProcedures>();
        services.AddScoped<IDocumentTypeProcedures, DocumentTypeProcedures>();
        services.AddScoped<IActorProcedures, ActorProcedures>();
        services.AddScoped<IPlantProcedures, PlantProcedures>();
        services.AddScoped<IActorPlantProcedures, ActorPlantProcedures>();
        services.AddScoped<IUserProcedures, UserProcedures>();
        services.AddScoped<ICatalogProcedures, CatalogProcedures>();
        services.AddScoped<ICounterProcedures, CounterProcedures>();
        services.AddScoped<IConfigurationProcedures, ConfigurationProcedures>();
        services.AddScoped<IMonitoringProcedures, MonitoringProcedures>();
        services.AddScoped<IJsonProfileStore, JsonProfileStore>();
        services.AddScoped<IJsonContractStore, JsonContractStore>();
        services.AddDbContext<MercurioDbContext>((serviceProvider, options) =>
        {
            var connectionString = serviceProvider
                .GetRequiredService<IConfiguration>()
                .GetSection(OracleOptions.SectionName)["ConnectionString"];
            if (!string.IsNullOrWhiteSpace(connectionString))
            {
                options.UseMercurioOracle(connectionString);
            }
        });
        return services;
    }
}

public static class OracleDatabase
{
    public static DbContextOptionsBuilder UseMercurioOracle(this DbContextOptionsBuilder options, string connectionString) =>
        options.UseOracle(connectionString, oracle =>
        {
            // Il provider, se non gli si dice altrimenti, parla come Oracle 23ai e scrive TRUE/FALSE.
            // Su 19c e 21c quel letterale non esiste: Oracle lo cerca come colonna e risponde ORA-00904.
            oracle.UseOracleSQLCompatibility(OracleSQLCompatibility.DatabaseVersion19);
        });
}
