using System.Reflection;
using System.Runtime.CompilerServices;
using ArchUnitNET.xUnit;
using GemeindeApp.Web.Services;
using Xunit;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

namespace GemeindeApp.ArchitectureTests;

public class ConventionsAndSafetyTests
{
    [Fact]
    public void OnlySafeMarkdownRenderer_MayDependDirectlyOn_Markdig()
    {
        var markdigTypes = Types().That().ResideInNamespaceMatching(@"^Markdig(\.|$)");

        var rule = Types().That().Are(ArchitectureFixture.WebLayer)
            .And().AreNot(typeof(SafeMarkdownRenderer))
            .Should().NotDependOnAny(markdigTypes)
            .Because("Jede Markdown-Konvertierung muss zentral über SafeMarkdownRenderer laufen (XSS-Schutz & URL-Allowlist).");

        rule.Check(ArchitectureFixture.Architecture);
    }

    [Fact]
    public void BusinessLogicAndServices_MustNotContainAsyncVoidMethods()
    {
        var assembliesToInspect = new[]
        {
            ArchitectureFixture.CoreAssembly,
            ArchitectureFixture.InfrastructureAssembly
        };

        var candidateTypes = assembliesToInspect
            .SelectMany(a => a.GetTypes())
            .Concat(ArchitectureFixture.WebAssembly.GetTypes()
                .Where(t => (t.Namespace ?? string.Empty).StartsWith("GemeindeApp.Web.Services", StringComparison.Ordinal)));

        var asyncVoidMethods = candidateTypes
            .Where(t => t.IsClass && !t.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false))
            .SelectMany(t => t.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            .Where(m => m.ReturnType == typeof(void)
                && m.IsDefined(typeof(AsyncStateMachineAttribute), inherit: false))
            .Select(m => $"{m.DeclaringType?.FullName}.{m.Name}")
            .ToList();

        Assert.True(
            asyncVoidMethods.Count == 0,
            "async void Methoden in Core/Infrastructure/Services können unbehandelte Prozessabstürze auslösen: "
            + string.Join(", ", asyncVoidMethods));
    }
}
