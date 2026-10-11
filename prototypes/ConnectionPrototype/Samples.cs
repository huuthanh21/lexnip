using System.Diagnostics;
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
            "The map still showed a single border. The old empire had collapsed, leaving its provinces to govern themselves. Its former capital had little authority."),
        new("synthetic", "The coat was made from synthetic fabric rather than natural wool.",
            "The material was manufactured in a factory. The coat was made from synthetic fabric rather than natural wool.")
    ];
}

internal sealed class DefinitionProbe
{
    private readonly Stopwatch timer = Stopwatch.StartNew();
    private readonly DefinitionStream stream = new();
    internal string CurrentDefinition => stream.Definition;
    internal double? FirstDefinitionMs { get; private set; }
    internal void Append(string chunk)
    {
        stream.Append(chunk);
        if (FirstDefinitionMs is null && !string.IsNullOrWhiteSpace(stream.Definition))
            FirstDefinitionMs = timer.Elapsed.TotalMilliseconds;
    }
    internal static (string Part, string Definition) Validate(string text, string word)
    {
        var definition = DefinitionFormat.Parse(text, word);
        return (definition.PartOfSpeech, definition.Definition);
    }
}
