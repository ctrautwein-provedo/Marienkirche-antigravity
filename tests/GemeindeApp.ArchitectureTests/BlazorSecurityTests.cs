using System.Reflection;
using ArchUnitNET.xUnit;
using GemeindeApp.Core.Authorization;
using GemeindeApp.Infrastructure.Services;
using GemeindeApp.Web.Components.Layout;
using GemeindeApp.Web.Components.Shared;
using GemeindeApp.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Xunit;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

namespace GemeindeApp.ArchitectureTests;

public class BlazorSecurityTests
{
    private static IEnumerable<Type> GetRoutablePages() =>
        ArchitectureFixture.WebAssembly.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && typeof(ComponentBase).IsAssignableFrom(t))
            .Where(t => t.GetCustomAttributes<RouteAttribute>(inherit: true).Any());

    [Fact]
    public void InternalPortalPages_MustRequireAuthorization()
    {
        var unprotectedInternalPages = GetRoutablePages()
            .Where(t =>
            {
                var ns = t.Namespace ?? string.Empty;
                var isPublic = ns.StartsWith("GemeindeApp.Web.Components.Pages.Public", StringComparison.Ordinal);
                var isAccount = ns.StartsWith("GemeindeApp.Web.Components.Pages.Konto", StringComparison.Ordinal);
                var isError = t.FullName == "GemeindeApp.Web.Components.Pages.Error";
                return !isPublic && !isAccount && !isError;
            })
            .Where(t => !t.GetCustomAttributes<AuthorizeAttribute>(inherit: true).Any())
            .Select(t => t.FullName)
            .ToList();

        Assert.True(
            unprotectedInternalPages.Count == 0,
            "Folgende interne Portal-Seiten haben kein [Authorize]-Attribut: " + string.Join(", ", unprotectedInternalPages));
    }

    [Fact]
    public void AdminPages_MustRequireAdminRole()
    {
        var invalidPages = GetRoutablePages()
            .Where(t => (t.Namespace ?? string.Empty).StartsWith("GemeindeApp.Web.Components.Pages.Admin", StringComparison.Ordinal))
            .Where(t => !HasRoleInAuthorize(t, AppRoles.Admin))
            .Select(t => t.FullName)
            .ToList();

        Assert.True(
            invalidPages.Count == 0,
            "Folgende Admin-Seiten verlangen nicht die Rolle Admin: " + string.Join(", ", invalidPages));
    }

    [Fact]
    public void KirchenvorstandPages_MustRequireKirchenvorstandRole()
    {
        var invalidPages = GetRoutablePages()
            .Where(t => (t.Namespace ?? string.Empty).StartsWith("GemeindeApp.Web.Components.Pages.Kirchenvorstand", StringComparison.Ordinal))
            .Where(t => !HasRoleInAuthorize(t, AppRoles.Kirchenvorstand))
            .Select(t => t.FullName)
            .ToList();

        Assert.True(
            invalidPages.Count == 0,
            "Folgende Kirchenvorstand-Seiten verlangen nicht die Rolle Kirchenvorstand: " + string.Join(", ", invalidPages));
    }

    [Fact]
    public void CmsAdminPages_MustRequireRedakteurRole()
    {
        var invalidPages = GetRoutablePages()
            .Where(t => (t.Namespace ?? string.Empty).StartsWith("GemeindeApp.Web.Components.Pages.Cms", StringComparison.Ordinal))
            .Where(t => !HasRoleInAuthorize(t, AppRoles.Redakteur))
            .Select(t => t.FullName)
            .ToList();

        Assert.True(
            invalidPages.Count == 0,
            "Folgende CMS-Admin-Seiten verlangen nicht die Rolle Redakteur: " + string.Join(", ", invalidPages));
    }

    [Fact]
    public void PublicPagesAndLayouts_MustNotDependOn_InternalPortalServicesOrOnboarding()
    {
        var publicUi = Types().That()
            .ResideInNamespaceMatching(@"^GemeindeApp\.Web\.Components\.Pages\.Public(\.|$)")
            .Or().Are(typeof(PublicLayout), typeof(PublicHeader));

        var forbiddenInternalTypes = Types().That().Are(
            typeof(CouncilService),
            typeof(TicketService),
            typeof(BackupService),
            typeof(OnboardingService),
            typeof(OnboardingUiState),
            typeof(PortalOnboardingOverlay),
            typeof(ChatService),
            typeof(InvitationService));

        var rule = publicUi
            .Should().NotDependOnAny(forbiddenInternalTypes)
            .Because("Öffentliche Webseiten und PublicLayout dürfen keine internen Portal-Services oder den internen Onboarding-Wizard einbinden.");

        rule.Check(ArchitectureFixture.Architecture);
    }

    [Fact]
    public void PublicPages_MustUsePublicLayout()
    {
        var wrongLayoutPages = GetRoutablePages()
            .Where(t => (t.Namespace ?? string.Empty).StartsWith("GemeindeApp.Web.Components.Pages.Public", StringComparison.Ordinal))
            .Where(t =>
            {
                var layoutAttr = t.GetCustomAttribute<LayoutAttribute>(inherit: true);
                return layoutAttr?.LayoutType != typeof(PublicLayout);
            })
            .Select(t => t.FullName)
            .ToList();

        Assert.True(
            wrongLayoutPages.Count == 0,
            "Folgende öffentliche Seiten verwenden nicht @layout PublicLayout: " + string.Join(", ", wrongLayoutPages));
    }

    private static bool HasRoleInAuthorize(Type pageType, string requiredRole)
    {
        var attrs = pageType.GetCustomAttributes<AuthorizeAttribute>(inherit: true);
        return attrs.Any(a =>
            !string.IsNullOrWhiteSpace(a.Roles)
            && a.Roles.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Contains(requiredRole, StringComparer.Ordinal));
    }
}
