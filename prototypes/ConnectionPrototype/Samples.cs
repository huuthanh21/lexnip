using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using Lexnip.Connection;

namespace ConnectionPrototype;

internal static class Samples
{
    internal static readonly LookupSample[] All =
    [
        new("volition", "By sheer volition, the detective resisted the urge to confess.",
            "Nobody forced him to stay quiet. By sheer volition, the detective resisted the urge to confess. The choice was his alone."),
        new("inland", "The detective followed the road inland, away from the coast.",
            "The port disappeared behind him. The detective followed the road inland, away from the coast. Fields replaced the sea."),
        new("empire", "The old empire had collapsed, leaving its provinces to govern themselves.",
            "The map still showed a single border. The old empire had collapsed, leaving its provinces to govern themselves. Its former capital had little authority.")
    ];
}

internal sealed class DefinitionProbe
{
    private readonly Stopwatch timer = Stopwatch.StartNew();
    private readonly StringBuilder text = new();
    internal double? FirstDefinitionMs { get; private set; }
    internal void Append(string chunk)
    {
        text.Append(chunk);
        if (FirstDefinitionMs is null && Regex.IsMatch(text.ToString(), @"(?im)^Definition:\s*\S"))
            FirstDefinitionMs = timer.Elapsed.TotalMilliseconds;
    }
    internal static (string Part, string Definition) Validate(string text, string word)
    {
        string Field(string name) => Regex.Match(text, @"(?im)^" + name + @":\s*([^\r\n]+)").Groups[1].Value.Trim();
        var actualWord = Field("Word"); var part = Field("Part of speech"); var definition = Field("Definition");
        if (!actualWord.Equals(word, StringComparison.OrdinalIgnoreCase) || part.Length == 0 || definition.Length == 0)
            throw new ConnectionFailure("inference", "invalid_definition_format", "The response did not contain the expected word, part of speech and definition. Try another model or Retry.");
        return (part, definition);
    }
}
