using Lexnip.Connection;

namespace Lexnip.Connection.Checks;

internal static partial class AgentChecks
{
    internal static async Task RunAntigravityCliResultChecksAsync()
    {
        const string init = """{"event":"init","init":{"permission_mode":"request-review"}}""";
        const string finish = """{"event":"step_update","step_update":{"step_type":"tool","tool_name":"finish"}}""";
        const string result = """{"event":"result","result":{"status":"SUCCESS","structured_output":{"translation":"Ví dụ"}}}""";
        var text = AntigravityCli.ReadFrame(result, AntigravityCli.ReadFrame(finish, AntigravityCli.ReadFrame(init, null)));
        Check(text == """{"translation":"Ví dụ"}""", "CLI returns the successful structured result and ignores progress");
        Reject(() => AntigravityCli.ReadFrame(result, text), "CLI rejects a second terminal result");
        Reject(() => AntigravityCli.ReadFrame("""{"event":"result","result":{"status":"SUCCESS","response":"plain text"}}""", null),
            "CLI rejects successful prose without structured output");
        await RejectAsync(() => Task.FromResult(AntigravityCli.ReadFrame(
            """{"event":"init","init":{"permission_mode":"always-proceed"}}""", null)),
            "antigravity_permission", "CLI rejects automatic tool approval");
        await RejectAsync(() => Task.FromResult(AntigravityCli.ReadFrame(
            """{"event":"step_update","step_update":{"step_type":"tool","tool_name":"run_command"}}""", null)),
            "antigravity_unexpected_tool", "CLI rejects unexpected tool events");
        await RejectAsync(() => Task.FromResult(AntigravityCli.ReadFrame(
            """{"event":"result","result":{"status":"ERROR","error":"invalid model selection"}}""", null)),
            "unsupported_model", "CLI maps unknown model failures to Settings guidance");

        var profile = Directory.CreateTempSubdirectory("lexnip-cli-check-");
        try
        {
            using (var cli = new AntigravityCli(profile.FullName)) await cli.SignOutAsync();
            using var reopened = new AntigravityCli(profile.FullName);
            var sample = new LookupSample("harbor", "The boat entered the harbor.");
            await RejectAsync(() => reopened.DefineAsync(sample), "antigravity_auth", "CLI blocks definitions while locally disconnected");
            await RejectAsync(() => reopened.TranslateAsync(sample), "antigravity_auth", "CLI blocks translations while locally disconnected");
        }
        finally { profile.Delete(recursive: true); }
    }
}
