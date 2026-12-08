using GemeindeApp.Web.Services;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace GemeindeApp.ArchitectureTests;

public class OAuthProviderStatusServiceTests
{
    [Theory]
    [InlineData(null, "secret", false)]
    [InlineData("client", null, false)]
    [InlineData("", "secret", false)]
    [InlineData("   ", "secret", false)]
    [InlineData("YOUR_GOOGLE_CLIENT_ID", "real-secret", false)]
    [InlineData("real-client-id", "YOUR_SECRET", false)]
    [InlineData("123456.apps.googleusercontent.com", "GOCSPX-real-secret", true)]
    public void HasValidCredentials_DetectsMissingAndPlaceholderValues(string? key, string? secret, bool expected)
    {
        Assert.Equal(expected, OAuthProviderStatusService.HasValidCredentials(key, secret));
    }

    [Fact]
    public void IsProviderConfigured_ReflectsConfigurationValues()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Authentication:Google:ClientId"] = "google-id",
                ["Authentication:Google:ClientSecret"] = "google-secret",
                ["Authentication:Microsoft:ClientId"] = "YOUR_MS_ID",
                ["Authentication:Microsoft:ClientSecret"] = "ms-secret"
            })
            .Build();

        var svc = new OAuthProviderStatusService(config);

        Assert.True(svc.IsProviderConfigured("Google"));
        Assert.True(svc.IsProviderConfigured("google"));
        Assert.False(svc.IsProviderConfigured("Microsoft"));
        Assert.False(svc.IsProviderConfigured("Facebook"));
    }
}
