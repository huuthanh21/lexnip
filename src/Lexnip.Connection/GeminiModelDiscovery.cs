namespace Lexnip.Connection;

internal static class GeminiModelDiscovery
{
    // Require matching display-name suffixes as well as sibling IDs. A suffix by itself
    // can describe a different model rather than a reasoning setting.
    internal static IReadOnlyList<AvailableModel> Group(IReadOnlyList<AvailableModel> models)
    {
        var candidates = new Dictionary<string, List<(AvailableModel Model, string Effort, string Name)>>(StringComparer.Ordinal);
        foreach (var model in models)
        {
            var split = model.Slug.LastIndexOf('-');
            if (split <= 0 || split == model.Slug.Length - 1 || model.DisplayName == model.Slug) continue;
            var effort = model.Slug[(split + 1)..];
            if (!effort.All(c => c is >= 'a' and <= 'z') || effort is "tiered" or "preview" or "exp" or "lite") continue;
            var name = model.DisplayName.Trim();
            var parenthesized = " (" + effort + ")";
            var plain = " " + effort;
            if (name.EndsWith(parenthesized, StringComparison.OrdinalIgnoreCase)) name = name[..^parenthesized.Length];
            else if (name.EndsWith(plain, StringComparison.OrdinalIgnoreCase)) name = name[..^plain.Length];
            else continue;
            if (string.IsNullOrWhiteSpace(name)) continue;
            var stem = model.Slug[..split];
            // A generation number alone can have Flash and Pro siblings; those aren't reasoning variants.
            if (!stem[(stem.LastIndexOf('-') + 1)..].Any(char.IsAsciiLetter)) continue;
            if (!candidates.TryGetValue(stem, out var list)) candidates[stem] = list = [];
            list.Add((model, effort, name));
        }

        var groups = new Dictionary<string, AvailableModel>(StringComparer.Ordinal);
        var members = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (stem, variants) in candidates)
        {
            if (variants.Count < 2 || variants.Select(v => v.Effort).Distinct(StringComparer.Ordinal).Count() != variants.Count ||
                variants.Any(v => !string.Equals(v.Name, variants[0].Name, StringComparison.OrdinalIgnoreCase))) continue;
            var native = models.FirstOrDefault(m => m.Slug == stem);
            if (native is not null && !string.Equals(native.DisplayName.Trim(), variants[0].Name, StringComparison.OrdinalIgnoreCase)) continue;
            if (variants.Any(v => members.ContainsKey(v.Model.Slug)) || (native is not null && members.ContainsKey(native.Slug))) continue;
            var defaultSlug = native?.Slug ?? variants.FirstOrDefault(v => v.Model.Slug == AntigravityConnection.LegacyFlashLow).Model?.Slug ?? variants[0].Model.Slug;
            groups.Add(stem, new(stem, native?.DisplayName ?? variants[0].Name, null,
                variants.Select(v => new ModelReasoningOption(v.Effort, v.Model.Slug)).ToArray(), defaultSlug));
            foreach (var variant in variants) members.Add(variant.Model.Slug, stem);
            if (native is not null) members.Add(native.Slug, stem);
        }

        var result = new List<AvailableModel>();
        var emitted = new HashSet<string>(StringComparer.Ordinal);
        foreach (var model in models)
        {
            if (!members.TryGetValue(model.Slug, out var stem)) result.Add(model);
            else if (emitted.Add(stem)) result.Add(groups[stem]);
        }
        return result;
    }
}
