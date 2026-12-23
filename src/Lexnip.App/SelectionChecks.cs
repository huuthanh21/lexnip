using Lexnip.App.Platform;
using static Lexnip.App.Platform.Native;
namespace Lexnip.App;
internal static partial class AgentChecks
{
    static async Task RunSelectionChecksAsync()
    {
        var repeated = new CapturedLine([new("word", new(0, 0, 40, 20)), new("‘word’.", new(45, 0, 100, 20)),
            new("Next", new(105, 0, 145, 20)), new("word.", new(150, 0, 200, 20))]);
        var repeatedSnapshot = new OcrSnapshot([repeated], 200, 20, 0, 0, 0);
        var selectedRepeat = repeatedSnapshot.Context(repeated.Words[1]);
        var finalRepeat = repeatedSnapshot.Context(repeated.Words[3]);
        Check(selectedRepeat.TargetStart == 6 && selectedRepeat.Text.Substring(selectedRepeat.TargetStart, selectedRepeat.Word.Length) == "word" &&
            finalRepeat.TargetStart == 18 && finalRepeat.Text == "word ‘word’. Next word.",
            "Context retains the whole group across sentence boundaries and highlights the selected repeated occurrence");
        var fragment = new CapturedLine([new("word", new(0, 0, 40, 20)), new("word", new(45, 0, 90, 20))]);
        var fragmentContext = new OcrSnapshot([fragment], 100, 20, 0, 0, 0).Context(fragment.Words[1]);
        Check(fragmentContext.Text == "word word" && fragmentContext.TargetStart == 5,
            "Context retains a phrase without requiring sentence punctuation and highlights its selected occurrence");
        var grouped = new OcrSnapshot([
            new([new("First", new(-500, 10, -440, 30))]),
            new([new("paragraph.", new(-500, 38, -390, 58))]),
            new([new("Separate", new(-500, 110, -410, 130))]),
            new([new("column", new(-200, 110, -130, 130))]),
            new([new("1.", new(-200, 138, -180, 158)), new("Choice", new(-175, 138, -100, 158))])], 1920, 1080, 0, 0, 0);
        Check(grouped.Blocks.Select(b => b.Length).SequenceEqual([2, 1, 1, 1]) &&
            grouped.Context(grouped.Lines[0].Words[0]).Text == "First paragraph." &&
            new OcrSnapshot([], 1920, 1080, 0, 0, 0).Blocks.Length == 0,
            "selection containers share context grouping across paragraphs, columns, numbered choices and negative origins");
        Check(grouped.Blocks.All(b => b.SelectMany(l => l.Words).All(w =>
                grouped.Context(w).Text == string.Join(" ", b.Select(l => l.Text)))) &&
            grouped.Context(grouped.Lines[2].Words[0]).Text == "Separate",
            "every target shares its activation container's complete text, including isolated words and separate columns");
        var selection = new PhraseSelection(grouped, grouped.LookupTargets[0]);
        selection.Extend(grouped.LookupTargets[2]);
        Check(selection.Target.SelectionBounds?.Length == 2 && grouped.Context(selection.Target).Word == "First paragraph",
            "a drag into another paragraph stops at the final word and highlights each wrapped line separately");
        selection.Extend(grouped.LookupTargets[0]);
        Check(ReferenceEquals(selection.Target, grouped.LookupTargets[0]), "dragging back to the anchor restores a single word");
        var list = Enumerable.Range(0, 18).Select(i => new CapturedWord("word", new(i * 50, 0, i * 50 + 40, 20))).ToArray();
        var many = new OcrSnapshot([new(list)], 1000, 100, 0, 0, 0);
        var reverse = new PhraseSelection(many, list[^1]);
        reverse.Extend(list[0]);
        Check(many.Context(reverse.Target).TargetStart == 15 && reverse.Target.Text.Split(' ').Length == 15,
            "reverse selection clamps at 15 words in reading order and preserves repeated occurrences");
        var marked = DefinitionOverlay.FormatExample("She <b>turned</b> it <b>off</b>.", "turn off");
        Check(marked.Text == "She turned it off." && marked.Bold.Select(b => marked.Text.Substring((int)b.StartPosition, (int)b.Length))
            .SequenceEqual(["turned", "off"]), "separable examples bold only the provider-marked components");
        var broken = DefinitionOverlay.FormatExample("They <b>give up.", "give up");
        Check(broken.Text == "They give up." && broken.Bold.Length == 1 && broken.Bold[0].StartPosition == 5,
            "an unclosed example tag falls back to matching the expression");
        var snapshot = new OcrSnapshot([new CapturedLine([new("weary", new(35,10,100,35)), new("detective",new(105,10,220,35)),new("42",new(225,10,260,35))])],1920,1080,0,0,0);
        Check(snapshot.SelectionTarget(new(32, 7))?.Text == "weary" && snapshot.SelectionTarget(new(102, 37))?.Text == "weary" &&
            snapshot.SelectionTarget(new(31, 7)) is null && snapshot.SelectionTarget(new(102, 38)) is null,
            "selection adds a small margin on all four sides and leaves clicks beyond it unselected");
        Check(snapshot.SelectionTarget(new(102, 20))?.Text == "weary" && snapshot.SelectionTarget(new(103, 20))?.Text == "detective" &&
            snapshot.SelectionTarget(new(105, 20), 6)?.Text == "detective",
            "overlapping selection margins choose the nearest word while actual word pixels take priority");
        Check(snapshot.SelectionTarget(new(29, 4), 6)?.Text == "weary" && snapshot.SelectionTarget(new(29, 4)) is null,
            "selection supports a DPI-scaled margin without changing OCR bounds");
        var capture = new TestCapture(snapshot); var provider = new TestProvider();
        using var controller = new LookupController(capture, provider);
        await controller.ActivateAsync(new(800,500));
        await controller.SelectAsync(new(222,20));
        Check(controller.State.Mode == LookupMode.Selection && controller.State.Context?.Word == "detective" && capture.Count == 1 &&
            ReferenceEquals(controller.State.SelectedTarget, snapshot.LookupTargets[1]), "selection retains the captured target, positions and context without recapture");
        await controller.SelectAsync(new(800,500)); await controller.SelectAsync(new(240,20));
        Check(controller.State.Context?.Word == "detective" && controller.State.Mode == LookupMode.Selection && provider.Samples.Count == 1, "blank and non-English target clicks retain selection and current definition");
        await controller.SelectAsync(new(65,20));
        Check(controller.State.Context?.Word == "weary" && provider.Samples.Count == 2 && capture.Count == 1, "repeated selections use same snapshot without text validation");
        var first = new DelayedProvider(); var changing = new MutableCapture(snapshot);
        using var replacement = new LookupController(changing, new SwitchProvider(first));
        await replacement.ActivateAsync(new(800,500));
        var old = replacement.SelectAsync(new(150,20)); await first.Started.Task;
        var switched = replacement.SelectAsync(new(65,20));
        Check(first.Cancellation.IsCancellationRequested && replacement.State.Context?.Word == "weary" &&
            ReferenceEquals(replacement.State.SelectedTarget, snapshot.LookupTargets[0]), "new selection cancels previous request and immediately replaces the captured target");
        await switched; first.Finish("detective"); await old;
        Check(replacement.State.Definition?.Word == "weary" && replacement.State.Meaning != "Late result", "selection suppresses previous word late stream and completion");
        changing.Snapshot = new OcrSnapshot([new CapturedLine([new("harbor",new(400,10,500,35))])],1920,1080,0,0,0);
        await replacement.SelectAsync(new(150,20));
        Check(replacement.State.Context?.Word == "detective" && changing.Count == 1 && ReferenceEquals(replacement.State.Snapshot,snapshot), "changed text surface cannot change captured positions or context until activation");
        await replacement.ActivateAsync(new(800,500));
        await replacement.SelectAsync(new(150,20));
        Check(changing.Count == 2 && replacement.State.Context is null && replacement.State.Mode == LookupMode.Selection, "explicit away activation refreshes OCR and discards old positions");
        await replacement.ActivateAsync(new(450,20));
        Check(changing.Count == 3 && replacement.State.Mode == LookupMode.Direct && replacement.State.Context?.Word == "harbor", "explicit word activation refreshes OCR and reapplies direct routing");
        var failCapture = new TestCapture(snapshot);
        using var failing = new LookupController(failCapture,new FailureProvider());
        await failing.ActivateAsync(new(800,500)); await failing.SelectAsync(new(150,20));
        Check(failing.State.Mode == LookupMode.Selection && failing.State.Error is not null, "provider failure keeps selection available");
        await failing.RetryAsync();
        Check(failing.State.Mode == LookupMode.Selection && failing.State.Definition is not null && failCapture.Count == 1 &&
            ReferenceEquals(failing.State.SelectedTarget, snapshot.LookupTargets[1]), "selection Retry retains the same captured target and context without OCR");
        var closeProvider = new DelayedProvider();
        using var closing = new LookupController(new TestCapture(snapshot), closeProvider);
        await closing.ActivateAsync(new(800,500)); var pending = closing.SelectAsync(new(150,20)); await closeProvider.Started.Task;
        closing.Dismiss(); closeProvider.Finish("detective"); await pending;
        Check(closeProvider.Cancellation.IsCancellationRequested && !closing.State.IsOpen && closing.State.Snapshot is null && closing.State.Context is null &&
            closing.State.SelectedTarget is null, "Esc dismisses the selected target, snapshot and definition and suppresses late completion");
        var route = new AppInputRouter { Active = true, Bounds = new(0,0,1920,1080) };
        Check(route.Mouse(0x201,0,false,false,false,false,new(150,20)).Consume && route.Mouse(0x202,0,false,false,false,false,new(150,20)) is {Consume:true,Click:true}, "selection word click press and release are both intercepted");
        Check(route.Mouse(0x201,0,false,false,false,false,new(800,500)).Consume && route.Mouse(0x202,0,false,false,false,false,new(800,500)) is {Consume:true,Click:true}, "selection blank-space click press and release are both intercepted");
        Check(route.Mouse(0x20B,2,true,false,false,false,new(800,500)) is {Consume:true,Activate:true} && route.Mouse(0x20C,2,false,false,false,false,new(800,500)) is {Consume:true,Click:false}, "selection Ctrl Forward refresh consumes balanced chord without selecting");
        route.Escape(true,false); route.Escape(false,true);
        Check(!route.Mouse(0x201,0,false,false,false,false,new(800,500)).Consume && !route.Mouse(0x202,0,false,false,false,false,new(800,500)).Consume, "Esc restores ordinary game click input");
    }
}
internal sealed class MutableCapture(OcrSnapshot snapshot) : IMonitorCapture
{
    internal OcrSnapshot Snapshot = snapshot;
    internal int Count;
    public Task<OcrSnapshot> CaptureAsync(Point cursor, CancellationToken ct) { Count++; return Task.FromResult(Snapshot); }
}
