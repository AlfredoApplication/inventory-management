using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media.Animation;

namespace LoginAppFramework
{
    // The pane always reserves its own grid column. Keep content at its final
    // width during the short reveal so text and tabs do not reflow each frame.
    public sealed class DetailPaneTransition
    {
        private readonly Border _panel;
        private readonly Thumb _splitter;
        private readonly FrameworkElement _content;
        private readonly double _contentWidth;
        private readonly HorizontalAlignment _contentAlignment;
        private readonly bool? _animate;
        private int _generation;

        public DetailPaneTransition(Border panel, Thumb splitter, bool? animate = null)
        {
            _panel = panel ?? throw new ArgumentNullException(nameof(panel));
            _splitter = splitter ?? throw new ArgumentNullException(nameof(splitter));
            _content = panel.Child as FrameworkElement;
            _contentWidth = _content?.Width ?? double.NaN;
            _contentAlignment = _content?.HorizontalAlignment ?? HorizontalAlignment.Stretch;
            _animate = animate;
        }

        private bool AnimationsEnabled => _animate ?? SystemParameters.ClientAreaAnimation;

        public void Open(double width)
        {
            double fromWidth = _panel.Visibility == Visibility.Visible ? _panel.Width : 0;
            double fromOpacity = _panel.Visibility == Visibility.Visible ? _panel.Opacity : 0;
            int generation = StopAnimations();

            _panel.Visibility = Visibility.Visible;
            _splitter.Visibility = Visibility.Visible;
            if (!AnimationsEnabled || width <= 0)
            {
                SetOpen(width);
                return;
            }

            HoldContentWidth(width);
            _panel.IsHitTestVisible = false;
            _splitter.IsHitTestVisible = false;
            _panel.Width = width;
            _panel.Opacity = 1;

            var resize = CreateAnimation(Math.Max(0, fromWidth), width, 210, EasingMode.EaseOut);
            resize.Completed += (_, _) =>
            {
                if (generation != _generation) return;
                StopAnimations();
                SetOpen(width);
            };

            _panel.BeginAnimation(UIElement.OpacityProperty,
                CreateAnimation(fromOpacity, 1, 170, EasingMode.EaseOut));
            _panel.BeginAnimation(FrameworkElement.WidthProperty, resize);
        }

        public void Close()
        {
            if (_panel.Visibility == Visibility.Collapsed)
                return;

            double fromWidth = _panel.Width;
            double fromOpacity = _panel.Opacity;
            int generation = StopAnimations();
            _panel.IsHitTestVisible = false;
            _splitter.IsHitTestVisible = false;

            if (!AnimationsEnabled || fromWidth <= 0)
            {
                SetClosed();
                return;
            }

            HoldContentWidth(fromWidth);
            _panel.Width = 0;
            _panel.Opacity = 0;
            var resize = CreateAnimation(fromWidth, 0, 170, EasingMode.EaseInOut);
            resize.Completed += (_, _) =>
            {
                if (generation != _generation) return;
                StopAnimations();
                SetClosed();
            };

            _panel.BeginAnimation(UIElement.OpacityProperty,
                CreateAnimation(fromOpacity, 0, 140, EasingMode.EaseIn));
            _panel.BeginAnimation(FrameworkElement.WidthProperty, resize);
        }

        public void Resize(double width)
        {
            StopAnimations();
            SetOpen(width);
        }

        private int StopAnimations()
        {
            int generation = ++_generation;
            _panel.BeginAnimation(FrameworkElement.WidthProperty, null);
            _panel.BeginAnimation(UIElement.OpacityProperty, null);
            return generation;
        }

        private void SetOpen(double width)
        {
            RestoreContent();
            _panel.Width = Math.Max(0, width);
            _panel.Opacity = 1;
            _panel.Visibility = Visibility.Visible;
            _panel.IsHitTestVisible = true;
            _splitter.Visibility = Visibility.Visible;
            _splitter.IsHitTestVisible = true;
        }

        private void SetClosed()
        {
            _panel.Visibility = Visibility.Collapsed;
            _splitter.Visibility = Visibility.Collapsed;
            _panel.Width = 0;
            _panel.Opacity = 0;
            RestoreContent();
        }

        private void HoldContentWidth(double width)
        {
            if (_content == null) return;
            _content.Width = Math.Max(0, width - _panel.BorderThickness.Left - _panel.BorderThickness.Right);
            _content.HorizontalAlignment = HorizontalAlignment.Right;
        }

        private void RestoreContent()
        {
            if (_content == null) return;
            _content.Width = _contentWidth;
            _content.HorizontalAlignment = _contentAlignment;
        }

        private static DoubleAnimation CreateAnimation(double from, double to, int milliseconds, EasingMode mode)
            => new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(milliseconds))
            {
                EasingFunction = new CubicEase { EasingMode = mode },
                FillBehavior = FillBehavior.Stop
            };
    }
}
