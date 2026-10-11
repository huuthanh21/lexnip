namespace Lexnip.App.Platform;
internal static class Evidence
{
    internal static void Write(string kind, string detail) => Lexnip.App.AppEvidence.Write(kind, detail);
}
