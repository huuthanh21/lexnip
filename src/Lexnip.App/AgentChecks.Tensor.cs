using System.Runtime.InteropServices;
using Lexnip.App.Platform;
using OpenCvSharp;

namespace Lexnip.App;

internal static partial class AgentChecks
{
    static void RunTensorChecks()
    {
        using var image = new Mat(2, 256, MatType.CV_8UC3);
        var bytes = Enumerable.Range(0, 2 * 256 * 3).Select(i => (byte)(i % 256)).ToArray();
        Marshal.Copy(bytes, 0, image.Data, bytes.Length);
        const int width = 320, offset = 7, plane = width * 2;
        double[] means = [.485, .456, .406], deviations = [.229, .224, .225];
        foreach (bool detection in new[] { true, false })
        {
            var actual = new float[offset + plane * 3 + 5];
            var expected = new float[actual.Length];
            for (int y = 0; y < 2; y++)
                for (int x = 0; x < 256; x++)
                    for (int channel = 0; channel < 3; channel++)
                    {
                        byte pixel = bytes[(y * 256 + x) * 3 + channel];
                        expected[offset + channel * plane + y * width + x] = detection
                            ? (float)((pixel / 255d - means[channel]) / deviations[channel]) : pixel / 127.5f - 1;
                    }
            PaddleOcr.FillTensor(image, width, detection, actual, offset);
            Check(actual.AsSpan().SequenceEqual(expected),
                $"{(detection ? "detector" : "recognizer")} normalization preserves every byte value, BGR planes, row padding and batch offset exactly");
        }
    }
}
