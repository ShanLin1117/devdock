using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DevDock.Core.Configuration;
using DevDock.Core.Launching;

namespace DevDock.App.Views;

/// <summary>
/// 依參數定義動態產生的表單，並即時預覽要執行的指令。
/// </summary>
internal sealed class ParamDialog : Window
{
    private readonly IReadOnlyList<ParamConfig> _parameters;
    private readonly Func<IReadOnlyDictionary<string, string>, string> _preview;
    private readonly Dictionary<string, Func<string>> _readers = new();
    private readonly TextBox _previewBox;
    private readonly TextBlock _errorText;

    public ParamDialog(string title, IReadOnlyList<ParamConfig> parameters, Func<IReadOnlyDictionary<string, string>, string> preview)
    {
        _parameters = parameters;
        _preview = preview;

        Title = title;
        Icon = (ImageSource)Application.Current.FindResource("AppIcon");
        Width = 560;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        FontFamily = new FontFamily("Microsoft JhengHei UI, Segoe UI");
        FontSize = 13;

        var root = new StackPanel { Margin = new Thickness(16) };
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        Control? firstInput = null;
        for (var i = 0; i < parameters.Count; i++)
        {
            var param = parameters[i];
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var label = new TextBlock
            {
                Text = (param.Label ?? param.Name) + (param.Required ? " *" : ""),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 12, 8),
            };
            Grid.SetRow(label, i);
            grid.Children.Add(label);

            var input = CreateInput(param);
            input.Margin = new Thickness(0, 0, 0, 8);
            Grid.SetRow(input, i);
            Grid.SetColumn(input, 1);
            grid.Children.Add(input);
            firstInput ??= input;
        }

        root.Children.Add(grid);

        root.Children.Add(new TextBlock { Text = "將執行的指令：", Margin = new Thickness(0, 8, 0, 4), Foreground = Brushes.Gray });
        _previewBox = new TextBox
        {
            IsReadOnly = true,
            TextWrapping = TextWrapping.Wrap,
            FontFamily = new FontFamily("Cascadia Mono, Consolas"),
            Background = new SolidColorBrush(Color.FromRgb(0xF3, 0xF4, 0xF6)),
            Padding = new Thickness(6),
            MinHeight = 48,
        };
        root.Children.Add(_previewBox);

        _errorText = new TextBlock { Foreground = Brushes.Firebrick, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap };
        root.Children.Add(_errorText);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        var run = new Button { Content = "執行", IsDefault = true, Padding = new Thickness(18, 4, 18, 4) };
        var cancel = new Button { Content = "取消", IsCancel = true, Padding = new Thickness(18, 4, 18, 4), Margin = new Thickness(8, 0, 0, 0) };
        run.Click += OnRun;
        buttons.Children.Add(run);
        buttons.Children.Add(cancel);
        root.Children.Add(buttons);

        Content = root;
        Loaded += (_, _) =>
        {
            UpdatePreview();
            firstInput?.Focus();
        };
    }

    public IReadOnlyDictionary<string, string> Values => _readers.ToDictionary(r => r.Key, r => r.Value());

    private Control CreateInput(ParamConfig param)
    {
        switch (param.Type.ToLowerInvariant())
        {
            case ParamTypes.Switch:
            {
                var box = new CheckBox { IsChecked = bool.TryParse(param.Default, out var b) && b, VerticalAlignment = VerticalAlignment.Center };
                box.Checked += (_, _) => UpdatePreview();
                box.Unchecked += (_, _) => UpdatePreview();
                _readers[param.Name] = () => (box.IsChecked == true).ToString().ToLowerInvariant();
                return box;
            }

            case ParamTypes.Select:
            {
                var combo = new ComboBox { ItemsSource = param.Options, Padding = new Thickness(6, 3, 6, 3) };
                combo.SelectedItem = param.Default is not null && param.Options.Contains(param.Default) ? param.Default : param.Options.FirstOrDefault();
                combo.SelectionChanged += (_, _) => UpdatePreview();
                _readers[param.Name] = () => combo.SelectedItem as string ?? "";
                return combo;
            }

            case ParamTypes.Text when param.Sensitive:
            {
                // 機密值用遮罩輸入，預覽中顯示 ***（SEC-05）
                var password = new PasswordBox { Padding = new Thickness(6, 3, 6, 3) };
                password.PasswordChanged += (_, _) => UpdatePreview();
                _readers[param.Name] = () => password.Password.Trim();
                return password;
            }

            default:
            {
                var text = new TextBox { Text = param.Default ?? "", Padding = new Thickness(6, 3, 6, 3) };
                text.TextChanged += (_, _) => UpdatePreview();
                _readers[param.Name] = () => text.Text.Trim();
                return text;
            }
        }
    }

    private void UpdatePreview()
    {
        if (_previewBox is null)
        {
            return; // 建構過程中控制項還沒準備好
        }

        try
        {
            _previewBox.Text = _preview(Values);
            _errorText.Text = "";
        }
        catch (LaunchException ex)
        {
            _previewBox.Text = "";
            _errorText.Text = ex.Message;
        }
    }

    private void OnRun(object sender, RoutedEventArgs e)
    {
        var error = LaunchPlanner.ValidateValues(_parameters, Values);
        if (error is not null)
        {
            _errorText.Text = error;
            return;
        }

        DialogResult = true;
    }
}
