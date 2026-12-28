using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using DesktopClock.Core;

namespace DesktopClock.UI
{
    /// <summary>The X in a clock's top right corner. It shows only while the mouse is over the clock.</summary>
    public sealed class CloseMark : Border
    {
        static readonly Brush Back = Paint("#1C1619"), Rim = Paint("#5A4850"), Ink = Paint("#F4EAED"), Hot = Paint("#FFB7C5"), OnHot = Paint("#2A1319");

        readonly Path _cross = new Path { Data = Geometry.Parse("M0,0 L1,1 M1,0 L0,1"), Stretch = Stretch.Fill, Stroke = Ink, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
        bool _pressed;

        public event Action Clicked;

        public CloseMark()
        {
            System.Windows.Automation.AutomationProperties.SetName(this, "Close this clock");
            HorizontalAlignment = HorizontalAlignment.Right;
            VerticalAlignment = VerticalAlignment.Top;
            Visibility = Visibility.Collapsed;
            Cursor = Cursors.Hand;
            Child = _cross;
            BorderThickness = new Thickness(1);
            Color(false);
        }

        static Brush Paint(string hex) { var b = new SolidColorBrush(Hex.Parse(hex)); b.Freeze(); return b; }

        void Color(bool hot)
        {
            Background = hot ? Hot : Back;
            BorderBrush = hot ? Hot : Rim;
            _cross.Stroke = hot ? OnHot : Ink;
        }

        /// <summary>
        /// Sizes the X for a clock of this height and tucks it inside the rounded corner.
        /// Outside the curve the window is see-through, so the mouse would leave the clock before it got there.
        /// </summary>
        public void Fit(double clockHeight)
        {
            double size = Num.Clamp(clockHeight * 0.15, 18, 36, 18), half = size / 2, curve = clockHeight * 0.2;
            double inset = Math.Max(half + 4, curve - (curve - half - 4) / Math.Sqrt(2));
            Width = Height = size;
            CornerRadius = new CornerRadius(half);
            Margin = new Thickness(0, inset - half, inset - half, 0);
            Padding = new Thickness(size * 0.26);
            _cross.StrokeThickness = Math.Max(1.6, size * 0.08);
        }

        protected override void OnMouseEnter(MouseEventArgs e) { base.OnMouseEnter(e); Color(true); }

        protected override void OnMouseLeave(MouseEventArgs e) { base.OnMouseLeave(e); Color(false); _pressed = false; }

        // Handled, so that pressing the X neither drags nor resizes the clock.
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { base.OnMouseLeftButtonDown(e); _pressed = true; e.Handled = true; }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);
            if (!_pressed) return;
            _pressed = false;
            e.Handled = true;
            if (Clicked != null) Clicked();
        }
    }
}
