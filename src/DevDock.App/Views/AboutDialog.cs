using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DevDock.Core.Docs;

namespace DevDock.App.Views;

/// <summary>
/// 「關於 DevDock」：版本、這一版的更新內容，以及說明文件與完整更新紀錄的連結。
/// </summary>
internal sealed class AboutDialog : Window
{
    public AboutDialog(string version, ChangelogEntry? current, Action openChangelog, Action openHelp, Action openUserGuide)
    {
        Title = "關於 DevDock";
        Icon = (ImageSource)Application.Current.FindResource("AppIcon");
        Width = 480;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        FontFamily = (FontFamily)Application.Current.FindResource("UiFont");
        FontSize = 13;
        Background = (Brush)Application.Current.FindResource("SurfaceBrush");

        var secondary = (Brush)Application.Current.FindResource("TextSecondaryBrush");
        var root = new StackPanel { Margin = new Thickness(24, 20, 24, 16) };

        var header = new StackPanel { Orientation = Orientation.Horizontal };
        header.Children.Add(new Image { Source = (ImageSource)Application.Current.FindResource("AppIcon"), Width = 44, Height = 44 });
        var titles = new StackPanel { Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        titles.Children.Add(new TextBlock { Text = "DevDock", FontSize = 20, FontWeight = FontWeights.SemiBold });
        titles.Children.Add(new TextBlock { Text = $"版本 v{version}　·　開發工作站", Foreground = secondary });
        header.Children.Add(titles);
        root.Children.Add(header);

        root.Children.Add(new TextBlock
        {
            Text = current?.Date is { } date ? $"這一版的更新（{date}）" : "這一版的更新",
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 20, 0, 6),
        });

        var notes = new TextBox
        {
            Text = current is null ? "（找不到這個版本的更新紀錄）" : string.Join(Environment.NewLine, current.Lines),
            IsReadOnly = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            MaxHeight = 260,
            Padding = new Thickness(10, 8, 10, 8),
            BorderBrush = (Brush)Application.Current.FindResource("BorderBrush"),
            Background = (Brush)Application.Current.FindResource("SurfaceAltBrush"),
        };
        root.Children.Add(notes);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
        buttons.Children.Add(MakeButton("使用手冊", "BaseButton", () => openUserGuide()));
        buttons.Children.Add(MakeButton("完整更新紀錄", "BaseButton", () => openChangelog()));
        buttons.Children.Add(MakeButton("項目類型說明", "BaseButton", () => openHelp()));
        var close = MakeButton("關閉", "PrimaryButton", Close);
        close.IsDefault = true;
        close.IsCancel = true;
        buttons.Children.Add(close);
        root.Children.Add(buttons);

        Content = root;
    }

    private static Button MakeButton(string text, string style, Action click)
    {
        var button = new Button
        {
            Content = text,
            Style = (Style)Application.Current.FindResource(style),
            Margin = new Thickness(8, 0, 0, 0),
            MinWidth = 80,
        };
        button.Click += (_, _) => click();
        return button;
    }
}
