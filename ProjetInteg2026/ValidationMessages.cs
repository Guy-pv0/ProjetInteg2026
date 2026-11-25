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
    public static string ProposalTitleRequired => Get(nameof(ProposalTitleRequired));
    public static string ProposalTitleLength => Get(nameof(ProposalTitleLength));
    public static string ProposalDescriptionRequired => Get(nameof(ProposalDescriptionRequired));
    public static string ProposalDescriptionLength => Get(nameof(ProposalDescriptionLength));
    public static string ProposalDateRequired => Get(nameof(ProposalDateRequired));
    public static string ProposalLocationRequired => Get(nameof(ProposalLocationRequired));
    public static string ProposalLocationLength => Get(nameof(ProposalLocationLength));
    public static string ProposalCapacityRequired => Get(nameof(ProposalCapacityRequired));
    public static string ProposalCapacityRange => Get(nameof(ProposalCapacityRange));
    public static string ProposalImageInvalid => Get(nameof(ProposalImageInvalid));
    public static string ActivityImageInvalid => Get(nameof(ActivityImageInvalid));
    public static string ProposalNameRequired => Get(nameof(ProposalNameRequired));
    public static string ProposalNameLength => Get(nameof(ProposalNameLength));

    private static string Get(string key) =>
        Resources.GetString(key, CultureInfo.CurrentUICulture) ?? key;
}
