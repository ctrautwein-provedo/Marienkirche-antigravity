using System.Reflection;
using ArchUnitNET.Domain.Extensions;
using GemeindeApp.Infrastructure.Data;
using Microsoft.AspNetCore.Components;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GemeindeApp.ArchitectureTests;

public class DataAndPersistenceTests
{
    [Fact]
    public void BlazorComponents_MustNotInjectScopedApplicationDbContextDirectly()
    {
        var offendingComponents = ArchitectureFixture.WebAssembly.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && typeof(ComponentBase).IsAssignableFrom(t))
            .Where(t =>
            {
                var injectsScopedDb = t.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                    .Any(p => p.GetCustomAttribute<InjectAttribute>() is not null && p.PropertyType == typeof(ApplicationDbContext));

                var ctorTakesScopedDb = t.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                    .Any(c => c.GetParameters().Any(p => p.ParameterType == typeof(ApplicationDbContext)));

                return injectsScopedDb || ctorTakesScopedDb;
            })
            .Select(t => t.FullName)
            .ToList();

        Assert.True(
            offendingComponents.Count == 0,
            "Blazor-Komponenten dürfen keinen direkt gescopeten ApplicationDbContext injizieren (bitte Services oder IDbContextFactory verwenden): "
            + string.Join(", ", offendingComponents));
    }

    [Fact]
    public void InfrastructureServices_MustUseDbContextFactoryInsteadOfScopedDbContext()
    {
        var offendingServices = ArchitectureFixture.InfrastructureAssembly.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract
                && (t.Namespace ?? string.Empty).StartsWith("GemeindeApp.Infrastructure.Services", StringComparison.Ordinal))
            .Where(t => t.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .Any(c => c.GetParameters().Any(p => p.ParameterType == typeof(ApplicationDbContext))))
            .Select(t => t.FullName)
            .ToList();

        Assert.True(
            offendingServices.Count == 0,
            "Infrastructure-Services müssen IDbContextFactory<ApplicationDbContext> statt ApplicationDbContext injizieren: "
            + string.Join(", ", offendingServices));
    }

    [Fact]
    public void EverySchemaUpgrader_MustBeReferencedBy_DatabaseSchemaPipeline()
    {
        var pipelineArchType = ArchitectureFixture.Architecture.GetClassOfType(typeof(DatabaseSchemaPipeline));
        var pipelineDependencies = pipelineArchType.Dependencies
            .Select(d => d.Target.FullName)
            .ToHashSet(StringComparer.Ordinal);

        var allUpgraders = ArchitectureFixture.InfrastructureAssembly.GetTypes()
            .Where(t => t.IsClass
                && (t.Namespace ?? string.Empty) == "GemeindeApp.Infrastructure.Data"
                && t.Name.EndsWith("SchemaUpgrader", StringComparison.Ordinal))
            .ToList();

        Assert.NotEmpty(allUpgraders);

        var missingFromPipeline = allUpgraders
            .Where(u => !pipelineDependencies.Contains(u.FullName!))
            .Select(u => u.Name)
            .ToList();

        Assert.True(
            missingFromPipeline.Count == 0,
            "Folgende SchemaUpgrader sind nicht in DatabaseSchemaPipeline eingebunden (Gefahr für bestehende DBs & Backup-Restores): "
            + string.Join(", ", missingFromPipeline));
    }

    [Fact]
    public void AllDbSetEntities_MustResideIn_CoreEntitiesNamespace()
    {
        var entityTypes = typeof(ApplicationDbContext)
            .GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
            .Where(p => p.PropertyType.IsGenericType && p.PropertyType.GetGenericTypeDefinition() == typeof(DbSet<>))
            .Select(p => p.PropertyType.GetGenericArguments()[0])
            .ToList();

        Assert.NotEmpty(entityTypes);

        var misplaced = entityTypes
            .Where(t => t.Namespace != "GemeindeApp.Core.Entities")
            .Select(t => t.FullName)
            .ToList();

        Assert.True(
            misplaced.Count == 0,
            "Alle Fach-Entities in ApplicationDbContext müssen in GemeindeApp.Core.Entities liegen: "
            + string.Join(", ", misplaced));
    }
}
