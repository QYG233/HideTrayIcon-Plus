using System;
using System.Runtime.InteropServices;
using System.Windows;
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
        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr handle);

        public static ImageSource FromDrawing(DrawingImage image)
        {
            if (image == null) return null;
            System.Drawing.Bitmap bitmap = image as System.Drawing.Bitmap;
            if (bitmap == null) bitmap = new System.Drawing.Bitmap(image);
            IntPtr handle = bitmap.GetHbitmap();
            try
            {
                BitmapSource source = Imaging.CreateBitmapSourceFromHBitmap(handle, IntPtr.Zero,
                    Int32Rect.Empty, BitmapSizeOptions.FromWidthAndHeight(32, 32));
                source.Freeze();
                return source;
            }
            finally { DeleteObject(handle); }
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
            CornerRadius = new CornerRadius(4);
            BorderBrush = WpfStyles.Brush(WpfStyles.BorderColor);
            BorderThickness = new Thickness(0, 0, 0, 1);
            Padding = new Thickness(12, 8, 10, 8);
            MinHeight = 62;
            ToolTip = item.ExecutablePath;
            MouseEnter += delegate { Background = WpfStyles.Brush(WpfStyles.HoverColor); };
            MouseLeave += delegate { Background = WpfStyles.Brush(WpfStyles.CardColor); };

            Grid grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2.1, GridUnitType.Star), MinWidth = 160 });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.35, GridUnitType.Star), MinWidth = 120 });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });
            Child = grid;

            SelectBox = WpfStyles.SelectBox();
            SelectBox.VerticalAlignment = VerticalAlignment.Center;
            grid.Children.Add(SelectBox);

            WpfImage icon = new WpfImage
            {
                Source = ShellImages.FromDrawing(item.IconImage),
                Width = 28,
                Height = 28,
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            Grid.SetColumn(icon, 1);
            grid.Children.Add(icon);

            StackPanel namePanel = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            namePanel.Children.Add(new TextBlock
            {
                Text = item.DisplayName,
                Foreground = WpfStyles.Text,
                FontFamily = WpfStyles.Font,
                FontSize = 12,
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
                FontSize = 11,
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
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(12, 0, 12, 0)
            };
            Grid.SetColumn(path, 3);
            grid.Children.Add(path);

            TextBlock location = new TextBlock
            {
                Text = item.LocationText,
                Foreground = item.IsHidden ? WpfStyles.Brush(Color.FromRgb(196, 43, 28)) : WpfStyles.Muted,
                FontFamily = WpfStyles.Font,
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(location, 4);
            grid.Children.Add(location);

            StackPanel running = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            running.Children.Add(new System.Windows.Shapes.Ellipse
            {
                Width = 6,
                Height = 6,
                Fill = WpfStyles.Brush(item.IsRunning ? WpfStyles.MintColor : WpfStyles.MutedColor),
                Margin = new Thickness(0, 0, 7, 0)
            });
            running.Children.Add(new TextBlock
            {
                Text = item.IsRunning ? "运行中" : "未运行",
                Foreground = WpfStyles.Muted,
                FontFamily = WpfStyles.Font,
                FontSize = 11
            });
            Grid.SetColumn(running, 5);
            grid.Children.Add(running);

            ActionButton = WpfStyles.Button(item.IsHidden ? "恢复" : "隐藏", false);
            ActionButton.Width = 64;
            ActionButton.MinWidth = 0;
            ActionButton.Height = 30;
            ActionButton.Padding = new Thickness(4, 0, 4, 0);
            ActionButton.Margin = new Thickness(0);
            ActionButton.HorizontalAlignment = HorizontalAlignment.Right;
            ActionButton.VerticalAlignment = VerticalAlignment.Center;
            ActionButton.FontSize = 11;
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
