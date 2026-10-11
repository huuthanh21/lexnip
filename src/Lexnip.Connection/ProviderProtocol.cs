using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace Lexnip.Connection;

internal static class ProviderProtocol
{
    internal static string String(JsonElement node, string field) => node.TryGetProperty(field, out var value) &&
        value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";

    internal static ConnectionFailure Failure(int? status, string body, string? requestId, bool refresh = false)
    {
        string code = "http_failure", shape = "unstructured";
        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            if (root.TryGetProperty("error", out var error))
            {
                shape = error.ValueKind == JsonValueKind.Object ? "error-object" : "oauth-error-string";
                code = error.ValueKind == JsonValueKind.Object ? String(error, "code") : error.GetString() ?? code;
                if (code.Length == 0) code = "provider_error";
            }
            else if (root.TryGetProperty("detail", out _)) { shape = "detail"; code = "admission_failure"; }
            else if (root.TryGetProperty("code", out _)) { shape = "stream-error"; code = String(root, "code"); }
        }
        catch (JsonException) { }
        if (code == "invalid_grant" && !refresh)
            return new("connection", code, "The authorization code is no longer usable. Continue with ChatGPT again; the issued registration is retained.", status, requestId, shape);
        if (code == "invalid_client")
            return new("connection", code, "OpenAI rejected the client configuration. Check Lexnip's issued registration before repeating sign-in.", status, requestId, shape);
        if (refresh && code is "invalid_grant" or "invalid_refresh_token" or "token_expired" or
            "refresh_token_expired" or "refresh_token_invalidated" or "refresh_token_reused")
            return new("connection", code, "The saved session can no longer renew. Continue with ChatGPT again.", status, requestId, shape);
        if (code.Length > 120 || code.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '_' or '-'))) code = "unrecognized_provider_code";
        var category = code.Contains("usage_limit") || status == 429 ? "usage-limit" :
            code.Contains("usage_unavailable") || code is "subscription_sharing_user_unavailable" or "subscription_sharing_invalid_user" || status >= 500 ? "connection" :
            code.Contains("not_eligible") || code.Contains("scope") || status is 401 or 403 ? "permission" : "inference";
        var guidance = category switch
        {
            "usage-limit" => "ChatGPT account or app usage limit reached. Review ChatGPT Settings → Usage, then retry when available.",
            "permission" => "ChatGPT plan permission or account eligibility was not accepted. Check the selected account and its granted access.",
            "connection" => "OpenAI is temporarily unavailable. The saved connection is preserved; retry later.",
            _ => "The request could not complete. Check the selected model or retry; no completed definition is available."
        };
        return new(category, code, guidance, status, requestId, shape);
    }

    internal static async Task<InferenceResult> ReadStreamAsync(Stream stream, Stopwatch timer,
        Action<string>? delta, string? requestId, CancellationToken ct)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var text = new StringBuilder();
        var data = new StringBuilder();
        double? first = null;
        while (true)
        {
            var line = await reader.ReadLineAsync(ct);
            if (line is null) break;
            if (line.StartsWith("data:", StringComparison.Ordinal)) data.AppendLine(line[5..].TrimStart());
            if (line.Length != 0 || data.Length == 0) continue;
            var payload = data.ToString(); data.Clear();
            if (payload.Trim() == "[DONE]") continue;
            JsonDocument document;
            try { document = JsonDocument.Parse(payload); }
            catch (JsonException) { throw new ConnectionFailure("inference", "invalid_stream_event", "The provider returned a malformed streaming event.", requestId: requestId); }
            using var parsedEvent = document;
            var root = document.RootElement;
            switch (String(root, "type"))
            {
                case "response.refusal.delta":
                case "response.refusal.done":
                    throw new ConnectionFailure("inference", "refused", "The provider declined this request. Choose another word or retry.", requestId: requestId);
                case "response.output_text.delta":
                    var chunk = String(root, "delta");
                    if (chunk.Length > 0) { first ??= timer.Elapsed.TotalMilliseconds; text.Append(chunk); delta?.Invoke(chunk); }
                    break;
                case "response.failed":
                    var response = root.GetProperty("response");
                    throw Failure(null, response.GetRawText(), requestId);
                case "error": throw Failure(null, root.GetRawText(), requestId);
                case "response.incomplete":
                    throw new ConnectionFailure("inference", "incomplete", "The response was incomplete. Retry the request.", requestId: requestId);
                case "response.completed":
                    if (!root.TryGetProperty("response", out var terminal) || String(terminal, "status") != "completed")
                        throw new ConnectionFailure("inference", "invalid_terminal", "The provider did not confirm a completed response.", requestId: requestId);
                    if (text.Length == 0) throw new ConnectionFailure("inference", "empty_response", "The completed response contained no text.", requestId: requestId);
                    return new(text.ToString(), first ?? timer.Elapsed.TotalMilliseconds, timer.Elapsed.TotalMilliseconds, requestId);
            }
        }
        throw new ConnectionFailure("connection", "interrupted_stream", "The stream ended before completion. Retry the request.", requestId: requestId);
    }
}
