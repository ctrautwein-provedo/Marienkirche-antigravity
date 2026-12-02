namespace GemeindeApp.Web.Services;

public sealed record OAuthProviderInfo(string Scheme, string DisplayName, bool IsConfigured);

public sealed class OAuthProviderStatusService
{
    public IReadOnlyList<OAuthProviderInfo> Providers { get; }

    public OAuthProviderStatusService(IConfiguration configuration)
    {
        Providers =
        [
            new OAuthProviderInfo(
                "Google",
                "Google",
                HasValidCredentials(configuration["Authentication:Google:ClientId"], configuration["Authentication:Google:ClientSecret"])),
            new OAuthProviderInfo(
                "Microsoft",
                "Microsoft",
                HasValidCredentials(configuration["Authentication:Microsoft:ClientId"], configuration["Authentication:Microsoft:ClientSecret"])),
            new OAuthProviderInfo(
                "Facebook",
                "Facebook",
                HasValidCredentials(configuration["Authentication:Facebook:AppId"], configuration["Authentication:Facebook:AppSecret"]))
        ];
    }

    public bool IsProviderConfigured(string scheme) =>
        Providers.Any(p => string.Equals(p.Scheme, scheme, StringComparison.OrdinalIgnoreCase) && p.IsConfigured);

    public static bool HasValidCredentials(string? key, string? secret)
    {
        if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(secret))
        {
            return false;
        }

        return !key.StartsWith("YOUR_", StringComparison.OrdinalIgnoreCase)
            && !secret.StartsWith("YOUR_", StringComparison.OrdinalIgnoreCase);
    }
}
