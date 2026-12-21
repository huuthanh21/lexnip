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
            var catalog = await connection.ModelCatalogAsync();
            Check(catalog.AccountKey == await connection.ModelCatalogAccountAsync() && !catalog.AccountKey.Contains("fixture") &&
                catalog.Models.Select(m => m.Slug).SequenceEqual(new[] { "gemini-3.8-flash", "gemini-2.5-pro" }) && fixture.CatalogRequestValid &&
                catalog.Models[0].DefaultModelSlug == AntigravityConnection.LegacyFlashLow && catalog.Models[0].DefaultReasoning is null &&
                catalog.Models[0].ReasoningOptions!.Select(x => (x.Effort, x.ModelSlug!)).SequenceEqual(new[] {
                    ("low", "gemini-3.8-flash-low"), ("high", "gemini-3.8-flash-high") }),
                "Google catalog groups corroborated variants, retains exact IDs and filters non-text entries");
            CheckGeminiCatalogGroups();
            var original = store.Load()!;
            store.Save(original with { Email = "other@example.test" });
            Check(await connection.ModelCatalogAccountAsync() != catalog.AccountKey, "Google catalog isolates accounts sharing a project");
            store.Save(original with { Email = null });
            var anonymousKey = await connection.ModelCatalogAccountAsync();
            store.Save(original with { Email = null, GrantId = Guid.NewGuid().ToString("N") });
            Check(anonymousKey != await connection.ModelCatalogAccountAsync(), "Google accounts without email use distinct grant IDs");
            store.Save(original);
            var variant = await connection.TranslateAsync(sample, model: "gemini-3.8-flash-high", reasoningEffort: "high");
            using (var variantBody = JsonDocument.Parse(fixture.Bodies[^1]))
                Check(variant.Model == "gemini-3.8-flash-high" && variant.ReasoningEffort == "high" &&
                    variantBody.RootElement.GetProperty("model").GetString() == variant.Model &&
                    !variantBody.RootElement.GetProperty("request").GetProperty("generationConfig").TryGetProperty("thinkingConfig", out _), "Google sends the selected native model ID unchanged");
            var tiered = await connection.TranslateAsync(sample, model: AntigravityConnection.Model, reasoningEffort: "high");
            using (var tieredBody = JsonDocument.Parse(fixture.Bodies[^1]))
            {
                var tieredGeneration = tieredBody.RootElement.GetProperty("request").GetProperty("generationConfig");
                Check(tiered.Model == "gemini-3.8-flash-tiered" && tiered.ReasoningEffort == "high" &&
                    tieredGeneration.GetProperty("thinkingConfig").GetProperty("thinkingLevel").GetString() == "HIGH" &&
                    tieredGeneration.GetProperty("maxOutputTokens").GetInt32() == 8192,
                    "Tiered Flash sends the selected thinking level and leaves room for reasoning tokens");
            }
            await connection.TranslateAsync(sample, model: AntigravityConnection.LegacyFlashLow);
            using (var legacyBody = JsonDocument.Parse(fixture.Bodies[^1]))
                Check(legacyBody.RootElement.GetProperty("request").GetProperty("generationConfig").GetProperty("thinkingConfig").GetProperty("thinkingBudget").GetInt32() == 0,
                    "an explicitly selected legacy Flash Low model keeps its original thinking configuration");
            var native = await connection.TranslateAsync(sample, model: "gemini-2.5-pro");
            using (var nativeBody = JsonDocument.Parse(fixture.Bodies[^1]))
                Check(native.Model == "gemini-2.5-pro" && native.ReasoningEffort is null &&
                    !nativeBody.RootElement.GetProperty("request").GetProperty("generationConfig").TryGetProperty("thinkingConfig", out _), "Google native model uses provider reasoning defaults");
            var unknown = await connection.TranslateAsync(sample, model: "gemini-future-custom", reasoningEffort: "unlisted");
            Check(unknown.Model == "gemini-future-custom" && unknown.ReasoningEffort == "unlisted", "Google does not map or validate native IDs using a model policy");

            var stream = new DefinitionStream();
            var gameSample = sample with { SourceApplication = new("FactoryGameSteam.exe", "Satisfactory"), TranslationLanguage = "ja" };
            const string application = "Source application: {\"Executable\":\"FactoryGameSteam.exe\",\"WindowTitle\":\"Satisfactory\"}\n\n";
            var result = await connection.DefineAsync(gameSample, chunk => stream.Append(chunk));
            Check(result.Definition is { Word: "volition", Headword: "volition", WordTranslation: "ý chí",
                UsageNote: "Volition is more formal than will.", Examples: ["She left of her own volition."] } &&
                stream.Definition == result.Definition.Definition,
                "Google SSE streams meaning and validates definition fields with the original lookup target");
            using var definitionRequest = JsonDocument.Parse(fixture.Bodies[^1]);
            var request = definitionRequest.RootElement.GetProperty("request");
            Check(request.GetProperty("systemInstruction").GetProperty("parts")[0].GetProperty("text").GetString()!.Contains("dictionary entry") &&
                request.GetProperty("contents").GetArrayLength() == 1 && !request.TryGetProperty("tools", out _),
                "Google requests contain only Lexnip system instruction and current source with no tools");
            Check(request.GetProperty("systemInstruction").GetProperty("parts")[0].GetProperty("text").GetString()!.Contains("in Japanese"),
                "Gemini requests the selected word translation language");
            var session = request.GetProperty("sessionId").GetString();
            Check(request.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString() ==
                application + "Word:\n" + sample.Word + "\n\nContext:\n" + sample.Context,
                "Google definition sends the executable and window title separately from the target and complete context");
            var definitionGeneration = request.GetProperty("generationConfig");
            var definitionSchema = definitionGeneration.GetProperty("responseSchema");
            Check(definitionGeneration.GetProperty("responseMimeType").GetString() == "application/json" &&
                definitionSchema.GetProperty("required").EnumerateArray().Select(field => field.GetString()).SequenceEqual(
                    definitionSchema.GetProperty("properties").EnumerateObject().Select(field => field.Name)) &&
                definitionSchema.GetProperty("required").EnumerateArray().Select(field => field.GetString()).SequenceEqual(
                    new[] { "headword", "partOfSpeech", "definition", "usageLabels", "synonyms", "ipa", "cefrLevel", "wordTranslation", "usageNote", "examples" }) &&
                definitionSchema.GetProperty("properties").GetProperty("wordTranslation").GetProperty("type").GetString() == "string" &&
                !definitionSchema.GetProperty("additionalProperties").GetBoolean() &&
                !request.GetProperty("systemInstruction").GetProperty("parts")[0].GetProperty("text").GetString()!.Contains("\"properties\""),
                "Google definitions use a native response schema instead of schema instructions in the prompt");
            Check(result.Model == "gemini-3.8-flash-tiered" && result.ReasoningEffort == "low" &&
                definitionGeneration.GetProperty("thinkingConfig").GetProperty("thinkingLevel").GetString() == "LOW" &&
                !definitionGeneration.GetProperty("thinkingConfig").GetProperty("includeThoughts").GetBoolean(),
                "Google definitions default to Tiered Flash with Low reasoning and no thought output");
            var definitionProperties = definitionSchema.GetProperty("properties");
            Check(definitionSchema.GetProperty("propertyOrdering").EnumerateArray().Select(field => field.GetString()).SequenceEqual(
                    definitionSchema.GetProperty("required").EnumerateArray().Select(field => field.GetString())) &&
                definitionProperties.GetProperty("ipa").GetProperty("type").GetString() == "string" &&
                definitionProperties.GetProperty("ipa").GetProperty("nullable").GetBoolean() &&
                definitionProperties.GetProperty("cefrLevel").GetProperty("type").GetString() == "string" &&
                definitionProperties.GetProperty("cefrLevel").GetProperty("nullable").GetBoolean() &&
                definitionProperties.GetProperty("cefrLevel").GetProperty("enum").EnumerateArray().Select(level => level.GetString()).SequenceEqual(
                    new[] { "A1", "A2", "B1", "B2", "C1", "C2" }) &&
                definitionProperties.GetProperty("usageLabels").GetProperty("maxItems").GetInt32() == 2 &&
                definitionProperties.GetProperty("synonyms").GetProperty("maxItems").GetInt32() == 3,
                "Google definition schema preserves nullable estimates, field order and list limits");
            const string translationContext = "Only this source.\nKeep \"this\" sentence, too. [Sighs] {literal}";
            var translated = await connection.TranslateAsync(gameSample with { Context = translationContext });
            Check(translated.Text == "Tiếng Việt: " + translationContext && translated.Model == AntigravityConnection.Model,
                "Google translation uses selected Gemini and exact source");
            using var translationRequest = JsonDocument.Parse(fixture.Bodies[^1]);
            var translationBody = translationRequest.RootElement.GetProperty("request");
            Check(translationBody.GetProperty("systemInstruction").GetProperty("parts")[0].GetProperty("text").GetString()!.Contains("into natural Japanese"),
                "Gemini requests the selected context translation language");
            Check(translationBody.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString() ==
                application + "Source:\n" + translationContext,
                "Google translation sends the executable and window title separately from the complete captured context");
            var generation = translationBody.GetProperty("generationConfig");
            var translationSchema = generation.GetProperty("responseSchema");
            Check(translated.ReasoningEffort == "low" &&
                generation.GetProperty("thinkingConfig").GetProperty("thinkingLevel").GetString() == "LOW" &&
                !generation.GetProperty("thinkingConfig").GetProperty("includeThoughts").GetBoolean(),
                "Google translations default to Low reasoning without thought output");
            Check(generation.GetProperty("responseMimeType").GetString() == "application/json" &&
                translationSchema.GetProperty("type").GetString() == "object" &&
                translationSchema.GetProperty("properties").EnumerateObject().Single().Name == "translation" &&
                translationSchema.GetProperty("properties").GetProperty("translation").GetProperty("type").GetString() == "string" &&
                translationSchema.GetProperty("required").EnumerateArray().Single().GetString() == "translation" &&
                !translationSchema.GetProperty("additionalProperties").GetBoolean(),
                "Google translation requests one translation string with no extra fields");
            Check(translationBody.GetProperty("contents").GetArrayLength() == 1 && translationBody.GetProperty("sessionId").GetString() != session &&
                !fixture.Bodies[^1].Contains("dictionary entry"), "Google consecutive requests retain no previous lookup conversation");
            Check(fixture.AllGoogleHosts && fixture.BearerOnly, "Google tokens stay on allowlisted Google hosts without API keys");
            fixture.TranslationOutput = "{\"translation\":\"Một con mèo nhìn một <lookup>con mèo</lookup> đang nhảy.\"}";
            var highlighted = await connection.TranslateAsync(new("cat", "A cat watches a jumping cat.", 24));
            Check(highlighted.Text == "Một con mèo nhìn một con mèo đang nhảy." && highlighted.TranslationHighlight == new TranslationHighlight(21, "con mèo"),
                "Google preserves the exact repeated Vietnamese phrase selected by the provider");
            Check(TranslationPrompt.Source(new("cat", "A cat watches a jumping cat.", 24)) == "Source:\nA cat watches a jumping <lookup>cat</lookup>.",
                "translation omits unavailable application metadata and tags only the selected repeated occurrence");
            foreach (var text in new[] { "[Thở dài]", "{giữ nguyên dấu ngoặc}", "\"Lời thoại\"", "Dòng một.\nDòng hai." })
            {
                fixture.TranslationOutput = JsonSerializer.Serialize(new { translation = text });
                var unaligned = await connection.TranslateAsync(sample);
                Check(unaligned.Text == text && unaligned.TranslationHighlight is null,
                    "Google preserves punctuation and line breaks without inventing a highlight when no equivalent exists");
            }
            foreach (var invalid in new[] { "Tiếng Việt", "[Thở dài]", "{", "null", "{}", "{\"translation\":null}", "{\"translation\":1}",
                "{\"translation\":\" \"}", "{\"Translation\":\"text\"}", "{\"translation\":\"text\",\"extra\":true}",
                "{\"translation\":\"first\",\"translation\":\"second\"}", "[]", "[\"Thở dài\"]", "```json\n{}\n```",
                "{\"translation\":\"<lookup>mèo\"}", "{\"translation\":\"mèo</lookup>\"}",
                "{\"translation\":\"<lookup></lookup>\"}", "{\"translation\":\"<lookup>mèo</lookup><lookup>mèo</lookup>\"}",
                "{\"translation\":\"<lookup><lookup>mèo</lookup></lookup>\"}" })
            {
                fixture.TranslationOutput = invalid;
                await RejectAsync(() => connection.TranslateAsync(sample), "invalid_translation_format", "Google rejects invalid translation " + invalid);
            }
            fixture.TranslationOutput = null;

            var saved = store.Load()!;
            store.Save(saved with { ExpiresAt = DateTimeOffset.UtcNow.AddSeconds(-1) });
            await Task.WhenAll(connection.TranslateAsync(sample), connection.TranslateAsync(sample));
            Check(fixture.TokenCalls == 2 && store.Load()?.AccessToken == "renewed-fixture" && store.Load()?.RefreshToken == "refresh-fixture" &&
                fixture.TokenFields?["client_id"] == saved.ClientId, "Google overlapping requests serialize refresh and preserve omitted refresh token");
            fixture.BadTokens = true;
            await RejectAsync(() => connection.CompleteSignInAsync(attempt, "synthetic", 0, default), "antigravity_invalid_tokens", "incomplete replacement Google credentials are rejected");
            Check(store.Load()?.AccessToken == "renewed-fixture", "failed Google reconnect preserves previous account"); fixture.BadTokens = false;

            await RejectAsync(() => connection.DefineAsync(sample with { Word = "invalid" }), "invalid_definition_format", "Google rejects definition with missing headword");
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

    static void CheckGeminiCatalogGroups()
    {
        var models = new AvailableModel[] {
            new("gemini-new-zippy", "Gemini New (Zippy)"),
            new("gemini-new-deep", "Gemini New (Deep)"),
            new("gemini-new", "Gemini New"),
            new("gemini-alone-low", "Gemini Alone Low"),
            new("gemini-opaque-low", "gemini-opaque-low"),
            new("gemini-opaque-high", "gemini-opaque-high"),
            new("gemini-mismatch-low", "Gemini A Low"),
            new("gemini-mismatch-high", "Gemini B High"),
            new("gemini-other-deep", "Gemini Other Deep"),
            new("gemini-other-zippy", "Gemini Other Zippy")
        };
        var grouped = GeminiModelDiscovery.Group(models);
        var first = grouped[0];
        Check(first.Slug == "gemini-new" && first.DefaultModelSlug == "gemini-new" && first.DefaultReasoning is null &&
            first.ReasoningOptions!.Select(o => (o.Effort, o.ModelSlug!)).SequenceEqual(new[] {
                ("zippy", "gemini-new-zippy"), ("deep", "gemini-new-deep") }),
            "Google groups arbitrary named siblings and prefers a listed native base without claiming its default");
        Check(grouped.Any(m => m.Slug == "gemini-alone-low" && m.ReasoningOptions is null) &&
            grouped.Any(m => m.Slug == "gemini-opaque-low") && grouped.Any(m => m.Slug == "gemini-opaque-high") &&
            grouped.Any(m => m.Slug == "gemini-mismatch-low") && grouped.Any(m => m.Slug == "gemini-mismatch-high"),
            "Google leaves singleton, missing-name and conflicting-name entries ungrouped");
        var other = grouped.Single(m => m.Slug == "gemini-other");
        Check(other.DefaultModelSlug == "gemini-other-deep" && other.DefaultReasoning is null,
            "Google uses the first listed variant when there is no native base and no known provider default");
    }

    sealed class GoogleFixture : HttpMessageHandler
    {
        internal int TokenCalls, Inferences;
        internal bool BadTokens, Revoked, CatalogRequestValid, AllGoogleHosts = true, BearerOnly = true;
        internal Dictionary<string, string>? TokenFields;
        internal string? TranslationOutput;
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
            if (request.RequestUri.AbsolutePath.Contains("fetchAvailableModels"))
            {
                CatalogRequestValid = request.Method == HttpMethod.Post && await request.Content!.ReadAsStringAsync(ct) == "{}" && request.Headers.TryGetValues("User-Agent", out var agents) && agents.Any(a => a.Contains("antigravity/cli"));
                return Json("{\"models\":{\"gemini-3.8-flash-low\":{\"displayName\":\"Flash Low\"},\"gemini-3.8-flash-high\":{\"displayName\":\"Flash High\"},\"gemini-2.5-pro\":{},\"gemini-image\":{},\"gemini-embedding\":{},\"gemini-internal\":{\"isInternal\":true},\"claude-test\":{}}}");
            }
            Inferences++;
            var body = await request.Content!.ReadAsStringAsync(ct); Bodies.Add(body);
            using var document = JsonDocument.Parse(body);
            var source = document.RootElement.GetProperty("request").GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString()!;
            var definition = document.RootElement.GetProperty("request").GetProperty("systemInstruction").GetProperty("parts")[0].GetProperty("text").GetString()!.Contains("dictionary entry");
            var trigger = definition ? source[(source.IndexOf("Word:\n", StringComparison.Ordinal) + "Word:\n".Length)..source.IndexOf("\n\nContext:\n", StringComparison.Ordinal)] :
                source[(source.IndexOf("Source:\n", StringComparison.Ordinal) + "Source:\n".Length)..];
            if (trigger == "stall") { await Task.Delay(30000, ct); }
            if (trigger == "limit") return Json("secret-quota", HttpStatusCode.TooManyRequests);
            if (trigger == "denied") return Json("secret-identity", HttpStatusCode.Forbidden);
            if (trigger == "malformed") return Sse("data: secret-malformed\n\n");
            if (trigger == "error") return Sse("data: {\"error\":{\"message\":\"secret-token\"}}\n\n");
            if (trigger == "tool") return Sse("data: {\"candidates\":[{\"content\":{\"parts\":[{\"functionCall\":{}}]}}]}\n\n");
            var output = definition ? JsonSerializer.Serialize(new { headword = trigger == "invalid" ? null : trigger, partOfSpeech = "noun",
                definition = "The ability to choose by one's own will.",
                usageLabels = new[] { "formal" }, synonyms = new[] { "will" }, ipa = "vəˈlɪʃən", cefrLevel = "C1", wordTranslation = "ý chí",
                usageNote = "Volition is more formal than will.", examples = new[] { "She left of her own volition." } }) : TranslationOutput ?? JsonSerializer.Serialize(new { translation = "Tiếng Việt: " + trigger });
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
