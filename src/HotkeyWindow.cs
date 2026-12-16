using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using WinForms = System.Windows.Forms;

namespace HideTrayIconPlus
{
    public sealed class HotkeyWindow : Window
    {
        private readonly CheckBox ctrl;
        private readonly CheckBox alt;
        private readonly CheckBox shift;
        private readonly CheckBox win;
        private readonly ComboBox keyBox;
        private readonly TextBlock errorText;

        public int SelectedModifiers { get; private set; }
        public int SelectedKey { get; private set; }

        public HotkeyWindow(int modifiers, int key)
        {
            SelectedModifiers = modifiers;
            SelectedKey = key;
            Title = "更改全局唤回热键";
            Width = 470;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = WpfStyles.Brush(WpfStyles.ContentColor);
            Foreground = WpfStyles.Text;
            FontFamily = WpfStyles.Font;
            FontSize = 12;

            Grid root = new Grid { Margin = new Thickness(24, 20, 24, 22) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Content = root;

            root.Children.Add(new TextBlock
            {
                Text = "选择一个新的组合键",
                FontSize = 20,
                FontWeight = FontWeights.SemiBold,
                Foreground = WpfStyles.Text,
                Margin = new Thickness(0, 0, 0, 8)
            });
            TextBlock description = new TextBlock
            {
                Text = "至少选择一个修饰键。建议使用不与其他应用冲突的组合。",
                Foreground = WpfStyles.Muted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 20)
            };
            Grid.SetRow(description, 1);
            root.Children.Add(description);

            StackPanel modifiersPanel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 20) };
            Grid.SetRow(modifiersPanel, 2);
            root.Children.Add(modifiersPanel);
            ctrl = AddModifier(modifiersPanel, "Ctrl", (modifiers & NativeMethods.MOD_CONTROL) != 0);
            alt = AddModifier(modifiersPanel, "Alt", (modifiers & NativeMethods.MOD_ALT) != 0);
            shift = AddModifier(modifiersPanel, "Shift", (modifiers & NativeMethods.MOD_SHIFT) != 0);
            win = AddModifier(modifiersPanel, "Win", (modifiers & NativeMethods.MOD_WIN) != 0, true);

            Grid keyRow = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            keyRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            keyRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            keyRow.Children.Add(new TextBlock { Text = "字母键", Foreground = WpfStyles.Text, VerticalAlignment = VerticalAlignment.Center });
            keyBox = new ComboBox { Width = 100, Height = 32, FontFamily = WpfStyles.Font, FontSize = 12, VerticalContentAlignment = VerticalAlignment.Center };
            for (char c = 'A'; c <= 'Z'; c++) keyBox.Items.Add(c.ToString());
            string selected = ((WinForms.Keys)key).ToString().ToUpperInvariant();
            if (selected.Length == 1 && selected[0] >= 'A' && selected[0] <= 'Z') keyBox.SelectedItem = selected;
            if (keyBox.SelectedIndex < 0) keyBox.SelectedItem = "H";
            Grid.SetColumn(keyBox, 1);
            keyRow.Children.Add(keyBox);
            Grid.SetRow(keyRow, 3);
            root.Children.Add(keyRow);

            errorText = new TextBlock { Foreground = WpfStyles.Brush(System.Windows.Media.Color.FromRgb(196, 43, 28)), MinHeight = 20, Margin = new Thickness(0, 2, 0, 8) };
            Grid.SetRow(errorText, 4);
            root.Children.Add(errorText);

            StackPanel buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            Button cancel = WpfStyles.Button("取消", false, 88);
            cancel.IsCancel = true;
            cancel.Click += delegate { DialogResult = false; };
            Button save = WpfStyles.Button("保存", true, 88);
            save.IsDefault = true;
            save.Margin = new Thickness(0);
            save.Click += delegate { Save(); };
            buttons.Children.Add(cancel);
            buttons.Children.Add(save);
            Grid.SetRow(buttons, 5);
            root.Children.Add(buttons);
        }

        private static CheckBox AddModifier(StackPanel parent, string text, bool isChecked, bool last = false)
        {
            CheckBox box = WpfStyles.SelectBox();
            box.IsChecked = isChecked;
            StackPanel item = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, last ? 0 : 28, 0), Cursor = Cursors.Hand };
            item.Children.Add(box);
            TextBlock label = new TextBlock { Text = text, Foreground = WpfStyles.Text, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(7, 0, 0, 0), Cursor = Cursors.Hand };
            label.MouseLeftButtonUp += delegate { box.IsChecked = box.IsChecked != true; };
            item.Children.Add(label);
            parent.Children.Add(item);
            return box;
        }

        private void Save()
        {
            int modifiers = 0;
            if (ctrl.IsChecked == true) modifiers |= NativeMethods.MOD_CONTROL;
            if (alt.IsChecked == true) modifiers |= NativeMethods.MOD_ALT;
            if (shift.IsChecked == true) modifiers |= NativeMethods.MOD_SHIFT;
            if (win.IsChecked == true) modifiers |= NativeMethods.MOD_WIN;
            if (modifiers == 0)
            {
                errorText.Text = "请至少选择 Ctrl、Alt、Shift 或 Win 中的一个。";
                return;
            }
            SelectedModifiers = modifiers;
            SelectedKey = (int)(WinForms.Keys)Enum.Parse(typeof(WinForms.Keys), keyBox.SelectedItem.ToString());
            DialogResult = true;
        }
    }
}
