namespace Lexnip.Connection;

internal static class AntigravityCliCatalog
{
    internal static IReadOnlyList<AvailableModel> Parse(string output)
    {
        var models = new List<AvailableModel>();
        var slugs = new HashSet<string>(StringComparer.Ordinal);
        foreach (var line in output.Split('\n'))
        {
            var row = line.Trim();
            if (row.Length == 0 || row == "Fetching available models...") continue;
            var fields = row.Split('\t');
            var slug = fields[0].Trim();
            if (!slug.StartsWith("gemini-", StringComparison.Ordinal)) continue;
            if (fields.Length != 2 || slug.Length == "gemini-".Length ||
                !slug.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c is '-' or '.') ||
                string.IsNullOrWhiteSpace(fields[1]) || !slugs.Add(slug))
                throw InvalidCatalog();
            models.Add(new(slug, fields[1].Trim()));
        }
        if (models.Count == 0) throw InvalidCatalog();

        var groups = new Dictionary<string, List<(AvailableModel Model, string Effort, string Name)>>(StringComparer.Ordinal);
        foreach (var model in models)
        {
            var split = model.Slug.LastIndexOf('-');
            var effort = model.Slug[(split + 1)..];
            if (effort is not ("low" or "medium" or "high" or "xhigh")) continue;
            var suffix = " (" + effort + ")";
            if (!model.DisplayName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) continue;
            var name = model.DisplayName[..^suffix.Length].TrimEnd();
            if (name.Length == 0) throw InvalidCatalog();
            var stem = model.Slug[..split];
            if (!groups.TryGetValue(stem, out var variants)) groups[stem] = variants = [];
            if (variants.Count > 0 && !string.Equals(variants[0].Name, name, StringComparison.OrdinalIgnoreCase))
                throw InvalidCatalog();
            variants.Add((model, effort, name));
        }

        var result = new List<AvailableModel>();
        var emitted = new HashSet<string>(StringComparer.Ordinal);
        string[] effortOrder = ["low", "medium", "high", "xhigh"];
        foreach (var model in models)
        {
            var stem = model.Slug[..model.Slug.LastIndexOf('-')];
            if (groups.ContainsKey(model.Slug)) stem = model.Slug;
            else if (!groups.TryGetValue(stem, out var options) || !options.Any(v => v.Model == model))
            {
                result.Add(model);
                continue;
            }
            if (!emitted.Add(stem)) continue;
            var variants = groups[stem].OrderBy(v => Array.IndexOf(effortOrder, v.Effort)).ToArray();
            result.Add(new(stem, variants[0].Name, variants[0].Effort,
                variants.Select(v => new ModelReasoningOption(v.Effort, v.Model.Slug)).ToArray(), variants[0].Model.Slug));
        }
        return result;
    }

    private static ConnectionFailure InvalidCatalog() =>
        new("inference", "invalid_model_catalog", "Antigravity returned an invalid model catalog.");
}
