using Lexnip.Connection;

namespace Lexnip.Connection.Checks;

internal static partial class AgentChecks
{
    internal static void RunAntigravityCliCatalogChecks()
    {
        const string output = """
            Fetching available models...
            gemini-helium-high	Gemini Helium (High)
            gemini-helium-xhigh	Gemini Helium (Xhigh)
            gemini-helium-medium	Gemini Helium (Medium)
            gemini-helium-low	Gemini Helium (Low)
            claude-other	Claude Other
            gemini-4-hydrogen-high	Gemini 4 Hydrogen (High)
            gemini-4-hydrogen-xhigh	Gemini 4 Hydrogen (Xhigh)
            gemini-4-hydrogen-medium	Gemini 4 Hydrogen (Medium)
            gemini-4-hydrogen-low	Gemini 4 Hydrogen (Low)
            """;
        var models = AntigravityCliCatalog.Parse(output);
        Check(models.Select(m => m.Slug).SequenceEqual(new[] { "gemini-helium", "gemini-4-hydrogen" }),
            "CLI catalog groups Gemini models and filters other providers");
        foreach (var model in models)
        {
            Check(model.DefaultReasoning == "low" && model.DefaultModelSlug == model.Slug + "-low" &&
                model.ReasoningOptions!.Select(o => (o.Effort, o.ModelSlug)).SequenceEqual(new (string, string?)[] {
                    ("low", model.Slug + "-low"), ("medium", model.Slug + "-medium"),
                    ("high", model.Slug + "-high"), ("xhigh", model.Slug + "-xhigh") }),
                "CLI catalog preserves each native model slug and selects low by default");
        }
        var single = AntigravityCliCatalog.Parse("gemini-future\tGemini Future\ngemini-other-high\tGemini Other (High)");
        Check(single[0].Slug == "gemini-future" && single[1].DefaultModelSlug == "gemini-other-high",
            "CLI catalog keeps standalone models and defaults to an available variant");
        var baseAndVariant = AntigravityCliCatalog.Parse("gemini-example\tGemini Example\ngemini-example-low\tGemini Example (Low)");
        Check(baseAndVariant.Single().DefaultModelSlug == "gemini-example-low", "CLI catalog does not emit duplicate picker IDs for a base model and its variants");
        Reject(() => AntigravityCliCatalog.Parse("Fetching available models...\nclaude\tClaude"), "CLI catalog rejects no Gemini models");
        Reject(() => AntigravityCliCatalog.Parse("gemini-broken\t"), "CLI catalog rejects malformed Gemini rows");
        Reject(() => AntigravityCliCatalog.Parse("gemini-a\tA\ngemini-a\tA"), "CLI catalog rejects duplicate model IDs");
    }
}
