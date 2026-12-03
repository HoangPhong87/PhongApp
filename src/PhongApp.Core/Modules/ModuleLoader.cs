using Microsoft.Extensions.DependencyInjection;

namespace PhongApp.Core.Modules;

/// <summary>Creates the edition's modules and registers their services.</summary>
public static class ModuleLoader
{
    // 🟡 Intent: Validate and instantiate every type before touching the service collection, so a bad module
    //    list fails without half-registered services. Sorted by Order, then Id, so tab order is deterministic.
    public static IReadOnlyList<IAppModule> Load(IEnumerable<Type> moduleTypes, IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(moduleTypes);
        ArgumentNullException.ThrowIfNull(services);

        var modules = moduleTypes
            .Select(CreateModule)
            .OrderBy(m => m.Order)
            .ThenBy(m => m.Id, StringComparer.Ordinal)
            .ToList();

        var duplicate = modules
            .GroupBy(m => m.Id, StringComparer.Ordinal)
            .FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null)
        {
            throw new InvalidOperationException($"Duplicate module id '{duplicate.Key}'.");
        }

        foreach (var module in modules)
        {
            module.ConfigureServices(services);
            services.AddSingleton(module);
        }

        return modules;
    }

    private static IAppModule CreateModule(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (type.IsAbstract || !typeof(IAppModule).IsAssignableFrom(type))
        {
            throw new ArgumentException($"{type.FullName} is not a concrete IAppModule.", nameof(type));
        }

        if (type.GetConstructor(Type.EmptyTypes) is null)
        {
            throw new ArgumentException($"{type.FullName} needs a public parameterless constructor.", nameof(type));
        }

        return (IAppModule)Activator.CreateInstance(type)!;
    }
}
