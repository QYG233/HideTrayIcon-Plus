using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;

namespace HideTrayIconPlus
{
    internal static class WpfStyles
    {
        public static Color WindowColor;
        public static Color SidebarColor;
        public static Color ContentColor;
        public static Color CardColor;
        public static Color RowColor;
        public static Color BorderColor;
        public static Color TextColor;
        public static Color MutedColor;
        public static Color AccentColor;
        public static Color MintColor;
        public static Color HoverColor;
        public static bool IsDark;

        [DllImport("dwmapi.dll")]
        private static extern int DwmGetColorizationColor(out uint color, out bool opaque);

        static WpfStyles() { LoadTheme(); }

        public static void LoadTheme()
        {
            int light = 1;
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                    if (key != null) light = Convert.ToInt32(key.GetValue("AppsUseLightTheme", 1));
            }
            catch { }
            IsDark = light == 0;
            WindowColor = IsDark ? Color.FromRgb(32, 32, 32) : Color.FromRgb(243, 243, 243);
            SidebarColor = IsDark ? Color.FromRgb(44, 44, 44) : Color.FromRgb(238, 238, 238);
            ContentColor = IsDark ? Color.FromRgb(32, 32, 32) : Color.FromRgb(243, 243, 243);
            CardColor = IsDark ? Color.FromRgb(43, 43, 43) : Color.FromRgb(255, 255, 255);
            RowColor = CardColor;
            BorderColor = IsDark ? Color.FromRgb(61, 61, 61) : Color.FromRgb(229, 229, 229);
            TextColor = IsDark ? Color.FromRgb(255, 255, 255) : Color.FromRgb(27, 27, 27);
            MutedColor = IsDark ? Color.FromRgb(197, 197, 197) : Color.FromRgb(97, 97, 97);
            MintColor = IsDark ? Color.FromRgb(108, 203, 95) : Color.FromRgb(15, 123, 15);
            HoverColor = IsDark ? Color.FromRgb(51, 51, 51) : Color.FromRgb(246, 246, 246);
            AccentColor = IsDark ? Color.FromRgb(76, 194, 255) : Color.FromRgb(0, 103, 192);
            try
            {
                uint argb; bool opaque;
                if (DwmGetColorizationColor(out argb, out opaque) == 0)
                    AccentColor = Color.FromRgb((byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);
            }
            catch { }
            int luminance = (AccentColor.R * 299 + AccentColor.G * 587 + AccentColor.B * 114) / 1000;
            if (IsDark && luminance < 135)
            {
                AccentColor = Color.FromRgb(
                    (byte)(AccentColor.R + (255 - AccentColor.R) * 0.48),
                    (byte)(AccentColor.G + (255 - AccentColor.G) * 0.48),
                    (byte)(AccentColor.B + (255 - AccentColor.B) * 0.48));
            }
            else if (!IsDark && luminance > 190)
            {
                AccentColor = Color.FromRgb(
                    (byte)(AccentColor.R * 0.65),
                    (byte)(AccentColor.G * 0.65),
                    (byte)(AccentColor.B * 0.65));
            }
        }

