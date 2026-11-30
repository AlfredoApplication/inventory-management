using System;
using System.IO;
using System.Buffers.Binary;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace LoginAppFramework
{
    // Exercises the actual compiled resources, not installed Windows fonts.
    // Safe to run without a database connection from a published application.
    public static class PortableUiResources
    {
        private const string FontRoot = "/LoginAppFramework;component/Fonts/";
        private static readonly string[] FontFiles =
        {
            "NotoSans-Regular.ttf", "NotoSans-SemiBold.ttf", "NotoSans-Bold.ttf",
            "NotoSansSymbols-Regular.ttf", "NotoSansSymbols2-Regular.ttf"
        };

        public static void Verify()
        {
            if (Application.Current?.TryFindResource("AppFontFamily") is not FontFamily family ||
                !family.Source.Contains("#Noto Sans", StringComparison.Ordinal))
            {
                throw new InvalidOperationException("The application font resource is missing.");
            }

            foreach (string file in FontFiles)
            {
                var resource = Application.GetResourceStream(
                    new Uri(FontRoot + file, UriKind.Relative));

                if (resource == null)
                    throw new InvalidOperationException($"Embedded font is missing: {file}");

                using var stream = resource.Stream;
                if (stream.ReadByte() == -1)
                    throw new InvalidOperationException($"Embedded font is empty: {file}");
            }

            VerifyFontFileWeight("NotoSans-Regular.ttf", 400);
            VerifyFontFileWeight("NotoSans-SemiBold.ttf", 600);
            VerifyFontFileWeight("NotoSans-Bold.ttf", 700);

            VerifyFont("Noto Sans", FontWeights.Normal, "ƏəİıĞğŞşÇçÖöÜü₼•—");
            VerifyFont("Noto Sans", FontWeights.SemiBold, "ƏəİıĞğŞşÇçÖöÜü₼");
            VerifyFont("Noto Sans", FontWeights.Bold, "ƏəİıĞğŞşÇçÖöÜü₼");
            VerifyUprightFace(new Typeface(family, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), "application regular font");
            VerifyFont("Noto Sans Symbols", FontWeights.Normal, "→←↑↓");
            VerifyFont("Noto Sans Symbols2", FontWeights.Normal, "✓✔⚠");

            foreach (AppIconKind kind in Enum.GetValues<AppIconKind>())
            {
                VerifyIcon(kind, 96);
                VerifyIcon(kind, 144);
            }
        }

        private static void VerifyFont(string name, FontWeight weight, string characters)
        {
            var font = new FontFamily(new Uri("pack://application:,,,/"), FontRoot + "#" + name);
            var typeface = new Typeface(font, FontStyles.Normal, weight, FontStretches.Normal);
            if (!typeface.TryGetGlyphTypeface(out var glyph) ||
                !glyph.FontUri.ToString().Contains("fonts/notosans", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"Embedded font could not be resolved: {name}");
            }

            VerifyUprightFace(typeface, name);

            foreach (char character in characters)
            {
                if (!glyph.CharacterToGlyphMap.TryGetValue(character, out ushort index) || index == 0)
                    throw new InvalidOperationException($"Missing glyph U+{(int)character:X4} in {name}.");
            }
        }

        private static void VerifyUprightFace(Typeface typeface, string name)
        {
            if (!typeface.TryGetGlyphTypeface(out var glyph) ||
                glyph.Style != FontStyles.Normal ||
                (glyph.StyleSimulations & StyleSimulations.ItalicSimulation) != 0 ||
                glyph.FontUri.ToString().Contains("italic", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"Unexpected slanted font face: {name}");
            }

            // WPF may report inaccurate weight metadata for pack-URI fonts.
            // Validate the original font tables separately, and keep checking
            // the resolved glyph style, simulation and embedded resource URI.
            if (!glyph.FontUri.ToString().Contains("fonts/notosans", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"Unexpected font source for {name}: {glyph.FontUri}");
        }

        private static void VerifyFontFileWeight(string file, int expected)
        {
            using var source = Application.GetResourceStream(
                new Uri(FontRoot + file, UriKind.Relative)).Stream;
            using var buffer = new MemoryStream();
            source.CopyTo(buffer);
            byte[] bytes = buffer.ToArray();

            int count = BinaryPrimitives.ReadUInt16BigEndian(bytes.AsSpan(4, 2));
            for (int i = 0; i < count; i++)
            {
                int entry = 12 + i * 16;
                if (bytes[entry] != (byte)'O' || bytes[entry + 1] != (byte)'S' ||
                    bytes[entry + 2] != (byte)'/' || bytes[entry + 3] != (byte)'2')
                    continue;

                int offset = checked((int)BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(entry + 8, 4)));
                int weight = BinaryPrimitives.ReadUInt16BigEndian(bytes.AsSpan(offset + 4, 2));
                int flags = BinaryPrimitives.ReadUInt16BigEndian(bytes.AsSpan(offset + 62, 2));
                if (weight != expected || (flags & 1) != 0)
                    throw new InvalidOperationException($"Unexpected font metadata: {file} ({weight}).");
                return;
            }

            throw new InvalidOperationException($"Missing OpenType OS/2 table: {file}.");
        }

        private static void VerifyIcon(AppIconKind kind, int dpi)
        {
            const double size = 24;
            var icon = new AppIcon
            {
                Icon = kind,
                Size = size,
                Foreground = Brushes.Black
            };

            icon.ApplyTemplate();
            icon.Measure(new Size(size, size));
            icon.Arrange(new Rect(0, 0, size, size));
            icon.UpdateLayout();

            int pixels = (int)Math.Round(size * dpi / 96d);
            var bitmap = new RenderTargetBitmap(pixels, pixels, dpi, dpi, PixelFormats.Pbgra32);
            bitmap.Render(icon);

            int stride = pixels * 4;
            byte[] buffer = new byte[stride * pixels];
            bitmap.CopyPixels(buffer, stride, 0);

            for (int index = 3; index < buffer.Length; index += 4)
            {
                if (buffer[index] != 0)
                    return;
            }

            throw new InvalidOperationException($"Icon {kind} rendered blank at {dpi} DPI.");
        }
    }
}
