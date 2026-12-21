using System.Globalization;

namespace Lexnip.Connection;

public static class TranslationLanguages
{
    public static IReadOnlyList<CultureInfo> All { get; } = CultureInfo.GetCultures(CultureTypes.NeutralCultures)
        .Where(culture => culture.Name.Length > 0)
        .Select(CultureInfo.ReadOnly)
        .OrderBy(culture => culture.EnglishName, StringComparer.OrdinalIgnoreCase)
        .ToList().AsReadOnly();

    public static CultureInfo Resolve(string? tag) =>
        All.FirstOrDefault(culture => culture.Name.Equals(tag, StringComparison.OrdinalIgnoreCase))
        ?? CultureInfo.GetCultureInfo("vi");
}
