namespace Lexnip.Connection;

internal static class ModelPolicy
{
    internal static string? DefaultEffort(string model) => model switch
    {
        "gpt-6.1-sol" or "gpt-6-astra" => "low",
        "gpt-6-sol" or "gpt-6-luna" or "gpt-5.6-luna" => "none",
        _ => null
    };
    internal static string? ValidateEffort(string model, string? requested)
    {
        var effort = requested ?? DefaultEffort(model);
        var allowed = model switch
        {
            "gpt-6.1-sol" or "gpt-6-astra" => new[] { "low", "medium", "high", "xhigh", "max" },
            "gpt-6-sol" or "gpt-6-luna" or "gpt-5.6-luna" => new[] { "none", "low", "medium", "high", "xhigh", "max" },
            _ => Array.Empty<string>()
        };
        if (effort is not null && !allowed.Contains(effort, StringComparer.Ordinal))
            throw new ConnectionFailure("inference", "unsupported_reasoning_effort", "This model's requested reasoning setting has not been verified. Use a supported setting.");
        return effort;
    }
}
