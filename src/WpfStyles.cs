using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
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
        public static Color AccentHoverColor;
        public static Color AccentPressedColor;
        public static Color MintColor;
        public static Color ErrorColor;
        public static Color WarningColor;
        public static Color HoverColor;
        public static bool IsDark;

        [DllImport("dwmapi.dll")]
        private static extern int DwmGetColorizationColor(out uint color, out bool opaque);

        static WpfStyles() { LoadTheme(); }

        public static bool MotionEnabled { get { return SystemParameters.ClientAreaAnimation; } }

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
            ContentColor = WindowColor;
            CardColor = IsDark ? Color.FromRgb(43, 43, 43) : Color.FromRgb(255, 255, 255);
            RowColor = CardColor;
            BorderColor = IsDark ? Color.FromRgb(61, 61, 61) : Color.FromRgb(229, 229, 229);
            TextColor = IsDark ? Color.FromRgb(255, 255, 255) : Color.FromRgb(27, 27, 27);
            MutedColor = IsDark ? Color.FromRgb(197, 197, 197) : Color.FromRgb(97, 97, 97);
            MintColor = IsDark ? Color.FromRgb(108, 203, 95) : Color.FromRgb(15, 123, 15);
            ErrorColor = IsDark ? Color.FromRgb(255, 153, 164) : Color.FromRgb(196, 43, 28);
            WarningColor = IsDark ? Color.FromRgb(252, 225, 156) : Color.FromRgb(157, 93, 0);
            HoverColor = IsDark ? Color.FromRgb(55, 55, 55) : Color.FromRgb(245, 245, 245);
            AccentColor = IsDark ? Color.FromRgb(76, 194, 255) : Color.FromRgb(0, 103, 192);
            if (SystemParameters.HighContrast)
            {
                WindowColor = SystemColors.WindowColor;
                SidebarColor = SystemColors.ControlColor;
                ContentColor = SystemColors.WindowColor;
                CardColor = SystemColors.WindowColor;
                RowColor = SystemColors.WindowColor;
                BorderColor = SystemColors.WindowTextColor;
                TextColor = SystemColors.WindowTextColor;
                MutedColor = SystemColors.GrayTextColor;
                AccentColor = SystemColors.HighlightColor;
                HoverColor = SystemColors.HighlightColor;
                MintColor = SystemColors.WindowTextColor;
                ErrorColor = SystemColors.WindowTextColor;
                WarningColor = SystemColors.WindowTextColor;
            }
            else
            {
                try
                {
                    uint argb; bool opaque;
                    if (DwmGetColorizationColor(out argb, out opaque) == 0)
                        AccentColor = Color.FromRgb((byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);
                }
                catch { }
                if (IsDark && RelativeLuminance(AccentColor) < 0.25)
                    AccentColor = Blend(AccentColor, Colors.White, 0.48);
                else if (!IsDark && RelativeLuminance(AccentColor) > 0.65)
                    AccentColor = Blend(AccentColor, Colors.Black, 0.35);
            }
            AccentHoverColor = Blend(AccentColor, IsDark ? Colors.White : Colors.Black, 0.12);
            AccentPressedColor = Blend(AccentColor, IsDark ? Colors.White : Colors.Black, 0.24);
        }

        private static Color Blend(Color from, Color to, double amount)
        {
            return Color.FromRgb(
                (byte)(from.R + (to.R - from.R) * amount),
                (byte)(from.G + (to.G - from.G) * amount),
                (byte)(from.B + (to.B - from.B) * amount));
        }

        private static double RelativeLuminance(Color color)
        {
            return LuminanceChannel(color.R / 255.0) * 0.2126 + LuminanceChannel(color.G / 255.0) * 0.7152 + LuminanceChannel(color.B / 255.0) * 0.0722;
        }

        private static double LuminanceChannel(double value)
        {
            return value <= 0.03928 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }

        public static Brush Brush(Color color) { SolidColorBrush brush = new SolidColorBrush(color); brush.Freeze(); return brush; }
        public static Brush Accent { get { return Brush(AccentColor); } }
        public static Brush AccentText
        {
            get
            {
                double luminance = RelativeLuminance(AccentColor);
                double whiteContrast = 1.05 / (luminance + 0.05);
                double blackContrast = (luminance + 0.05) / 0.05;
                return blackContrast >= whiteContrast ? Brushes.Black : Brushes.White;
            }
        }
        public static Brush Text { get { return Brush(TextColor); } }
        public static Brush Muted { get { return Brush(MutedColor); } }
        public static FontFamily Font { get { return new FontFamily("Segoe UI Variable Text, Segoe UI, Microsoft YaHei UI"); } }
        public static FontFamily IconFont { get { return new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"); } }

        public static void FadeIn(UIElement element, int milliseconds = 160)
        {
            if (element == null) return;
            element.Opacity = 1;
            if (!MotionEnabled) return;
            element.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(milliseconds))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            });
        }

        private static void AnimateBrush(Control control, Color target, int milliseconds = 120)
        {
            SolidColorBrush brush = control.Background as SolidColorBrush;
            if (brush == null || brush.IsFrozen)
            {
                brush = new SolidColorBrush(brush == null ? Colors.Transparent : brush.Color);
                control.Background = brush;
            }
            if (!MotionEnabled)
            {
                brush.BeginAnimation(SolidColorBrush.ColorProperty, null);
                brush.Color = target;
                return;
            }
            brush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(target, TimeSpan.FromMilliseconds(milliseconds))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            });
        }

        public static Button Button(string content, bool primary = false, double width = 0)
        {
            Color normal = primary ? AccentColor : CardColor;
            Color hover = primary ? AccentHoverColor : HoverColor;
            Color pressed = primary ? AccentPressedColor : Blend(HoverColor, TextColor, 0.08);
            Button button = new Button
            {
                Content = content,
                Height = 36,
                MinWidth = 80,
                Padding = new Thickness(16, 0, 16, 0),
                Margin = new Thickness(0, 0, 8, 0),
                Foreground = primary ? AccentText : Text,
                Background = Brush(normal),
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand,
                FontFamily = Font,
                FontSize = 13,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                SnapsToDevicePixels = true
            };
            if (width > 0) button.Width = width;
            if (!string.IsNullOrWhiteSpace(content)) AutomationProperties.SetName(button, content);
            ControlTemplate template = new ControlTemplate(typeof(Button));
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border), "border");
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(System.Windows.Controls.Button.BackgroundProperty));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
            border.SetValue(Border.BorderBrushProperty, primary ? Accent : Brush(BorderColor));
            border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            border.SetValue(Border.SnapsToDevicePixelsProperty, true);
            FrameworkElementFactory presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenter.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            presenter.SetValue(ContentPresenter.RecognizesAccessKeyProperty, true);
            border.AppendChild(presenter);
            template.VisualTree = border;
            Trigger pressedTrigger = new Trigger { Property = System.Windows.Controls.Button.IsPressedProperty, Value = true };
            pressedTrigger.Setters.Add(new Setter(UIElement.OpacityProperty, 0.78));
            Trigger disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.42));
            Trigger focus = new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true };
            focus.Setters.Add(new Setter(Border.BorderBrushProperty, Accent, "border"));
            focus.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(2), "border"));
            template.Triggers.Add(pressedTrigger);
            template.Triggers.Add(disabled);
            template.Triggers.Add(focus);
            button.Template = template;
            button.MouseEnter += delegate { AnimateBrush(button, hover); };
            button.MouseLeave += delegate { AnimateBrush(button, normal); };
            button.PreviewMouseLeftButtonDown += delegate { AnimateBrush(button, pressed); };
            button.PreviewMouseLeftButtonUp += delegate { AnimateBrush(button, button.IsMouseOver ? hover : normal); };
            return button;
        }

        public static Button NavButton(string glyph, string text)
        {
            StackPanel content = new StackPanel { Orientation = Orientation.Horizontal };
            content.Children.Add(new TextBlock
            {
                Text = glyph,
                Width = 28,
                FontFamily = IconFont,
                FontSize = 16,
                Foreground = Text,
                VerticalAlignment = VerticalAlignment.Center
            });
            content.Children.Add(new TextBlock
            {
                Text = text,
                FontFamily = Font,
                FontSize = 13,
                Foreground = Text,
                VerticalAlignment = VerticalAlignment.Center
            });
            Button button = new Button
            {
                Content = content,
                Height = 40,
                MinWidth = 76,
                Padding = new Thickness(16, 0, 10, 0),
                Margin = new Thickness(8, 2, 8, 2),
                Foreground = Text,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand,
                FontFamily = Font,
                FontSize = 13,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Tag = string.Empty,
                ToolTip = text
            };
            AutomationProperties.SetName(button, text);
            ControlTemplate template = new ControlTemplate(typeof(Button));
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border), "border");
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(System.Windows.Controls.Button.BackgroundProperty));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
            border.SetValue(Border.BorderBrushProperty, Brushes.Transparent);
            border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            FrameworkElementFactory grid = new FrameworkElementFactory(typeof(Grid));
            FrameworkElementFactory indicator = new FrameworkElementFactory(typeof(Border), "indicator");
            indicator.SetValue(Border.WidthProperty, 3.0);
            indicator.SetValue(Border.HeightProperty, 16.0);
            indicator.SetValue(Border.BackgroundProperty, Accent);
            indicator.SetValue(Border.CornerRadiusProperty, new CornerRadius(2));
            indicator.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            indicator.SetValue(UIElement.OpacityProperty, 0.0);
            grid.AppendChild(indicator);
            FrameworkElementFactory presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            presenter.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            presenter.SetValue(ContentPresenter.RecognizesAccessKeyProperty, true);
            grid.AppendChild(presenter);
            border.AppendChild(grid);
            template.VisualTree = border;
            Trigger selected = new Trigger { Property = FrameworkElement.TagProperty, Value = "Selected" };
            selected.Setters.Add(new Setter(UIElement.OpacityProperty, 1.0, "indicator"));
            Trigger focus = new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true };
            focus.Setters.Add(new Setter(Border.BorderBrushProperty, Accent, "border"));
            focus.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(2), "border"));
            template.Triggers.Add(selected);
            template.Triggers.Add(focus);
            button.Template = template;
            button.MouseEnter += delegate { AnimateBrush(button, HoverColor); };
            button.MouseLeave += delegate { AnimateBrush(button, string.Equals(button.Tag as string, "Selected", StringComparison.Ordinal) ? CardColor : Colors.Transparent); };
            return button;
        }

        public static void SetNavSelected(Button button, bool selected)
        {
            if (button == null) return;
            button.Tag = selected ? "Selected" : string.Empty;
            button.FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal;
            AnimateBrush(button, selected ? CardColor : Colors.Transparent, 140);
        }

        public static TextBox SearchBox()
        {
            TextBox box = new TextBox
            {
                Height = 38,
                MinWidth = 240,
                Padding = new Thickness(12, 7, 12, 7),
                FontSize = 13,
                FontFamily = Font,
                Foreground = Text,
                Background = Brush(CardColor),
                BorderThickness = new Thickness(0),
                BorderBrush = Brush(BorderColor),
                CaretBrush = Text,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            AutomationProperties.SetName(box, "搜索托盘图标");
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
            focus.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(2), "border"));
            template.Triggers.Add(focus);
            box.Template = template;
            return box;
        }

        public static ComboBox FilterComboBox()
        {
            ComboBox box = new ComboBox
            {
                Width = 120,
                Height = 38,
                FontFamily = Font,
                FontSize = 12,
                Foreground = Text,
                Background = Brush(CardColor),
                HorizontalContentAlignment = HorizontalAlignment.Stretch
            };
            Style itemStyle = new Style(typeof(ComboBoxItem));
            itemStyle.Setters.Add(new Setter(Control.ForegroundProperty, Text));
            itemStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(10, 8, 10, 8)));
            itemStyle.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));
            ControlTemplate itemTemplate = new ControlTemplate(typeof(ComboBoxItem));
            FrameworkElementFactory itemBorder = new FrameworkElementFactory(typeof(Border), "itemBorder");
            itemBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(3));
            itemBorder.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            itemBorder.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
            FrameworkElementFactory itemContent = new FrameworkElementFactory(typeof(ContentPresenter));
            itemContent.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            itemBorder.AppendChild(itemContent);
            itemTemplate.VisualTree = itemBorder;
            Trigger hover = new Trigger { Property = ComboBoxItem.IsHighlightedProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, Brush(HoverColor), "itemBorder"));
            Trigger selected = new Trigger { property = ComboBoxItem.IsSelectedProperty, Value = true };
            selected.Setters.Add(new Setter(TextElement.ForegroundProperty, Accent));
            itemTemplate.Triggers.Add(hover);
            itemTemplate.Triggers.Add(selected);
            itemStyle.Setters.Add(new Setter(Control.TemplateProperty, itemTemplate));
            box.ItemContainerStyle = itemStyle;

            ControlTemplate toggleTemplate = new ControlTemplate(typeof(ToggleButton));
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border), "border");
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(ComboBox.BackgroundProperty));
            border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(ComboBox.BorderBrushProperty));
            border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(ComboBox.BorderThicknessProperty));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
            FrameworkElementFactory contentGrid = new FrameworkElementFactory(typeof(Grid));
            FrameworkElementFactory selectedContent = new FrameworkElementFactory(typeof(ContentPresenter));
            selectedContent.SetValue(ContentPresenter.ContentProperty, new System.Windows.Data.Binding("SelectionBoxItem") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(ComboBox), 1) });
            selectedContent.SetValue(ContentPresenter.MarginProperty, new Thickness(12, 0, 8, 0));
            selectedContent.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            selectedContent.SetValue(TextElement.ForegroundProperty, new TemplateBindingExtension(ComboBox.ForegroundProperty));
            contentGrid.AppendChild(selectedContent);
            FrameworkElementFactory chevron = new FrameworkElementFactory(typeof(TextBlock));
            chevron.SetValue(TextBlock.TextProperty, "\uE70D");
            chevron.SetValue(TextBlock.FontFamilyProperty, IconFont);
            chevron.SetValue(TextBlock.FontSizeProperty, 12.0);
            chevron.SetValue(TextBlock.ForegroundProperty, Muted);
            chevron.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right);
            chevron.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            chevron.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 12, 0));
            contentGrid.AppendChild(chevron);
            border.AppendChild(contentGrid);
            toggleTemplate.VisualTree = border;
            Style toggleStyle = new Style(typeof(ToggleButton));
            toggleStyle.Setters.Add(new Setter(Control.TemplateProperty, toggleTemplate));
            box.Resources.Add(typeof(ToggleButton), toggleStyle);

            ControlTemplate template = new ControlTemplate(typeof(ComboBox));
            FrameworkElementFactory root = new FrameworkElementFactory(typeof(Grid));
            FrameworkElementFactory toggle = new FrameworkElementFactory(typeof(ToggleButton), "PART_ToggleButton");
            toggle.SetValue(ToggleButton.FocusableProperty, false);
            toggle.SetValue(ToggleButton.ClickModeProperty, ClickMode.Press);
            toggle.SetValue(ToggleButton.IsCheckedProperty, new System.Windows.Data.Binding("IsDropDownOpen") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent), Mode = System.Windows.Data.BindingMode.TwoWay });
            toggle.SetValue(Control.BackgroundProperty, new TemplateBindingExtension(ComboBox.BackgroundProperty));
            toggle.SetValue(Control.ForegroundProperty, new TemplateBindingExtension(ComboBox.ForegroundProperty));
            toggle.SetValue(Control.BorderBrushProperty, new TemplateBindingExtension(ComboBox.BorderBrushProperty));
            toggle.SetValue(Control.BorderThicknessProperty, new TemplateBindingExtension(ComboBox.BorderThicknessProperty));
            root.AppendChild(toggle);
            FrameworkElementFactory popup = new FrameworkElementFactory(typeof(System.Windows.Controls.Primitives.Popup), "PART_Popup");
            popup.SetValue(System.Windows.Controls.Primitives.Popup.PlacementProperty, PlacementMode.Bottom);
            popup.SetValue(System.Windows.Controls.Primitives.Popup.AllowsTransparencyProperty, true);
            popup.SetValue(System.Windows.Controls.Primitives.Popup.IsOpenProperty, new TemplateBindingExtension(ComboBox.IsDropDownOpenProperty));
            popup.SetValue(System.Windows.Controls.Primitives.Popup.PopupAnimationProperty, MotionEnabled ? PopupAnimation.Fade : PopupAnimation.None);
            FrameworkElementFactory popupBorder = new FrameworkElementFactory(typeof(Border));
            popupBorder.SetValue(Border.MinWidthProperty, new TemplateBindingExtension(FrameworkElement.ActualWidthProperty));
            popupBorder.SetValue(Border.BackgroundProperty, Brush(CardColor));
            popupBorder.SetValue(Border.BorderBrushProperty, Brush(BorderColor));
            popupBorder.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            popupBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
            popupBorder.SetValue(Border.PaddingProperty, new Thickness(4));
            popupBorder.SetValue(Border.MarginProperty, new Thickness(0, 4, 0, 0));
            FrameworkElementFactory items = new FrameworkElementFactory(typeof(ItemsPresenter));
            popupBorder.AppendChild(items);
            popup.AppendChild(popupBorder);
            root.AppendChild(popup);
            template.VisualTree = root;
            Trigger focus = new Trigger { Property = UIElement.IsKeyboardFocusWithinProperty, Value = true };
            focus.Setters.Add(new Setter(Control.BorderBrushProperty, Accent));
            focus.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(2)));
            template.Triggers.Add(focus);
            box.Template = template;
            return box;
        }

        public static CheckBox SelectBox()
        {
            CheckBox box = new CheckBox { Width = 32, Height = 32, Cursor = System.Windows.Input.Cursors.Hand, Background = Brushes.Transparent };
            AutomationProperties.SetName(box, "选择图标");
            ControlTemplate template = new ControlTemplate(typeof(CheckBox));
            FrameworkElementFactory root = new FrameworkElementFactory(typeof(Grid));
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border), "box");
            border.SetValue(Border.WidthProperty, 18.0);
            border.SetValue(Border.HeightProperty, 18.0);
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(3));
            border.SetValue(Border.BackgroundProperty, Brush(CardColor));
            border.SetValue(Border.BorderBrushProperty, Brush(MutedColor));
            border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            border.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            border.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            FrameworkElementFactory mark = new FrameworkElementFactory(typeof(TextBlock), "mark");
            mark.SetValue(TextBlock.TextProperty, "✓");
            mark.SetValue(TextBlock.ForegroundProperty, AccentText);
            mark.SetValue(TextBlock.FontSizeProperty, 12.0);
            mark.SetValue(TextBlock.FontWeightProperty, FontWeights.Bold);
            mark.SetValue(TextBlock.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            mark.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
            mark.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed);
            border.AppendChild(mark);
            root.AppendChild(border);
            template.VisualTree = root;
            Trigger check = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
            check.Setters.Add(new Setter(Border.BackgroundProperty, Accent, "box"));
            check.Setters.Add(new Setter(Border.BorderBrushProperty, Accent, "box"));
            check.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "mark"));
            Trigger focus = new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true };
            focus.Setters.Add(new Setter(Border.BorderBrushProperty, Accent, "box"));
            focus.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(2), "box"));
            template.Triggers.Add(check);
            template.Triggers.Add(focus);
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
                FontSize = 13,
                FontFamily = Font,
                Cursor = System.Windows.Input.Cursors.Hand,
                Width = 44,
                Height = 32
            };
            AutomationProperties.SetName(box, string.IsNullOrWhiteSpace(text) ? "切换设置" : text);
            ControlTemplate template = new ControlTemplate(typeof(CheckBox));
            FrameworkElementFactory root = new FrameworkElementFactory(typeof(Grid));
            root.SetValue(FrameworkElement.WidthProperty, 44.0);
            root.SetValue(FrameworkElement.HeightProperty, 32.0);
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
            knob.SetValue(FrameworkElement.RenderTransformProperty, new TranslateTransform(isChecked ? 20 : 0, 0));
            track.AppendChild(knob);
            root.AppendChild(track);
            template.VisualTree = root;
            Trigger check = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
            check.Setters.Add(new Setter(Border.BackgroundProperty, Accent, "track"));
            check.Setters.Add(new Setter(Border.BorderBrushProperty, Accent, "track"));
            check.Setters.Add(new Setter(Shape.FillProperty, AccentText, "knob"));
            Trigger focus = new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true };
            focus.Setters.Add(new Setter(Border.BorderBrushProperty, Accent, "track"));
            focus.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(2), "track"));
            template.Triggers.Add(check);
            template.Triggers.Add(focus);
            box.Template = template;
            box.Checked += delegate { AnimateToggle(box, true); };
            box.Unchecked += delegate { AnimateToggle(box, false); };
            box.Loaded += delegate { SetTogglePosition(box, box.IsChecked == true); };
            return box;
        }

        private static void SetTogglePosition(CheckBox box, bool isChecked)
        {
            if (box.Template == null) return;
            Ellipse knob = box.Template.FindName("knob", box) as Ellipse;
            TranslateTransform transform = knob == null ? null : knob.RenderTransform as TranslateTransform;
            if (transform == null) return;
            if (transform.IsFrozen)
            {
                transform = new TranslateTransform();
                knob.RenderTransform = transform;
            }
            transform.X = isChecked ? 20 : 0;
        }

        private static void AnimateToggle(CheckBox box, bool isChecked)
        {
            if (box.Template == null) return;
            Ellipse knob = box.Template.FindName("knob", box) as Ellipse;
            TranslateTransform transform = knob == null ? null : knob.RenderTransform as TranslateTransform;
            if (transform == null) return;
            if (transform.IsFrozen)
            {
                transform = new TranslateTransform();
                knob.RenderTransform = transform;
            }
            double target = isChecked ? 20 : 0;
            if (!MotionEnabled)
            {
                transform.BeginAnimation(TranslateTransform.XProperty, null);
                transform.X = target;
                return;
            }
            transform.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(target, TimeSpan.FromMilliseconds(140))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            });
        }
    }
}
