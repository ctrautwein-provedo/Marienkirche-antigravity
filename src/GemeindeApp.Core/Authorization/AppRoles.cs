namespace GemeindeApp.Core.Authorization;

public static class AppRoles
{
    public const string Admin = "Admin";
    public const string GottesdienstPlaner = "GottesdienstPlaner";
    public const string Redakteur = "Redakteur";
    public const string Kirchenvorstand = "Kirchenvorstand";
    public const string Benutzer = "Benutzer";

    public static readonly string[] All = [Admin, GottesdienstPlaner, Redakteur, Kirchenvorstand, Benutzer];
}
