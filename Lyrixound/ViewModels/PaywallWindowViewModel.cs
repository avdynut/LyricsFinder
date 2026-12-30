using Lyrixound.Core.Links;
using Lyrixound.Core.Paywall;
using Lyrixound.Services;
using Prism.Commands;
using Prism.Mvvm;
using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows.Input;

namespace Lyrixound.ViewModels;

public class PaywallWindowViewModel : BindableBase
{
    private readonly ILicenseService _licenseService;
    private readonly ILicenseAnalytics _licenseAnalytics;
    private bool _purchaseInProgress;
    private bool _purchaseCompleted;
    private string _statusMessage;
    private Func<IntPtr> _getOwnerWindowHandle;
    private string _source = PaywallSources.Unknown;
    private string _paywallId;
    private string _heading;
    private string _subtitle;
    private bool _showSupportHint;

    public PaywallWindowViewModel(ILicenseService licenseService, ILicenseAnalytics licenseAnalytics)
    {
        _licenseService = licenseService;
        _licenseAnalytics = licenseAnalytics;

        UnlockProCommand = new DelegateCommand(async () => await UnlockProAsync(), () => !PurchaseInProgress && !PurchaseCompleted)
            .ObservesProperty(() => PurchaseInProgress)
            .ObservesProperty(() => PurchaseCompleted);
        RestoreCommand = new DelegateCommand(async () => await RestoreAsync(), () => !PurchaseInProgress && !PurchaseCompleted)
            .ObservesProperty(() => PurchaseInProgress)
            .ObservesProperty(() => PurchaseCompleted);
        MaybeLaterCommand = new DelegateCommand(Dismiss, () => !PurchaseInProgress)
            .ObservesProperty(() => PurchaseInProgress);
        CloseCommand = new DelegateCommand(() => RequestClose?.Invoke(true), () => !PurchaseInProgress)
            .ObservesProperty(() => PurchaseInProgress);
        OpenSupportEmailCommand = new DelegateCommand(OpenSupportEmail);
        OpenProPageCommand = new DelegateCommand(OpenProPage);
    }

    public event Action<bool> RequestClose;

    public string SupportEmail => ProConstants.SupportEmail;

    public string Heading
    {
        get => _heading;
        private set => SetProperty(ref _heading, value);
    }

    public string Subtitle
    {
        get => _subtitle;
        private set => SetProperty(ref _subtitle, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public bool PurchaseInProgress
    {
        get => _purchaseInProgress;
        private set => SetProperty(ref _purchaseInProgress, value);
    }

    public bool PurchaseCompleted
    {
        get => _purchaseCompleted;
        private set => SetProperty(ref _purchaseCompleted, value);
    }

    public bool ShowSupportHint
    {
        get => _showSupportHint;
        private set => SetProperty(ref _showSupportHint, value);
    }

    public bool CanDismiss => !PurchaseInProgress;

    public ICommand UnlockProCommand { get; }

    public ICommand RestoreCommand { get; }

    public ICommand MaybeLaterCommand { get; }

    public ICommand CloseCommand { get; }

    public ICommand OpenSupportEmailCommand { get; }

    public ICommand OpenProPageCommand { get; }

    public async Task OnOpenedAsync(string source, string presetName, Func<IntPtr> getOwnerWindowHandle)
    {
        _getOwnerWindowHandle = getOwnerWindowHandle;
        _source = string.IsNullOrWhiteSpace(source) ? PaywallSources.Unknown : source;
        _paywallId = Guid.NewGuid().ToString("N");
        var copy = PaywallCopy.For(_source, presetName);
        Heading = copy.Heading;
        Subtitle = copy.Subtitle;
        PurchaseCompleted = false;
        ShowSupportHint = false;
        StatusMessage = null;

        try
        {
            await _licenseService.RefreshAsync();
            if (_licenseService.IsPro)
            {
                PurchaseCompleted = true;
                StatusMessage = LicenseMessages.AlreadyOwned;
                RequestClose?.Invoke(true);
                return;
            }
        }
        catch (Exception)
        {
            // Keep the paywall usable if the Store check fails.
        }

        _licenseAnalytics.PaywallShown(_source, _paywallId);
    }

    public void NotifyDismissed()
    {
        if (!PurchaseCompleted && !string.IsNullOrEmpty(_paywallId))
            _licenseAnalytics.PaywallDismissed(_source, _paywallId);
    }

    private void Dismiss()
    {
        if (PurchaseInProgress)
            return;

        NotifyDismissed();
        RequestClose?.Invoke(false);
    }

    private async Task UnlockProAsync()
    {
        PurchaseInProgress = true;
        RaisePropertyChanged(nameof(CanDismiss));
        StatusMessage = null;
        ShowSupportHint = false;

        try
        {
            var hwnd = _getOwnerWindowHandle?.Invoke() ?? IntPtr.Zero;
            var result = await _licenseService.PurchaseAsync(hwnd, _source, _paywallId);
            ApplyResult(result);
        }
        catch (Exception)
        {
            StatusMessage = LicenseMessages.PurchaseFailed;
            ShowSupportHint = true;
        }
        finally
        {
            PurchaseInProgress = false;
            RaisePropertyChanged(nameof(CanDismiss));
        }
    }

    private async Task RestoreAsync()
    {
        PurchaseInProgress = true;
        RaisePropertyChanged(nameof(CanDismiss));
        StatusMessage = null;
        ShowSupportHint = false;

        try
        {
            var result = await _licenseService.RestoreAsync(PaywallSources.Restore, _paywallId);
            if (result == LicenseResult.Failed)
            {
                StatusMessage = LicenseMessages.RestoreFailed;
                ShowSupportHint = true;
                return;
            }

            ApplyResult(result);
        }
        catch (Exception)
        {
            StatusMessage = LicenseMessages.RestoreFailed;
            ShowSupportHint = true;
        }
        finally
        {
            PurchaseInProgress = false;
            RaisePropertyChanged(nameof(CanDismiss));
        }
    }

    private void ApplyResult(LicenseResult result)
    {
        StatusMessage = LicenseMessages.For(result);
        ShowSupportHint = result is LicenseResult.Failed
            or LicenseResult.LicenseUnverified
            or LicenseResult.LicenseMismatch
            or LicenseResult.NotFound
            or LicenseResult.StoreUnavailable;

        if (result is LicenseResult.Success or LicenseResult.AlreadyOwned or LicenseResult.Restored)
        {
            PurchaseCompleted = _licenseService.IsPro;
            if (!PurchaseCompleted)
            {
                StatusMessage = LicenseMessages.LicenseUnverified;
                ShowSupportHint = true;
            }
        }
    }

    private void OpenProPage()
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = ProPageUrl.For("paywall", _source),
                UseShellExecute = true
            });
        }
        catch
        {
            // ignored
        }
    }

    private static void OpenSupportEmail()
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = $"mailto:{ProConstants.SupportEmail}",
                UseShellExecute = true
            });
        }
        catch
        {
            // ignored
        }
    }
}
