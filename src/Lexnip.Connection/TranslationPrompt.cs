using System.Text.Json;

namespace Lexnip.Connection;

internal static class TranslationPrompt
{
    internal static string Instruction(LookupSample sample) =>
        $"Translate the source text into natural {sample.TranslationLanguageName}. Wrap the translated equivalent of the <lookup> {(sample.IsPhrase ? "phrase" : "word")} in <lookup>...</lookup>.\n" +
        LookupApplication.PromptGuidance;
    internal static string Source(LookupSample sample)
    {
        int start = sample.TargetStart;
        if (start < 0 || start > sample.Context.Length - sample.Word.Length ||
            !sample.Context.AsSpan(start, sample.Word.Length).Equals(sample.Word, StringComparison.OrdinalIgnoreCase))
            start = sample.Context.IndexOf(sample.Word, StringComparison.OrdinalIgnoreCase);
        var text = start < 0 ? sample.Context : sample.Context.Insert(start + sample.Word.Length, "</lookup>").Insert(start, "<lookup>");
        return sample.SourceApplication?.PromptInput + "Source:\n" + text;
    }
    internal static string Create(LookupSample sample) => Instruction(sample) + "\n" + Source(sample);
    internal static object Schema => new
    {
        type = "object", properties = new { translation = new { type = "string" } },
        required = new[] { "translation" }, additionalProperties = false
    };
    internal static object TextConfig => new
    {
        format = new { type = "json_schema", name = "lexnip_translation", strict = true, schema = Schema }
    };
    internal static (string Text, TranslationHighlight? Highlight) Parse(string text)
    {
        try
        {
            using var document = JsonDocument.Parse(text);
            if (document.RootElement.ValueKind != JsonValueKind.Object) throw InvalidTranslation();
            var fields = document.RootElement.EnumerateObject().ToArray();
            if (fields.Length != 1 || fields[0].Name != "translation" || fields[0].Value.ValueKind != JsonValueKind.String)
                throw InvalidTranslation();
            var translation = fields[0].Value.GetString()!.Trim();
            if (translation.Length == 0) throw InvalidTranslation();
            int start = translation.IndexOf("<lookup>", StringComparison.Ordinal), end = translation.IndexOf("</lookup>", StringComparison.Ordinal);
            if (start < 0 && end < 0) return (translation, null);
            if (start < 0 || end <= start + 8 || translation.IndexOf("<lookup>", start + 8, StringComparison.Ordinal) >= 0 ||
                translation.IndexOf("</lookup>", end + 9, StringComparison.Ordinal) >= 0) throw InvalidTranslation();
            var target = translation[(start + 8)..end];
            if (target.Trim().Length != target.Length) throw InvalidTranslation();
            return (translation.Remove(end, 9).Remove(start, 8), new(start, target));
        }
        catch (JsonException) { throw InvalidTranslation(); }
    }
    static ConnectionFailure InvalidTranslation() => new("inference", "invalid_translation_format", "The provider returned an invalid translation. Retry translation.");
}
