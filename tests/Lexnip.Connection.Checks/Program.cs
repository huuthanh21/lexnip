namespace Lexnip.Connection.Checks;

internal static class Program
{
    static async Task<int> Main()
    {
        var result = await AgentChecks.RunAsync();
        var report = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "agent-checks.txt"));
        Console.WriteLine(report[^1]);
        return result;
    }
}
