using ReflectionAssembly = System.Reflection.Assembly;
using ArchUnitNET.Domain;
using ArchUnitNET.Loader;
using GemeindeApp.Core.Authorization;
using GemeindeApp.Infrastructure.Data;
using GemeindeApp.Web.Services;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

namespace GemeindeApp.ArchitectureTests;

public static class ArchitectureFixture
{
    public static readonly ReflectionAssembly CoreAssembly = typeof(AppRoles).Assembly;
    public static readonly ReflectionAssembly InfrastructureAssembly = typeof(ApplicationDbContext).Assembly;
    public static readonly ReflectionAssembly WebAssembly = typeof(UserContextService).Assembly;

    public static readonly Architecture Architecture = new ArchLoader()
        .LoadAssemblies(CoreAssembly, InfrastructureAssembly, WebAssembly)
        .Build();

    public static readonly IObjectProvider<IType> CoreLayer =
        Types().That().ResideInAssembly(CoreAssembly).As("Core Layer");

    public static readonly IObjectProvider<IType> InfrastructureLayer =
        Types().That().ResideInAssembly(InfrastructureAssembly).As("Infrastructure Layer");

    public static readonly IObjectProvider<IType> WebLayer =
        Types().That().ResideInAssembly(WebAssembly).As("Web Layer");

    public static readonly IObjectProvider<IType> EntitiesLayer =
        Types().That().ResideInNamespaceMatching(@"^GemeindeApp\.Core\.Entities(\.|$)").As("Domain Entities");
}
