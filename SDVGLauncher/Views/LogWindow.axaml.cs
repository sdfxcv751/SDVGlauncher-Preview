using System;
using System.Collections.Specialized;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using SDVGLauncher.ViewModels;

namespace SDVGLauncher.Views;

public partial class LogWindow : Window
{
    private MainViewModel? _vm;

    public LogWindow()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        Closed += (_, _) =>
        {
            if (_vm is not null) _vm.LogLines.CollectionChanged -= OnLinesChanged;
        };
    }

    private void OnDataContextChanged(object? sender, EventArgs e)
    {
        if (_vm is not null) _vm.LogLines.CollectionChanged -= OnLinesChanged;
        _vm = DataContext as MainViewModel;
        if (_vm is not null) _vm.LogLines.CollectionChanged += OnLinesChanged;
    }

    private void OnLinesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (_vm is null || _vm.LogLines.Count == 0) return;
        var last = _vm.LogLines.LastOrDefault();
        if (last is not null) LogList.ScrollIntoView(last);
    }

    private async void Copy_Click(object? sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        try
        {
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard is not null)
                await clipboard.SetValueAsync(DataFormat.Text, string.Join(Environment.NewLine, _vm.LogLines));
        }
        catch { }
    }

    private void Close_Click(object? sender, RoutedEventArgs e) => Close();
}
