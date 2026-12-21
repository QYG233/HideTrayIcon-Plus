using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DrawingImage = System.Drawing.Image;
using WpfImage = System.Windows.Controls.Image;

namespace HideTrayIconPlus
{
    internal static class ShellImages
    {
        private static readonly ConditionalWeakTable<DrawingImage, BitmapSource> Cache = new ConditionalWeakTable<DrawingImage, BitmapSource>();

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr handle);

        public static ImageSource FromDrawing(DrawingImage image)
        {
            return image == null ? null : Cache.GetValue(image, Create);
        }

        private static BitmapSource Create(DrawingImage image)
        {
            System.Drawing.Bitmap bitmap = image as System.Drawing.Bitmap;
            bool ownsBitmap = false;
            if (bitmap == null)
            {
                bitmap = new System.Drawing.Bitmap(image);
                ownsBitmap = true;
            }
            IntPtr handle = bitmap.GetHbitmap();
            try
            {
                BitmapSource source = Imaging.CreateBitmapSourceFromHBitmap(handle, IntPtr.Zero,
                    Int32Rect.Empty, BitmapSizeOptions.FromWidthAndHeight(32, 32));
                source.Freeze();
                return source;
            }
            finally
            {
                DeleteObject(handle);
                if (ownsBitmap) bitmap.Dispose();
            }
        }
    }

    internal sealed class TrayRow : Border
    {
        public TrayItem Item { get; private set; }
        public CheckBox SelectBox { get; private set; }
        public Button ActionButton { get; private set; }

        public TrayRow(TrayItem item)
        {
            Item = item;
            Background = WpfStyles.Brush(WpfStyles.CardColor);
            CornerRadius = new CornerRadius(6);
            BorderBrush = WpfStyles.Brush(WpfStyles.BorderColor);
            BorderThickness = new Thickness(1);
            Padding = new Thickness(12, 8, 10, 8);
            Margin = new Thickness(0, 0, 0, 8);
            MinHeight = 68;
            ToolTip = item.DisplayName + "\n" + item.ExecutablePath + "\n" + item.ActivityText;
            AutomationProperties.SetName(this, item.DisplayName + "，" + item.LocationText + "，" + item.ActivityText);
            MouseEnter += delegate { Background = WpfStyles.Brush(WpfStyles.HoverColor); };
            MouseLeave += delegate { Background = WpfStyles.Brush(WpfStyles.CardColor); };

            Grid grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(42) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2.2, GridUnitType.Star), MinWidth = 150 });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.3, GridUnitType.Star), MinWidth = 110 });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(104) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(126) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(82) });
            Child = grid;

            SelectBox = WpfStyles.SelectBox();
            SelectBox.VerticalAlignment = VerticalAlignment.Center;
            SelectBox.IsEnabled = item.IsLocated || item.IsHidden;
            AutomationProperties.SetName(SelectBox, "选择 " + item.DisplayName);
            grid.Children.Add(SelectBox);

            Grid iconHost = new Grid { Width = 32, Height = 32, VerticalAlignment = VerticalAlignment.Center };
            ImageSource source = ShellImages.FromDrawing(item.IconImage);
            if (source != null)
            {
                iconHost.Children.Add(new WpfImage { Source = source, Width = 32, Height = 32, Stretch = Stretch.Uniform });
            }
            else
            {
                Border placeholder = new Border
                {
                    Background = WpfStyles.Brush(WpfStyles.HoverColor),
                    CornerRadius = new CornerRadius(6),
                    Child = new TextBlock
                    {
                        Text = "\uE73E",
                        FontFamily = WpfStyles.IconFont,
                        FontSize = 16,
                        Foreground = WpfStyles.Muted,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                };
                iconHost.Children.Add(placeholder);
            }
            Grid.SetColumn(iconHost, 1);
            grid.Children.Add(iconHost);

            StackPanel namePanel = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            namePanel.Children.Add(new TextBlock
            {
                Text = item.DisplayName,
                Foreground = WpfStyles.Text,
                FontFamily = WpfStyles.Font,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            string subtitle = FirstLine(item.ToolTip);
            if (string.IsNullOrWhiteSpace(subtitle) || subtitle == item.DisplayName) subtitle = item.FileName;
            namePanel.Children.Add(new TextBlock
            {
                Text = subtitle,
                Foreground = WpfStyles.Muted,
                FontFamily = WpfStyles.Font,
                FontSize = 12,
                Margin = new Thickness(0, 3, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            Grid.SetColumn(namePanel, 2);
            grid.Children.Add(namePanel);

            TextBlock path = new TextBlock
            {
                Text = item.FileName,
                Foreground = WpfStyles.Muted,
                FontFamily = new FontFamily("Consolas, Segoe UI"),
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(12, 0, 12, 0)
            };
            Grid.SetColumn(path, 3);
            grid.Children.Add(path);

            TextBlock location = new TextBlock
            {
                Text = item.LocationText,
                Foreground = item.IsHidden ? WpfStyles.Accent : !item.IsLocated ? WpfStyles.Brush(WpfStyles.WarningColor) : WpfStyles.Muted,
                FontFamily = WpfStyles.Font,
                FontSize = 12,
                FontWeight = item.IsHidden ? FontWeights.SemiBold : FontWeights.Normal,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(location, 4);
            grid.Children.Add(location);

            StackPanel running = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            Color statusColor = item.IsLocated ? WpfStyles.MintColor : item.IsRunning ? WpfStyles.WarningColor : WpfStyles.MutedColor;
            running.Children.Add(new System.Windows.Shapes.Ellipse
            {
                Width = 7,
                Height = 7,
                Fill = WpfStyles.Brush(statusColor),
                Margin = new Thickness(0, 0, 7, 0)
            });
            running.Children.Add(new TextBlock
            {
                Text = item.ActivityText,
                Foreground = WpfStyles.Muted,
                FontFamily = WpfStyles.Font,
                FontSize = 12
            });
            Grid.SetColumn(running, 5);
            grid.Children.Add(running);

            string actionText = item.IsHidden ? "恢复" : item.IsLocated ? "隐藏" : "待定位";
            ActionButton = WpfStyles.Button(actionText, false);
            ActionButton.Width = 72;
            ActionButton.MinWidth = 0;
            ActionButton.Height = 32;
            ActionButton.Padding = new Thickness(4, 0, 4, 0);
            ActionButton.Margin = new Thickness(0);
            ActionButton.HorizontalAlignment = HorizontalAlignment.Right;
            ActionButton.VerticalAlignment = VerticalAlignment.Center;
            ActionButton.FontSize = 12;
            ActionButton.IsEnabled = item.IsLocated || item.IsHidden;
            AutomationProperties.SetName(ActionButton, actionText + " " + item.DisplayName);
            Grid.SetColumn(ActionButton, 6);
            grid.Children.Add(ActionButton);
        }

        private static string FirstLine(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;
            return value.Split('\r', '\n')[0].Trim();
        }
    }
}
