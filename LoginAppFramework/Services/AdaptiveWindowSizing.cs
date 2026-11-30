using System;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Screen = System.Windows.Forms.Screen;

namespace LoginAppFramework
{
    // Fit dialogs to the monitor's work area in WPF device-independent units.
    // Respect the user's Windows scale and preserve the designed size on large screens.
    internal static class AdaptiveWindowSizing
    {
        private static bool _registered;
        private static readonly ConditionalWeakTable<Window, OriginalBounds> Bounds = new();

        public static void Register()
        {
            if (_registered) return;
            _registered = true;
            EventManager.RegisterClassHandler(
                typeof(Window), FrameworkElement.LoadedEvent,
                new RoutedEventHandler(WindowLoaded), true);
        }

        private static void WindowLoaded(object sender, RoutedEventArgs e)
        {
            if (sender is not Window window || !ReferenceEquals(e.Source, window))
                return;

            if (!Bounds.TryGetValue(window, out var original))
            {
                original = new OriginalBounds(window);
                Bounds.Add(window, original);

                window.DpiChanged += (_, _) =>
                    window.Dispatcher.BeginInvoke(
                        DispatcherPriority.Loaded, new Action(() => Fit(window, original)));
                window.LocationChanged += (_, _) => Fit(window, original);
                window.StateChanged += (_, _) => Fit(window, original);
            }

            Fit(window, original);
        }

        private static void Fit(Window window, OriginalBounds original)
        {
            if (window.WindowState != WindowState.Normal || original.Applying)
                return;

            IntPtr handle = new WindowInteropHelper(window).Handle;
            if (handle == IntPtr.Zero)
                return;

            var work = Screen.FromHandle(handle).WorkingArea;
            var dpi = VisualTreeHelper.GetDpi(window);

            double maxWidth = Math.Max(1, Math.Min(original.MaxWidth, work.Width / dpi.DpiScaleX));
            double maxHeight = Math.Max(1, Math.Min(original.MaxHeight, work.Height / dpi.DpiScaleY));
            double minWidth = Math.Min(original.MinWidth, maxWidth);
            double minHeight = Math.Min(original.MinHeight, maxHeight);

            if (window.MinWidth == minWidth && window.MinHeight == minHeight &&
                window.MaxWidth == maxWidth && window.MaxHeight == maxHeight)
                return;

            original.Applying = true;
            try
            {
                window.SetCurrentValue(FrameworkElement.MinWidthProperty, minWidth);
                window.SetCurrentValue(FrameworkElement.MinHeightProperty, minHeight);
                window.SetCurrentValue(FrameworkElement.MaxWidthProperty, maxWidth);
                window.SetCurrentValue(FrameworkElement.MaxHeightProperty, maxHeight);
            }
            finally
            {
                original.Applying = false;
            }
        }

        private sealed class OriginalBounds
        {
            public double MinWidth { get; }
            public double MinHeight { get; }
            public double MaxWidth { get; }
            public double MaxHeight { get; }
            public bool Applying { get; set; }

            public OriginalBounds(Window window)
            {
                MinWidth = window.MinWidth;
                MinHeight = window.MinHeight;
                MaxWidth = window.MaxWidth;
                MaxHeight = window.MaxHeight;
            }
        }
    }
}
