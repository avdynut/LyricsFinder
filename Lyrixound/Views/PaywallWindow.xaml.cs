using Lyrixound.Services;
using Lyrixound.ViewModels;
using System;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

namespace Lyrixound.Views;

public partial class PaywallWindow : Window
{
    private readonly PaywallWindowViewModel _viewModel;
    private bool _allowClose;

    public PaywallWindow(ILicenseService licenseService, ILicenseAnalytics licenseAnalytics)
    {
        InitializeComponent();
        _viewModel = new PaywallWindowViewModel(licenseService, licenseAnalytics);
        _viewModel.RequestClose += OnRequestClose;
        DataContext = _viewModel;
        Loaded += OnLoaded;
        Closing += OnClosing;
    }

    public string Source { get; set; } = "unknown";

    public string PresetName { get; set; }

    public static bool? Show(
        Window owner,
        ILicenseService licenseService,
        ILicenseAnalytics licenseAnalytics,
        string source,
        string presetName = null)
    {
        var paywall = new PaywallWindow(licenseService, licenseAnalytics)
        {
            Owner = ResolveOwner(owner),
            Source = source,
            PresetName = presetName
        };
        return paywall.ShowDialog();
    }

    public static Window ResolveOwner(Window preferred)
    {
        if (preferred != null && preferred.IsVisible)
            return preferred;

        var app = Application.Current;
        if (app == null)
            return preferred;

        var visible = app.Windows.OfType<Window>().FirstOrDefault(window => window.IsVisible && window.IsActive)
            ?? app.Windows.OfType<Window>().FirstOrDefault(window => window.IsVisible);

        if (visible != null)
            return visible;

        if (app.MainWindow is Window main)
        {
            if (!main.IsVisible)
                main.Show();
            return main;
        }

        return preferred;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            await _viewModel.OnOpenedAsync(Source, PresetName, GetOwnerWindowHandle);
        }
        catch (Exception)
        {
            // Keep the paywall usable if opening fails.
        }
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        BorderlessWindowDrag.TryDrag(this, e);
    }

    private void OnClosing(object sender, CancelEventArgs e)
    {
        if (!_viewModel.CanDismiss)
        {
            e.Cancel = true;
            return;
        }

        if (!_allowClose)
            _viewModel.NotifyDismissed();
    }

    private IntPtr GetOwnerWindowHandle()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero)
        {
            return hwnd;
        }

        if (Owner != null)
        {
            hwnd = new WindowInteropHelper(Owner).Handle;
            if (hwnd != IntPtr.Zero)
            {
                return hwnd;
            }
        }

        return Application.Current.MainWindow is Window main
            ? new WindowInteropHelper(main).Handle
            : IntPtr.Zero;
    }

    private void OnRequestClose(bool purchased)
    {
        _allowClose = true;
        DialogResult = purchased;
        Close();
    }
}
