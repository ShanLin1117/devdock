using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using DevDock.App.ViewModels;

namespace DevDock.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly Action<IReadOnlyList<string>> _onDrop;

    public MainWindow(MainViewModel viewModel, Action<IReadOnlyList<string>> onDrop)
    {
        _viewModel = viewModel;
        _onDrop = onDrop;
        DataContext = viewModel;
        InitializeComponent();

        InputBindings.Add(new KeyBinding(new RelayCommand(FocusSearch), Key.F, ModifierKeys.Control));
        InputBindings.Add(new KeyBinding(viewModel.AddItemCommand, Key.N, ModifierKeys.Control));

        DragEnter += OnDragEnter;
        DragOver += OnDragOver;
        DragLeave += (_, _) => DropOverlay.Visibility = Visibility.Collapsed;
        Drop += OnDrop;
    }

    /// <summary>true 時代表真的要結束程式，關閉視窗不再改成隱藏。</summary>
    public bool AllowClose { get; set; }

    public void FocusSearch()
    {
        SearchBox.Focus();
        SearchBox.SelectAll();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        // 按右上角關閉時只隱藏，縮回系統匣
        if (!AllowClose)
        {
            e.Cancel = true;
            Hide();
        }

        base.OnClosing(e);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            if (!string.IsNullOrEmpty(_viewModel.SearchText))
            {
                _viewModel.SearchText = "";
            }
            else
            {
                Hide();
            }

            e.Handled = true;
            return;
        }

        base.OnPreviewKeyDown(e);
    }

    private void OnSearchKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            _viewModel.LaunchFirstCommand.Execute(null);
            e.Handled = true;
        }
    }

    // ── 拖放新增 ───────────────────────────────────────────

    private static bool HasFiles(DragEventArgs e) => e.Data.GetDataPresent(DataFormats.FileDrop);

    private void OnDragEnter(object sender, DragEventArgs e)
    {
        if (HasFiles(e))
        {
            DropOverlay.Visibility = Visibility.Visible;
        }
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = HasFiles(e) ? DragDropEffects.Link : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        DropOverlay.Visibility = Visibility.Collapsed;
        if (e.Data.GetData(DataFormats.FileDrop) is string[] paths && paths.Length > 0)
        {
            // 等拖放動作結束再開表單，避免來源程式（檔案總管）一直卡在拖曳狀態
            Dispatcher.BeginInvoke(() => _onDrop(paths));
        }
    }
}
