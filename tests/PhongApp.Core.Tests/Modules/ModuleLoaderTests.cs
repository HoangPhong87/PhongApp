using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using PhongApp.Core.Modules;

namespace PhongApp.Core.Tests.Modules;

public sealed class ModuleLoaderTests
{
    [Fact]
    public void Load_ModulesOutOfOrder_ReturnsSortedByOrder()
    {
        var services = new ServiceCollection();

        var modules = ModuleLoader.Load([typeof(ModuleB), typeof(ModuleA)], services);

        Assert.Equal([10, 20], modules.Select(m => m.Order));
        Assert.Equal(["a", "b"], modules.Select(m => m.Id));
    }

    [Fact]
    public void Load_EachModule_ConfiguresServicesOnce()
    {
        var services = new ServiceCollection();

        ModuleLoader.Load([typeof(ModuleA), typeof(ModuleB)], services);

        Assert.Single(services, d => d.ServiceType == typeof(MarkerA));
        Assert.Single(services, d => d.ServiceType == typeof(MarkerB));
        using var provider = services.BuildServiceProvider();
        Assert.NotNull(provider.GetService<MarkerA>());
        Assert.NotNull(provider.GetService<MarkerB>());
    }

    [Fact]
    public void Load_RegistersModuleInstancesAsSingletons()
    {
        var services = new ServiceCollection();

        var modules = ModuleLoader.Load([typeof(ModuleA), typeof(ModuleB)], services);

        var descriptors = services.Where(d => d.ServiceType == typeof(IAppModule)).ToList();
        Assert.Equal(2, descriptors.Count);
        Assert.All(descriptors, d => Assert.Equal(ServiceLifetime.Singleton, d.Lifetime));
        Assert.Equal(modules, descriptors.Select(d => d.ImplementationInstance).Cast<IAppModule>().OrderBy(m => m.Order));
    }

    [Fact]
    public void Load_DuplicateId_ThrowsInvalidOperationException()
    {
        var ex = Assert.Throws<InvalidOperationException>(
            () => ModuleLoader.Load([typeof(ModuleA), typeof(ModuleADuplicate)], new ServiceCollection()));

        Assert.Contains("'a'", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_TypeNotImplementingIAppModule_ThrowsArgumentException() =>
        Assert.Throws<ArgumentException>(
            () => ModuleLoader.Load([typeof(MarkerA)], new ServiceCollection()));

    [Fact]
    public void Load_ModuleWithoutParameterlessCtor_ThrowsArgumentException() =>
        Assert.Throws<ArgumentException>(
            () => ModuleLoader.Load([typeof(ModuleWithCtorArgs)], new ServiceCollection()));

    [Fact]
    public void Load_NoModules_ReturnsEmpty() =>
        Assert.Empty(ModuleLoader.Load([], new ServiceCollection()));

    internal sealed class MarkerA;

    internal sealed class MarkerB;

    internal abstract class FakeModule(string id, int order) : IAppModule
    {
        public string Id => id;

        public string Title => id.ToUpperInvariant();

        public int Order => order;

        public virtual void ConfigureServices(IServiceCollection services)
        {
        }

        public FrameworkElement CreateView(IServiceProvider services) => throw new NotSupportedException();

        public Task OnStartedAsync(IServiceProvider services, CancellationToken ct) => Task.CompletedTask;

        public IReadOnlyList<ModuleCommand> GetTrayCommands(IServiceProvider services) => [];
    }

    internal sealed class ModuleA() : FakeModule("a", 10)
    {
        public override void ConfigureServices(IServiceCollection services) => services.AddSingleton<MarkerA>();
    }

    internal sealed class ModuleB() : FakeModule("b", 20)
    {
        public override void ConfigureServices(IServiceCollection services) => services.AddSingleton<MarkerB>();
    }

    internal sealed class ModuleADuplicate() : FakeModule("a", 30);

    internal sealed class ModuleWithCtorArgs(string id) : FakeModule(id, 40);
}
