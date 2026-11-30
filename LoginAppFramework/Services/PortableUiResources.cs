using System;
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

            VerifyFont("Noto Sans", FontWeights.Normal, "ƏəİıĞğŞşÇçÖöÜü₼•—");
            VerifyFont("Noto Sans", FontWeights.SemiBold, "ƏəİıĞğŞşÇçÖöÜü₼");
            VerifyFont("Noto Sans", FontWeights.Bold, "ƏəİıĞğŞşÇçÖöÜü₼");
            VerifyUprightFace(new Typeface(family, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), "application regular font", 400);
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

            VerifyUprightFace(typeface, name, weight.ToOpenTypeWeight());

            foreach (char character in characters)
            {
                if (!glyph.CharacterToGlyphMap.TryGetValue(character, out ushort index) || index == 0)
                    throw new InvalidOperationException($"Missing glyph U+{(int)character:X4} in {name}.");
            }
        }

        private static void VerifyUprightFace(Typeface typeface, string name, int requestedWeight)
        {
            if (!typeface.TryGetGlyphTypeface(out var glyph) ||
                glyph.Style != FontStyles.Normal ||
                (glyph.StyleSimulations & StyleSimulations.ItalicSimulation) != 0 ||
                glyph.FontUri.ToString().Contains("italic", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"Unexpected slanted font face: {name}");
            }

            int actualWeight = glyph.Weight.ToOpenTypeWeight();
            if (requestedWeight == 400 && actualWeight != 400 ||
                requestedWeight >= 600 && actualWeight < 600)
            {
                throw new InvalidOperationException($"Incorrect font weight for {name}: {actualWeight}");
            }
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
