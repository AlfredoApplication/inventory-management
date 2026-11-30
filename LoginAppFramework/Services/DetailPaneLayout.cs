using System;

namespace LoginAppFramework
{
    public static class DetailPaneLayout
    {
        public const double SplitterWidth = 7;

        public static double ClampWidth(
            double availableWidth,
            double preferredWidth,
            double detailMinimumWidth,
            double listMinimumWidth,
            double detailMaximumWidth)
        {
            if (!double.IsFinite(availableWidth) || availableWidth <= SplitterWidth)
                return 0;

            double usableWidth = availableWidth - SplitterWidth;
            // On narrow screens keep the list visible rather than overflowing the grid.
            double listReserve = Math.Min(listMinimumWidth, usableWidth * 0.42);
            double maximum = Math.Max(0, Math.Min(detailMaximumWidth, usableWidth - listReserve));
            double minimum = Math.Min(detailMinimumWidth, maximum);
            double preferred = double.IsFinite(preferredWidth) ? preferredWidth : minimum;

            return Math.Clamp(preferred, minimum, maximum);
        }
    }
}
