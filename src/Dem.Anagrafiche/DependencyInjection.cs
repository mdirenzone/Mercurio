using Dem.Anagrafiche.ActorPlants;
using Dem.Anagrafiche.Actors;
using Dem.Anagrafiche.Catalog;
using Dem.Anagrafiche.Companies;
using Dem.Anagrafiche.DocumentTypes;
using Dem.Anagrafiche.Plants;
using Dem.Anagrafiche.Users;
using Microsoft.Extensions.DependencyInjection;

namespace Dem.Anagrafiche;

public static class DependencyInjection
{
    public static IServiceCollection AddAnagrafiche(this IServiceCollection services)
    {
        services.AddScoped<CompanyService>();
        services.AddScoped<DocumentTypeService>();
        services.AddScoped<ActorService>();
        services.AddScoped<PlantService>();
        services.AddScoped<ActorPlantService>();
        services.AddScoped<SchemaService>();
        services.AddScoped<OutputService>();
        services.AddScoped<FlowService>();
        services.AddScoped<ExcelTemplateService>();
        services.AddScoped<CounterService>();
        services.AddScoped<ConfigurationService>();
        return services;
    }

    public static IServiceCollection AddUtenti(this IServiceCollection services)
    {
        services.AddScoped<UserService>();
        return services;
    }
}
