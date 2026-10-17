using System.Diagnostics;
using System.Net;
using System.Security.AccessControl;
using System.Text;
using System.Text.Json;

namespace Lexnip.Connection.Checks;

internal static partial class AgentChecks
{
    static async Task RunAntigravityChecksAsync()
    {
        var attempt = new AntigravityOAuthAttempt();
        var query = OAuthAttempt.ParseQuery(new Uri(attempt.AuthorizationUrl()).Query);
        Check(query["code_challenge_method"] == "S256" && query["code_challenge"] != attempt.Verifier && query["state"] != attempt.Verifier,
            "Google OAuth uses PKCE with independent state");
        Check(query["redirect_uri"] == AntigravityOAuthAttempt.RedirectUri && query["access_type"] == "offline" && query["scope"].Contains("/aicode"),
            "Google consent requests Antigravity scope and offline loopback access");
        Reject(() => attempt.AcceptCallback(new Dictionary<string, string> { ["state"] = "wrong", ["code"] = "synthetic" }), "Google callback rejects wrong state");
        Check(attempt.AcceptCallback(new Dictionary<string, string> { ["state"] = attempt.State, ["code"] = "synthetic" }) == "synthetic", "Google callback accepts matching state");
        Reject(() => attempt.AcceptCallback(new Dictionary<string, string> { ["state"] = attempt.State, ["code"] = "synthetic" }), "Google callback is one-time");
        var denied = new AntigravityOAuthAttempt();
        Reject(() => denied.AcceptCallback(new Dictionary<string, string> { ["state"] = denied.State, ["error"] = "denied" }), "Google consent denial fails safely");
        using var missing = JsonDocument.Parse("{\"access_token\":\"synthetic\",\"expires_in\":3600,\"token_type\":\"Bearer\"}");
        Reject(() => AntigravityConnection.ParseTokens(missing.RootElement, null, "fixture", "fixture"), "initial Google consent requires renewable access");

        var directory = Path.Combine(Path.GetTempPath(), "LexnipGoogleChecks-" + Guid.NewGuid());
        try
        {
            var store = new AntigravityStore(directory);
            var fixture = new GoogleFixture();
            using var connection = new AntigravityConnection(fixture, directory);
            await RejectAsync(() => connection.TranslateAsync(sample), "antigravity_not_connected", "Google inference requires a dedicated connection");
            await connection.CompleteSignInAsync(attempt, "synthetic", 0, default);
            var status = await connection.StatusAsync();
            Check(status.Connected && status.Email == "fixture@example.test" && fixture.TokenFields?["code_verifier"] == attempt.Verifier,
                "Google code exchange discovers project and account before saving");
            Check(!Encoding.UTF8.GetString(File.ReadAllBytes(store.DataPath)).Contains("access-fixture") && store.Load()?.RefreshToken == "refresh-fixture",
                "Google credentials survive DPAPI reopen without plaintext storage");
            var acl = new DirectoryInfo(directory).GetAccessControl();
            Check(acl.AreAccessRulesProtected && acl.GetAccessRules(true, true, typeof(System.Security.Principal.SecurityIdentifier)).Count == 1,
                "Google credential directory has owner-only ACL");
            await connection.WarmAsync();
            Check(fixture.Inferences == 0 && fixture.TokenCalls == 1, "Google readiness never consumes an inference");

            var stream = new DefinitionStream();
            var result = await connection.DefineAsync(sample, chunk => stream.Append(chunk));
            Check(result.Definition is { Word: "volition", Headword: "volition" } && stream.Definition == result.Definition.Definition,
                "Google SSE streams meaning and validates eight definition fields");
            using var definitionRequest = JsonDocument.Parse(fixture.Bodies[^1]);
            var request = definitionRequest.RootElement.GetProperty("request");
            Check(request.GetProperty("systemInstruction").GetProperty("parts")[0].GetProperty("text").GetString()!.Contains("dictionary entry") &&
                request.GetProperty("contents").GetArrayLength() == 1 && !request.TryGetProperty("tools", out _),
                "Google requests contain only Lexnip system instruction and current source with no tools");
            var session = request.GetProperty("sessionId").GetString();
            using var definitionSource = JsonDocument.Parse(request.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString()!);
            Check(definitionSource.RootElement.EnumerateObject().Count() == 2 &&
                definitionSource.RootElement.GetProperty("Word").GetString() == sample.Word &&
                definitionSource.RootElement.GetProperty("Context").GetString() == sample.Context,
                "Google definition sends the lookup target and complete context once");
            const string translationContext = "Only this source. Keep this sentence, too.";
            var translated = await connection.TranslateAsync(sample with { Context = translationContext });
            Check(translated.Text == "Tiếng Việt: " + translationContext && translated.Model == AntigravityConnection.Model,
                "Google translation uses selected Gemini and exact source");
            using var translationRequest = JsonDocument.Parse(fixture.Bodies[^1]);
            var translationBody = translationRequest.RootElement.GetProperty("request");
            using var translationSource = JsonDocument.Parse(translationBody.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString()!);
            Check(translationSource.RootElement.EnumerateObject().Count() == 1 &&
                translationSource.RootElement.GetProperty("Source").GetString() == translationContext,
                "Google translation sends only the complete captured context as source");
            Check(translationBody.GetProperty("contents").GetArrayLength() == 1 && translationBody.GetProperty("sessionId").GetString() != session &&
                !fixture.Bodies[^1].Contains("volition"), "Google consecutive requests retain no previous lookup conversation");
            Check(fixture.AllGoogleHosts && fixture.BearerOnly, "Google tokens stay on allowlisted Google hosts without API keys");

            var saved = store.Load()!;
            store.Save(saved with { ExpiresAt = DateTimeOffset.UtcNow.AddSeconds(-1) });
            await Task.WhenAll(connection.TranslateAsync(sample), connection.TranslateAsync(sample));
            Check(fixture.TokenCalls == 2 && store.Load()?.AccessToken == "renewed-fixture" && store.Load()?.RefreshToken == "refresh-fixture" &&
                fixture.TokenFields?["client_id"] == saved.ClientId, "Google overlapping requests serialize refresh and preserve omitted refresh token");
            fixture.BadTokens = true;
            await RejectAsync(() => connection.CompleteSignInAsync(attempt, "synthetic", 0, default), "antigravity_invalid_tokens", "incomplete replacement Google credentials are rejected");
            Check(store.Load()?.AccessToken == "renewed-fixture", "failed Google reconnect preserves previous account"); fixture.BadTokens = false;

            await RejectAsync(() => connection.DefineAsync(sample with { Word = "invalid" }), "invalid_definition_format", "Google rejects definition for a different lookup target");
            foreach (var (trigger, code) in new[] { ("tool", "antigravity_unexpected_tool"), ("truncated", "antigravity_incomplete"),
                ("empty", "antigravity_incomplete"), ("malformed", "antigravity_invalid_response"), ("error", "antigravity_stream_error"),
                ("limit", "antigravity_quota"), ("denied", "antigravity_permission") })
                await RejectAsync(() => connection.TranslateAsync(sample with { Context = trigger }), code, "Google safely rejects " + trigger);
            using var cancel = new CancellationTokenSource(100);
            try { await connection.TranslateAsync(sample with { Context = "stall" }, cancel.Token); throw new InvalidOperationException("Not cancelled."); }
            catch (OperationCanceledException) { Check(true, "Google cancellation interrupts a pending HTTP response"); }
            Check((await connection.TranslateAsync(sample)).Text.Length > 0, "Google cancellation leaves the next independent request usable");

            var disposable = new AntigravityConnection(new GoogleFixture(), directory);
            var pending = disposable.TranslateAsync(sample with { Context = "stall" });
            disposable.Dispose();
            try { await pending; throw new InvalidOperationException("Disposal did not cancel."); }
            catch (OperationCanceledException) { Check(true, "Google disposal cancels active work for Quit and switching"); }
            await connection.SignOutAsync();
            Check(!(await connection.StatusAsync()).Connected && !File.Exists(store.DataPath), "Google disconnect removes only its own encrypted credentials");
            try { await connection.CompleteSignInAsync(attempt, "synthetic", 0, default); throw new InvalidOperationException("Old consent revived."); }
            catch (OperationCanceledException) { Check(!File.Exists(store.DataPath), "Google late sign-in cannot revive a disconnected session"); }
            store.Save(saved with { ExpiresAt = DateTimeOffset.UtcNow.AddSeconds(-1) }); fixture.Revoked = true;
            await RejectAsync(() => connection.WarmAsync(), "antigravity_invalid_grant", "Google revoked refresh token requires reconnect");
            Check(!File.Exists(store.DataPath), "Google invalid grant removes unusable credentials");
        }
        finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
    }