        public static Brush Brush(Color color) { SolidColorBrush brush = new SolidColorBrush(color); brush.Freeze(); return brush; }
        public static Brush Accent { get { return Brush(AccentColor); } }
        public static Brush AccentText
        {
            get
            {
                int luminance = (AccentColor.R * 299 + AccentColor.G * 587 + AccentColor.B * 114) / 1000;
                return luminance > 150 ? System.Windows.Media.Brushes.Black : System.Windows.Media.Brushes.White;
            }
        }
        public static Brush Text { get { return Brush(TextColor); } }
        public static Brush Muted { get { return Brush(MutedColor); } }
        public static FontFamily Font { get { return new FontFamily("Segoe UI Variable Text, Segoe UI, Microsoft YaHei UI"); } }
        public static FontFamily IconFont { get { return new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"); } }

        public static Button Button(string content, bool primary = false, double width = 0)
        {
            Button button = new Button
            {
                Content = content,
                Height = 34,
                MinWidth = 76,
                Padding = new Thickness(14, 0, 14, 0),
                Margin = new Thickness(0, 0, 8, 0),
                Foreground = primary ? AccentText : Text,
                Background = primary ? Accent : CardColor == default(Color) ? System.Windows.Media.Brushes.White : Brush(CardColor),
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand,
                FontFamily = Font,
                FontSize = 12,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            if (width > 0) button.Width = width;
            Color hover = primary ? AccentColor : HoverColor;
            ControlTemplate template = new ControlTemplate(typeof(Button));
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border), "border");
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(System.Windows.Controls.Button.BackgroundProperty));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
            if (primary) border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(System.Windows.Controls.Button.BackgroundProperty));
            else border.SetValue(Border.BorderBrushProperty, Brush(BorderColor));
            border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            border.SetValue(Border.SnapsToDevicePixelsProperty, true);
            FrameworkElementFactory presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenter.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            presenter.SetValue(ContentPresenter.RecognizesAccessKeyProperty, true);
            border.AppendChild(presenter);
            template.VisualTree = border;
            Trigger over = new Trigger { Property = System.Windows.Controls.Button.IsMouseOverProperty, Value = true };
            over.Setters.Add(new Setter(Border.BackgroundProperty, Brush(hover), "border"));
            over.Setters.Add(new Setter(Border.BorderBrushProperty, Brush(hover), "border"));
            Trigger pressed = new Trigger { Property = System.Windows.Controls.Button.IsPressedProperty, Value = true };
            pressed.Setters.Add(new Setter(UIElement.OpacityProperty, 0.75));
            Trigger disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.4));
            template.Triggers.Add(over);
            template.Triggers.Add(pressed);
            template.Triggers.Add(disabled);
            button.Template = template;
            return button;
        }

        public static Button NavButton(string glyph, string text)
        {
            StackPanel content = new StackPanel { Orientation = Orientation.Horizontal };
            content.Children.Add(new TextBlock
            {
                Text = glyph,
                Width = 25,
                FontFamily = IconFont,
                FontSize = 14,
                Foreground = Text,
                VerticalAlignment = VerticalAlignment.Center
            });
            content.Children.Add(new TextBlock
            {
                Text = text,
                FontFamily = Font,
                FontSize = 12,
                Foreground = Text,
                VerticalAlignment = VerticalAlignment.Center
            });
            Button button = new Button
            {
                Content = content,
                Height = 38,
                MinWidth = 76,
                Padding = new Thickness(14, 0, 10, 0),
                Margin = new Thickness(8, 2, 8, 2),
                Foreground = Text,
                Background = System.Windows.Media.Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand,
                FontFamily = Font,
                FontSize = 12,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            ControlTemplate template = new ControlTemplate(typeof(Button));
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border), "border");
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(System.Windows.Controls.Button.BackgroundProperty));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
            border.SetValue(Border.BorderBrushProperty, System.Windows.Media.Brushes.Transparent);
            border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            FrameworkElementFactory presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            presenter.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            presenter.SetValue(ContentPresenter.RecognizesAccessKeyProperty, true);
            border.AppendChild(presenter);
            template.VisualTree = border;
            Trigger over = new Trigger { Property = System.Windows.Controls.Button.IsMouseOverProperty, Value = true };
            over.Setters.Add(new Setter(Border.BackgroundProperty, Brush(HoverColor), "border"));
            over.Setters.Add(new Setter(Border.BorderBrushProperty, System.Windows.Media.Brushes.Transparent, "border"));
            template.Triggers.Add(over);
            button.Template = template;
            return button;
        }

        public static TextBox SearchBox()
        {
            TextBox box = new TextBox
            {
                Height = 34,
                MinWidth = 240,
                Padding = new Thickness(12, 6, 12, 6),
                FontSize = 12,
                FontFamily = Font,
                Foreground = Text,
                Background = Brush(CardColor),
                BorderThickness = new Thickness(0),
                BorderBrush = Brush(BorderColor),
                CaretBrush = Text,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            ControlTemplate template = new ControlTemplate(typeof(TextBox));
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border), "border");
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(TextBox.BackgroundProperty));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
            border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(TextBox.BorderBrushProperty));
            border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            FrameworkElementFactory host = new FrameworkElementFactory(typeof(ScrollViewer), "PART_ContentHost");
            border.AppendChild(host);
            template.VisualTree = border;
            Trigger focus = new Trigger { Property = UIElement.IsKeyboardFocusWithinProperty, Value = true };
            focus.Setters.Add(new Setter(Border.BorderBrushProperty, Accent, "border"));
            template.Triggers.Add(focus);
            box.Template = template;
            return box;
        }

        public static CheckBox SelectBox()
        {
            CheckBox box = new CheckBox { Width = 20, Height = 20, Cursor = System.Windows.Input.Cursors.Hand };
            ControlTemplate template = new ControlTemplate(typeof(CheckBox));
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border), "box");
            border.SetValue(Border.WidthProperty, 18.0);
            border.SetValue(Border.HeightProperty, 18.0);
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(3));
            border.SetValue(Border.BackgroundProperty, Brush(CardColor));
            border.SetValue(Border.BorderBrushProperty, Brush(MutedColor));
            border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            FrameworkElementFactory mark = new FrameworkElementFactory(typeof(TextBlock), "mark");
            mark.SetValue(TextBlock.TextProperty, "✓");
            mark.SetValue(TextBlock.ForegroundProperty, AccentText);
            mark.SetValue(TextBlock.FontSizeProperty, 12.0);
            mark.SetValue(TextBlock.FontWeightProperty, FontWeights.Bold);
            mark.SetValue(TextBlock.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            mark.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
            mark.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed);
            border.AppendChild(mark);
            template.VisualTree = border;
            Trigger check = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
            check.Setters.Add(new Setter(Border.BackgroundProperty, Accent, "box"));
            check.Setters.Add(new Setter(Border.BorderBrushProperty, Accent, "box"));
            check.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "mark"));
            template.Triggers.Add(check);
            box.Template = template;
            return box;
        }

        public static CheckBox Toggle(string text, bool isChecked)
        {
            CheckBox box = new CheckBox
            {
                Content = text,
                IsChecked = isChecked,
                Foreground = Text,
                FontSize = 12,
                FontFamily = Font,
                Cursor = System.Windows.Input.Cursors.Hand,
                MinWidth = 40,
                MinHeight = 20
            };
            ControlTemplate template = new ControlTemplate(typeof(CheckBox));
            FrameworkElementFactory track = new FrameworkElementFactory(typeof(Border), "track");
            track.SetValue(Border.WidthProperty, 40.0);
            track.SetValue(Border.HeightProperty, 20.0);
            track.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
            track.SetValue(Border.BackgroundProperty, Brush(CardColor));
            track.SetValue(Border.BorderBrushProperty, Brush(MutedColor));
            track.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            FrameworkElementFactory knob = new FrameworkElementFactory(typeof(Ellipse), "knob");
            knob.SetValue(Shape.WidthProperty, 12.0);
            knob.SetValue(Shape.HeightProperty, 12.0);
            knob.SetValue(Shape.FillProperty, Brush(MutedColor));
            knob.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            knob.SetValue(FrameworkElement.MarginProperty, new Thickness(4, 0, 4, 0));
            track.AppendChild(knob);
            template.VisualTree = track;
            Trigger check = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
            check.Setters.Add(new Setter(Border.BackgroundProperty, Accent, "track"));
            check.Setters.Add(new Setter(Border.BorderBrushProperty, Accent, "track"));
            check.Setters.Add(new Setter(Shape.FillProperty, AccentText, "knob"));
            check.Setters.Add(new Setter(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right, "knob"));
            template.Triggers.Add(check);
            box.Template = template;
            return box;
        }
    }
}
