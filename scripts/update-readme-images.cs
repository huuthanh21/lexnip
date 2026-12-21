using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Loader;

if (args.Length < 10)
{
    Console.Error.WriteLine("Usage: ReadmeImages <appDir> <gameImage> <lookupOut> <contextOut> <theme> <scale> <viExpanded> <accentHex> <panelRight> <panelBottom>");
    return 1;
}

string appDir = args[0];
AssemblyLoadContext.Default.Resolving += (_, name) =>
{
    var path = Path.Combine(appDir, name.Name + ".dll");
    return File.Exists(path) ? AssemblyLoadContext.Default.LoadFromAssemblyPath(path) : null;
};

return Renderer.Run(
    appDir: appDir,
    gameImagePath: args[1],
    lookupOutPath: args[2],
    contextOutPath: args[3],
    darkTheme: args[4].Equals("Dark", StringComparison.OrdinalIgnoreCase),
    scale: double.Parse(args[5], CultureInfo.InvariantCulture),
    viExpanded: bool.Parse(args[6]),
    accentHex: uint.Parse(args[7].TrimStart('#'), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
    panelRight: int.Parse(args[8], CultureInfo.InvariantCulture),
    panelBottom: int.Parse(args[9], CultureInfo.InvariantCulture));

static class Renderer
{
    // Exact crop of wesnoth-1.18.0-5.jpg (1920x1080) and highlighted "eyrie." bounds.
    const int CropX = 0, CropY = 312, CropWidth = 1280, CropHeight = 768;
    const int WordLeft = 682, WordTop = 621, WordRight = 727, WordBottom = 642;

    [DllImport("gdi32.dll")] static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(nint dc);
    [DllImport("gdi32.dll")] static extern nint SelectObject(nint dc, nint obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(nint obj);
    [DllImport("gdi32.dll")] static extern bool GdiFlush();
    [DllImport("gdi32.dll")] static extern nint CreateDIBSection(nint dc, ref BitmapInfo info, uint usage, out nint bits, nint section, uint offset);

    [StructLayout(LayoutKind.Sequential)]
    struct BitmapInfo
    {
        public int Size, Width, Height;
        public short Planes, BitCount;
        public int Compression, SizeImage, XPels, YPels, ClrUsed, ClrImportant;
    }

    public static int Run(string appDir, string gameImagePath, string lookupOutPath, string contextOutPath,
        bool darkTheme, double scale, bool viExpanded, uint accentHex, int panelRight, int panelBottom)
    {
        NativeLibrary.SetDllImportResolver(typeof(OpenCvSharp.Cv2).Assembly, (name, _, _) =>
        {
            var path = Path.Combine(appDir, name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ? name : name + ".dll");
            return File.Exists(path) ? NativeLibrary.Load(path) : IntPtr.Zero;
        });

        var appAsm = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(appDir, "Lexnip.Dev.dll"));

        using var gameImage = OpenCvSharp.Cv2.ImRead(gameImagePath, OpenCvSharp.ImreadModes.Color);
        if (gameImage.Empty()) throw new InvalidOperationException($"Could not read game screenshot: {gameImagePath}");
        if (gameImage.Width < CropX + CropWidth || gameImage.Height < CropY + CropHeight)
            throw new InvalidOperationException($"Game screenshot ({gameImage.Width}x{gameImage.Height}) is smaller than crop {CropWidth}x{CropHeight} at ({CropX},{CropY}).");

        using var baseCrop = new OpenCvSharp.Mat(gameImage, new OpenCvSharp.Rect(CropX, CropY, CropWidth, CropHeight)).Clone();
        using var baseBgra = new OpenCvSharp.Mat();
        OpenCvSharp.Cv2.CvtColor(baseCrop, baseBgra, OpenCvSharp.ColorConversionCodes.BGR2BGRA);

        byte[] desktopPixels = new byte[CropWidth * CropHeight * 4];
        Marshal.Copy(baseBgra.Data, desktopPixels, 0, desktopPixels.Length);

        Type RequireType(string shortName) =>
            appAsm.GetTypes().SingleOrDefault(t => t.Name == shortName)
            ?? throw new InvalidOperationException($"Type '{shortName}' not found in Lexnip.Dev.dll. Update scripts/update-readme-images.cs to match the current overlay implementation.");

        const BindingFlags AnyMember = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        var nativeType = RequireType("Native");
        var rectType = nativeType.GetNestedType("Rect", AnyMember) ?? throw new InvalidOperationException("Native.Rect not found.");
        var pointType = nativeType.GetNestedType("Point", AnyMember) ?? throw new InvalidOperationException("Native.Point not found.");
        var overlayType = RequireType("DefinitionOverlay");
        var paletteType = RequireType("OverlayPalette");
        var rendererType = RequireType("OverlayTextRenderer");
        var lookupStateType = RequireType("LookupState");
        var lookupModeType = RequireType("LookupMode");
        var lookupContextType = RequireType("LookupContext");
        var ocrSnapshotType = RequireType("OcrSnapshot");
        var capturedLineType = RequireType("CapturedLine");
        var capturedWordType = RequireType("CapturedWord");
        var desktopFrameType = RequireType("CapturedDesktop");
        var tabEnumType = overlayType.GetNestedType("DefinitionTab", AnyMember) ?? throw new InvalidOperationException("DefinitionOverlay.DefinitionTab not found.");

        object New(Type type, params object?[] supplied)
        {
            foreach (var ctor in type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                var parameters = ctor.GetParameters();
                if (parameters.Length < supplied.Length) continue;
                bool matches = true;
                var full = new object?[parameters.Length];
                for (int i = 0; i < parameters.Length; i++)
                {
                    if (i < supplied.Length) full[i] = supplied[i];
                    else if (parameters[i].HasDefaultValue) full[i] = parameters[i].DefaultValue;
                    else { matches = false; break; }
                }
                if (matches) return ctor.Invoke(full);
            }
            throw new MissingMethodException($"No matching constructor for {type.FullName}.");
        }

        object MakeRect(int l, int t, int r, int b) => New(rectType, l, t, r, b);
        object MakePoint(int x, int y) => New(pointType, x, y);
        int GetInt(object target, string name) =>
            (int)(target.GetType().GetField(name, AnyMember)?.GetValue(target)
                ?? target.GetType().GetProperty(name, AnyMember)?.GetValue(target)
                ?? throw new InvalidOperationException($"Member '{name}' not found on {target.GetType().Name}."));

        void SetMember(object target, string name, object? value)
        {
            if (target.GetType().GetField(name, AnyMember) is { } field) { field.SetValue(target, value); return; }
            if (target.GetType().GetProperty(name, AnyMember) is { } prop) { prop.SetValue(target, value); return; }
            throw new InvalidOperationException($"Member '{name}' not found on {target.GetType().Name}. Update scripts/update-readme-images.cs.");
        }

        // Sample entry matching the Wesnoth dialogue line ("It is here I shall plant my eyrie.").
        var definition = new Lexnip.Connection.WordDefinition(
            Word: "eyrie",
            Headword: "eyrie",
            PartOfSpeech: "noun",
            Definition: "A nest or home high up, especially on a cliff or mountain.",
            UsageLabels: [],
            Synonyms: ["nest"],
            Ipa: "ˈɪə.ri",
            CefrLevel: "C2",
            VietnameseMeaning: "tổ trên vách đá cao",
            UsageNote: "Often used literally for large birds of prey such as eagles, or figuratively for a high, remote dwelling.",
            Examples: [
                "The eagle returned to its eyrie on the sheer cliff face.",
                "From her mountain eyrie, she could watch the whole valley below."
            ]);

        var wordBounds = MakeRect(WordLeft, WordTop, WordRight, WordBottom);
        var capturedWord = New(capturedWordType, "eyrie.", wordBounds);
        var wordArray = Array.CreateInstance(capturedWordType, 1);
        wordArray.SetValue(capturedWord, 0);
        var line = New(capturedLineType, wordArray);
        var lineArray = Array.CreateInstance(capturedLineType, 1);
        lineArray.SetValue(line, 0);
        var snapshot = New(ocrSnapshotType, lineArray, CropWidth, CropHeight, 0.0, 0.0, 0.0);
        SetMember(snapshot, "Desktop", New(desktopFrameType, desktopPixels, CropWidth, CropHeight));

        var context = New(lookupContextType, "eyrie", "It is here I shall plant my eyrie.", 28);

        var rgbMethod = paletteType.GetMethod("Rgb", AnyMember) ?? throw new InvalidOperationException("OverlayPalette.Rgb not found.");
        uint Rgb(uint hex) => (uint)rgbMethod.Invoke(null, [hex])!;
        var palette = darkTheme
            ? New(paletteType, Rgb(0x2C2F31), Rgb(0x333638), Rgb(0x292C2E), Rgb(0xF5F5F5), Rgb(0xCBCBCD), Rgb(accentHex), Rgb(0x141414), Rgb(0xFFB4AB))
            : New(paletteType, Rgb(0xF3F3F3), Rgb(0xFFFFFF), Rgb(0xD6D6D6), Rgb(0x1A1A1A), Rgb(0x606060), Rgb(accentHex), Rgb(0xFFFFFF), Rgb(0xB3261E));

        var overlay = RuntimeHelpers.GetUninitializedObject(overlayType);
        var textRenderer = Activator.CreateInstance(rendererType, nonPublic: true)
            ?? throw new InvalidOperationException("Could not create OverlayTextRenderer.");

        try
        {
            SetMember(overlay, "palette", palette);
            SetMember(overlay, "textRenderer", textRenderer);
            SetMember(overlay, "Monitor", MakeRect(0, 0, CropWidth, CropHeight));
            SetMember(overlay, "Scale", scale);
            SetMember(overlay, "hover", MakePoint(-1, -1));

            var layoutPanel = overlayType.GetMethod("LayoutPanel", AnyMember) ?? throw new InvalidOperationException("DefinitionOverlay.LayoutPanel not found.");
            var drawFrame = overlayType.GetMethod("DrawFrame", AnyMember) ?? throw new InvalidOperationException("DefinitionOverlay.DrawFrame not found.");
            var fillMethod = overlayType.GetMethod("Fill", AnyMember) ?? throw new InvalidOperationException("DefinitionOverlay.Fill not found.");
            var panelProperty = overlayType.GetProperty("Panel", AnyMember) ?? throw new InvalidOperationException("DefinitionOverlay.Panel not found.");

            OpenCvSharp.Mat RenderFrame(object state, object activeTab, bool showVietnamese, object? fixedPanel, out OpenCvSharp.Rect panelRect)
            {
                SetMember(overlay, "ViewState", state);
                SetMember(overlay, "ActiveTab", activeTab);
                SetMember(overlay, "VietnameseMeaningExpanded", showVietnamese);
                SetMember(overlay, "ContentOffset", 0);
                layoutPanel.Invoke(overlay, [fixedPanel]);

                var panelObj = panelProperty.GetValue(overlay)!;
                panelRect = new OpenCvSharp.Rect(
                    GetInt(panelObj, "Left"),
                    GetInt(panelObj, "Top"),
                    GetInt(panelObj, "Right") - GetInt(panelObj, "Left"),
                    GetInt(panelObj, "Bottom") - GetInt(panelObj, "Top"));

                var dc = CreateCompatibleDC(0);
                var info = new BitmapInfo { Size = 40, Width = CropWidth, Height = -CropHeight, Planes = 1, BitCount = 32 };
                var bmp = CreateDIBSection(dc, ref info, 0, out var bits, 0, 0);
                var old = SelectObject(dc, bmp);
                try
                {
                    fillMethod.Invoke(null, [dc, MakeRect(0, 0, CropWidth, CropHeight), 0x00FF00FFu]);
                    drawFrame.Invoke(overlay, [dc]);
                    GdiFlush();
                    var mat = new OpenCvSharp.Mat(CropHeight, CropWidth, OpenCvSharp.MatType.CV_8UC4);
                    byte[] buffer = new byte[CropWidth * CropHeight * 4];
                    Marshal.Copy(bits, buffer, 0, buffer.Length);
                    Marshal.Copy(buffer, 0, mat.Data, buffer.Length);
                    return mat;
                }
                finally
                {
                    SelectObject(dc, old);
                    DeleteObject(bmp);
                    DeleteDC(dc);
                }
            }

            var directMode = Enum.Parse(lookupModeType, "Direct");
            var stateCtor = lookupStateType.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).First();
            var ctorParams = stateCtor.GetParameters();
            var stateArgs = new object?[ctorParams.Length];
            for (int i = 0; i < ctorParams.Length; i++)
            {
                stateArgs[i] = ctorParams[i].Name switch
                {
                    "Generation" => 1L,
                    "Mode" => directMode,
                    "IsLoading" => false,
                    "Snapshot" => snapshot,
                    "Context" => context,
                    "Definition" => definition,
                    "Meaning" => "",
                    "Error" => null,
                    "SelectedTarget" => capturedWord,
                    _ => ctorParams[i].HasDefaultValue ? ctorParams[i].DefaultValue : null
                };
            }
            var baseState = stateCtor.Invoke(stateArgs);

            // 1. Render docs/images/lookup.webp (Meaning tab composited onto Wesnoth).
            SetMember(overlay, "Cursor", MakePoint(620, 150));
            using (RenderFrame(baseState, Enum.Parse(tabEnumType, "Meaning"), viExpanded, null, out var naturalPanel))
            {
                int left = Math.Clamp(panelRight - naturalPanel.Width, 16, CropWidth - naturalPanel.Width - 16);
                int top = Math.Clamp(panelBottom - naturalPanel.Height, 16, CropHeight - naturalPanel.Height - 16);
                var positionedPanel = MakeRect(left, top, left + naturalPanel.Width, top + naturalPanel.Height);

                using var overlayMat = RenderFrame(baseState, Enum.Parse(tabEnumType, "Meaning"), viExpanded, positionedPanel, out var finalPanel);
                using var composed = baseCrop.Clone();
                for (int y = 0; y < CropHeight; y++)
                {
                    for (int x = 0; x < CropWidth; x++)
                    {
                        var px = overlayMat.At<OpenCvSharp.Vec4b>(y, x);
                        if (px.Item0 == 255 && px.Item1 == 0 && px.Item2 == 255) continue;
                        composed.Set(y, x, new OpenCvSharp.Vec3b(px.Item0, px.Item1, px.Item2));
                    }
                }
                Directory.CreateDirectory(Path.GetDirectoryName(lookupOutPath)!);
                OpenCvSharp.Cv2.ImWrite(lookupOutPath, composed, [new OpenCvSharp.ImageEncodingParam(OpenCvSharp.ImwriteFlags.WebPQuality, 90)]);
                Console.WriteLine($"Wrote {lookupOutPath} ({CropWidth}x{CropHeight}, panel {finalPanel.X},{finalPanel.Y} {finalPanel.Width}x{finalPanel.Height})");
            }

            // 2. Render docs/images/context-translation.webp (Context · VI tab, lossless WebP with transparent rounded corners).
            var withTranslation = lookupStateType.GetMethod("<Clone>$")!.Invoke(baseState, null)!;
            SetMember(withTranslation, "Translation", "Ta sẽ dựng tổ ở chính nơi này.");
            SetMember(withTranslation, "TranslationHighlight", new Lexnip.Connection.TranslationHighlight(11, "tổ"));

            using (var ctxMat = RenderFrame(withTranslation, Enum.Parse(tabEnumType, "Context"), false, null, out var ctxPanel))
            {
                using var croppedBgra = new OpenCvSharp.Mat(ctxMat, ctxPanel).Clone();
                for (int y = 0; y < croppedBgra.Rows; y++)
                {
                    for (int x = 0; x < croppedBgra.Cols; x++)
                    {
                        var px = croppedBgra.At<OpenCvSharp.Vec4b>(y, x);
                        if (px.Item0 == 255 && px.Item1 == 0 && px.Item2 == 255)
                            croppedBgra.Set(y, x, new OpenCvSharp.Vec4b(0, 0, 0, 0));
                        else
                            croppedBgra.Set(y, x, new OpenCvSharp.Vec4b(px.Item0, px.Item1, px.Item2, 255));
                    }
                }
                Directory.CreateDirectory(Path.GetDirectoryName(contextOutPath)!);
                OpenCvSharp.Cv2.ImWrite(contextOutPath, croppedBgra, [new OpenCvSharp.ImageEncodingParam(OpenCvSharp.ImwriteFlags.WebPQuality, 101)]);
                Console.WriteLine($"Wrote {contextOutPath} ({ctxPanel.Width}x{ctxPanel.Height})");
            }

            return 0;
        }
        finally
        {
            ((IDisposable)textRenderer).Dispose();
        }
    }
}
