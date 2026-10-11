using System.Text.Json;
using Lexnip.Connection;

namespace ConnectionPrototype;

// Explicit metadata fields only: never pass token responses, authorization URLs, account emails or source text.
internal static class Evidence
{
    internal static string PathName => Path.Combine(AppContext.BaseDirectory, "connection-diagnostics.log");
    internal static void Write(string action, object metadata)
    {
        var line = JsonSerializer.Serialize(new { time = DateTimeOffset.UtcNow, pid = Environment.ProcessId, action, metadata });
        File.AppendAllText(PathName, line + Environment.NewLine);
    }
    internal static void Result(string kind, string model, int sampleIndex, InferenceResult result, double? definitionMs = null) =>
        Write("inference-completed", new { kind, model = result.Model ?? model, result.ReasoningEffort, structuredDefinition = result.Definition is not null, sampleIndex, result.FirstTextMs, definitionMs,
            result.CompletedMs, result.RequestId, definitionTargetMet = definitionMs.HasValue ? definitionMs < 3000 : (bool?)null });
    internal static string SafeFailure(Exception ex)
    {
        if (ex is ConnectionFailure f) { Write("failure", new { f.Category, f.Code, f.Status, f.RequestId, f.BodyShape }); return f.ToString(); }
        var code = ex switch
        {
            OperationCanceledException => "cancelled_or_timeout",
            System.Net.Http.HttpRequestException => "network_unavailable",
            System.Security.Cryptography.CryptographicException => "credential_protection_failed",
            _ => "unexpected_failure"
        };
        Write("failure", new { code });
        return code + ": The operation could not complete. The saved connection is preserved. Retry or check local prerequisites.";
    }
}