    sealed class GoogleFixture : HttpMessageHandler
    {
        internal int TokenCalls, Inferences;
        internal bool BadTokens, Revoked, AllGoogleHosts = true, BearerOnly = true;
        internal Dictionary<string, string>? TokenFields;
        internal readonly List<string> Bodies = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            AllGoogleHosts &= request.RequestUri!.Host.EndsWith(".googleapis.com", StringComparison.Ordinal);
            if (request.RequestUri.Host == "oauth2.googleapis.com")
            {
                TokenCalls++; TokenFields = OAuthAttempt.ParseQuery(await request.Content!.ReadAsStringAsync(ct));
                if (Revoked) return Json("{\"error\":\"invalid_grant\",\"error_description\":\"secret-provider-error\"}", HttpStatusCode.BadRequest);
                return Json(JsonSerializer.Serialize(new { access_token = TokenCalls == 1 ? "access-fixture" : "renewed-fixture",
                    refresh_token = BadTokens ? null : TokenFields["grant_type"] == "authorization_code" ? "refresh-fixture" : null,
                    expires_in = 3600, token_type = "Bearer" }));
            }
            BearerOnly &= request.Headers.Authorization?.Scheme == "Bearer" && !request.RequestUri.Query.Contains("key=");
            if (request.RequestUri.AbsolutePath.Contains("loadCodeAssist")) return Json("{\"cloudaicompanionProject\":{\"id\":\"fixture-project\"}}");
            if (request.RequestUri.AbsolutePath.Contains("userinfo")) return Json("{\"email\":\"fixture@example.test\"}");
            Inferences++;
            var body = await request.Content!.ReadAsStringAsync(ct); Bodies.Add(body);
            using var document = JsonDocument.Parse(body);
            var source = document.RootElement.GetProperty("request").GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString()!;
            using var data = JsonDocument.Parse(source);
            var definition = data.RootElement.TryGetProperty("Word", out var word);
            var trigger = definition ? word.GetString()! : data.RootElement.GetProperty("Source").GetString()!;
            if (trigger == "stall") { await Task.Delay(30000, ct); }
            if (trigger == "limit") return Json("secret-quota", HttpStatusCode.TooManyRequests);
            if (trigger == "denied") return Json("secret-identity", HttpStatusCode.Forbidden);
            if (trigger == "malformed") return Sse("data: secret-malformed\n\n");
            if (trigger == "error") return Sse("data: {\"error\":{\"message\":\"secret-token\"}}\n\n");
            if (trigger == "tool") return Sse("data: {\"candidates\":[{\"content\":{\"parts\":[{\"functionCall\":{}}]}}]}\n\n");
            var output = definition ? JsonSerializer.Serialize(new { definition = "The ability to choose by one's own will.",
                word = trigger == "invalid" ? "wrong" : trigger, headword = trigger, partOfSpeech = "noun",
                usageLabels = new[] { "formal" }, synonyms = new[] { "will" }, ipa = "vəˈlɪʃən", cefrLevel = "C1" }) : "Tiếng Việt: " + trigger;
            var chunks = trigger == "empty" ? "" : Frame(output[..(output.Length / 2)]) + Frame(output[(output.Length / 2)..]);
            if (trigger != "truncated") chunks += "data: {\"response\":{\"candidates\":[{\"finishReason\":\"STOP\"}]}}\n\ndata: [DONE]\n\n";
            return Sse(chunks);
        }
        static string Frame(string text) => "data: " + JsonSerializer.Serialize(new { response = new { candidates = new[] {
            new { content = new { parts = new object[] { new { text = "hidden reasoning", thought = true }, new { text } } } } } } }) + "\n\n";
        static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK) => new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        static HttpResponseMessage Sse(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "text/event-stream") };
    }
}
