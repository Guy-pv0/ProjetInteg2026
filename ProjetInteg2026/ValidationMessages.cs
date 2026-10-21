using System.Globalization;
using System.Resources;

namespace ProjetInteg2026;

public static class ValidationMessages
{
    private static readonly ResourceManager Resources = new(
        "ProjetInteg2026.Resources.SharedResource",
        typeof(SharedResource).Assembly);

    public static string CitizenNameRequired => Get(nameof(CitizenNameRequired));
    public static string CitizenNameLength => Get(nameof(CitizenNameLength));
    public static string CitizenFirstNameRequired => Get(nameof(CitizenFirstNameRequired));
    public static string CitizenFirstNameLength => Get(nameof(CitizenFirstNameLength));
    public static string CitizenEmailRequired => Get(nameof(CitizenEmailRequired));
    public static string CitizenEmailInvalid => Get(nameof(CitizenEmailInvalid));
    public static string CitizenTelephoneRequired => Get(nameof(CitizenTelephoneRequired));
    public static string CitizenTelephoneFormat => Get(nameof(CitizenTelephoneFormat));

    private static string Get(string key) =>
        Resources.GetString(key, CultureInfo.CurrentUICulture) ?? key;
}
