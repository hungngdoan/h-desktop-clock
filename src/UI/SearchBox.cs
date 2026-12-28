using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using DesktopClock.Core;

namespace DesktopClock.UI
{
    /// <summary>
    /// A text box with a list that narrows as you type. Enter or a click picks, the arrow keys move, Esc puts the old choice back.
    /// The keyboard stays in the text box the whole time, so the list never takes the focus away from typing.
    /// </summary>
    public sealed class SearchBox : Grid
    {
        readonly Func<string, IList<object>> _find;
        readonly TextBox _box = new TextBox { Padding = new Thickness(0, 0, 22, 0) };
        readonly ListBox _list;
        readonly TextBlock _none;
        readonly Border _frame;
        readonly Popup _popup;
        string _current = "";
        bool _setting, _typed;

        /// <summary>Raised with the item the user picked.</summary>
        public event Action<object> Picked;

        /// <summary>find returns the matches for some text, best first, and everything for an empty text.</summary>
        public SearchBox(string name, string noMatch, Func<string, IList<object>> find)
        {
            _find = find;
            var res = Application.Current.Resources;
            System.Windows.Automation.AutomationProperties.SetName(_box, name);
            var glass = new System.Windows.Shapes.Path { Data = Geometry.Parse("M5,0 A5,5 0 1 1 4.99,0 M8.6,8.6 L12.5,12.5"), Stroke = (Brush)res["Soft"], StrokeThickness = 1.6, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0), IsHitTestVisible = false };
            _list = new ListBox { MaxHeight = 400, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Focusable = false };
            ScrollViewer.SetHorizontalScrollBarVisibility(_list, ScrollBarVisibility.Disabled);
            _none = new TextBlock { Text = noMatch, Style = (Style)res["Hint"], Margin = new Thickness(14, 8, 14, 9) };
            var stack = new StackPanel();
            stack.Children.Add(_none);
            stack.Children.Add(_list);
            _frame = new Border { Child = stack, Background = (Brush)res["Field"], BorderBrush = (Brush)res["Edge"], BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(0, 4, 0, 4), Margin = new Thickness(0, 0, 0, 4) };
            // It opens upwards, so a list that gets shorter stays next to the box.
            _popup = new Popup { Child = _frame, PlacementTarget = this, Placement = PlacementMode.Top, AllowsTransparency = true, StaysOpen = true, Focusable = false };
            Children.Add(_box);
            Children.Add(glass);
            Children.Add(_popup);

            _box.TextChanged += (s, e) => { if (!_setting) { _typed = true; Open(_box.Text); } };
            _box.PreviewKeyDown += (s, e) => e.Handled = OnKey(e.Key);
            _box.PreviewMouseLeftButtonDown += (s, e) =>
            {
                if (_popup.IsOpen) return;
                _box.Focus();
                _box.SelectAll();
                Open("");
                e.Handled = true;
            };
            _box.LostKeyboardFocus += (s, e) => Leave();
            _list.PreviewMouseLeftButtonUp += (s, e) =>
            {
                var item = ItemsControl.ContainerFromElement(_list, (DependencyObject)e.OriginalSource) as ListBoxItem;
                if (item != null) Pick(item.Content);
            };
            RoutedEventHandler attach = null;
            attach = (s, e) =>
            {
                Loaded -= attach;
                var w = Window.GetWindow(this);
                w.Deactivated += (x, y) => Leave();
                w.LocationChanged += (x, y) => Leave();
                w.PreviewMouseDown += (x, y) => { if (!Owns(y.OriginalSource as Visual)) Leave(); };
            };
            Loaded += attach;
        }

        bool Owns(Visual v) { return v != null && (IsAncestorOf(v) || _frame.IsAncestorOf(v)); }

        /// <summary>Shows the current choice, unless the user is in the middle of typing.</summary>
        public void Show(string current)
        {
            _current = current;
            if (!_popup.IsOpen) SetText();
        }

        void SetText()
        {
            _typed = false;
            _setting = true;
            _box.Text = _current;
            _setting = false;
        }

        void Open(string text)
        {
            var found = _find(text);
            _list.ItemsSource = found;
            _none.Visibility = found.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            _list.Visibility = found.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            _list.SelectedIndex = 0;
            if (!_typed) foreach (var o in found) if (o.ToString() == _current) { _list.SelectedItem = o; break; }
            _frame.Width = ActualWidth;
            _popup.IsOpen = true;
            if (found.Count > 0) _list.ScrollIntoView(_list.SelectedItem);
        }

        bool OnKey(Key key)
        {
            int step = key == Key.Down ? 1 : key == Key.Up ? -1 : key == Key.PageDown ? 8 : key == Key.PageUp ? -8 : 0;
            if (step != 0)
            {
                if (!_popup.IsOpen) { Open(""); return true; }
                if (_list.Items.Count == 0) return true;
                _list.SelectedIndex = Math.Max(0, Math.Min(_list.Items.Count - 1, _list.SelectedIndex + step));
                _list.ScrollIntoView(_list.SelectedItem);
                return true;
            }
            if (!_popup.IsOpen) return false;
            if (key == Key.Enter) { if (_list.SelectedItem != null) Pick(_list.SelectedItem); return true; }
            if (key == Key.Escape) { Close(); return true; }
            return false;
        }

        void Close()
        {
            _popup.IsOpen = false;
            SetText();
            if (_box.IsKeyboardFocused) _box.SelectAll();
        }

        void Pick(object item)
        {
            Close();
            if (Picked != null) Picked(item);
            if (_box.IsKeyboardFocused) _box.SelectAll();
        }

        /// <summary>Leaving with a full name typed picks it. Leaving with anything less puts the old choice back.</summary>
        void Leave()
        {
            if (!_popup.IsOpen) return;
            var first = _typed && _list.Items.Count > 0 ? _list.Items[0] : null;
            if (first != null && Cities.Plain(first.ToString().Split(',')[0]) == Cities.Plain(_box.Text)) Pick(first);
            else Close();
        }
    }
}
