using ArchUnitNET.xUnit;
using Xunit;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

namespace GemeindeApp.ArchitectureTests;

public class LayerDependencyTests
{
    [Fact]
    public void Core_ShouldNotDependOn_InfrastructureOrWeb()
    {
        var rule = Types().That().Are(ArchitectureFixture.CoreLayer)
            .Should().NotDependOnAny(ArchitectureFixture.InfrastructureLayer)
            .AndShould().NotDependOnAny(ArchitectureFixture.WebLayer)
            .Because("Core enthält reine Domänenmodelle und Fachlogik ohne Infrastruktur- oder UI-Abhängigkeiten.");

        rule.Check(ArchitectureFixture.Architecture);
    }

    [Fact]
    public void Core_ShouldNotDependOn_EfCoreOrBlazorComponents()
    {
        var efCoreTypes = Types().That().ResideInNamespaceMatching(@"^Microsoft\.EntityFrameworkCore(\.|$)");
        var blazorTypes = Types().That().ResideInNamespaceMatching(@"^Microsoft\.AspNetCore\.Components(\.|$)");

        var rule = Types().That().Are(ArchitectureFixture.CoreLayer)
            .Should().NotDependOnAny(efCoreTypes)
            .AndShould().NotDependOnAny(blazorTypes)
            .Because("Core darf weder von EF Core noch von Blazor-UI-Komponenten abhängen.");

        rule.Check(ArchitectureFixture.Architecture);
    }

    [Fact]
    public void Infrastructure_ShouldNotDependOn_WebOrBlazorComponents()
    {
        var blazorTypes = Types().That().ResideInNamespaceMatching(@"^Microsoft\.AspNetCore\.Components(\.|$)");

        var rule = Types().That().Are(ArchitectureFixture.InfrastructureLayer)
            .Should().NotDependOnAny(ArchitectureFixture.WebLayer)
            .AndShould().NotDependOnAny(blazorTypes)
            .Because("Infrastructure darf keine Abhängigkeiten zur Präsentationsschicht (Web/Blazor) haben.");

        rule.Check(ArchitectureFixture.Architecture);
    }

    [Fact]
    public void DomainEntities_ShouldNotDependOn_InfrastructureOrCalendarEngines()
    {
        var calendarTypes = Types().That().ResideInNamespaceMatching(@"^GemeindeApp\.Core\.Calendar(\.|$)");

        var rule = Types().That().Are(ArchitectureFixture.EntitiesLayer)
            .Should().NotDependOnAny(ArchitectureFixture.InfrastructureLayer)
            .AndShould().NotDependOnAny(calendarTypes)
            .Because("Domänen-Entities sollen reine Datenmodelle ohne Service- oder Engine-Abhängigkeiten bleiben.");

        rule.Check(ArchitectureFixture.Architecture);
    }

    [Fact]
    public void CalendarDomain_ShouldNotDependOn_InfrastructureOrWeb()
    {
        var rule = Types().That().ResideInNamespaceMatching(@"^GemeindeApp\.Core\.Calendar(\.|$)")
            .Should().NotDependOnAny(ArchitectureFixture.InfrastructureLayer)
            .AndShould().NotDependOnAny(ArchitectureFixture.WebLayer)
            .Because("Kalender- und Serienlogik in Core muss unabhängig von Datenbank und UI testbar bleiben.");

        rule.Check(ArchitectureFixture.Architecture);
    }
}
