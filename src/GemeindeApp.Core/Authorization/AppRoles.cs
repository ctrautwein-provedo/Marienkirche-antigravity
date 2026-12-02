namespace GemeindeApp.Core.Authorization;

public static class AppRoles
{
    public const string Admin = "Admin";
    public const string GottesdienstPlaner = "GottesdienstPlaner";
    public const string Benutzer = "Benutzer";

    public static readonly string[] All = [Admin, GottesdienstPlaner, Benutzer];
}
