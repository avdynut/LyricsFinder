using LyricsProviders.DirectoriesProvider;
using Lyrixound.Configuration;
using Lyrixound.Core.Links;
using Lyrixound.Core.Paywall;
using Lyrixound.Services;
using Lyrixound.Views;
using NLog;
using Prism.Commands;
using Prism.Mvvm;
using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using Windows.ApplicationModel;
using Windows.Foundation;

namespace Lyrixound.ViewModels
{
    public class SettingsWindowViewModel : BindableBase, IDisposable
    {
        private readonly ILogger _logger = LogManager.GetCurrentClassLogger();
        private readonly DirectoriesProviderSettings _directoriesSettings;
        private readonly WindowSettings _windowSettings;
        private readonly ILicenseService _licenseService;
        private readonly ILicenseAnalytics _licenseAnalytics;
        private readonly ThemeService _themeService;
        private bool _disposed;
        private string _restoreStatusMessage;

        public SettingsWindowViewModel(
            Settings settings,
            DirectoriesProviderSettings directoriesSettings,
            WindowSettings windowSettings,
            ILicenseService licenseService,
            ILicenseAnalytics licenseAnalytics,
            ThemeService themeService)
        {
            Settings = settings;
            _directoriesSettings = directoriesSettings;
            _windowSettings = windowSettings;
            _licenseService = licenseService;
            _licenseAnalytics = licenseAnalytics;
            _themeService = themeService;

            _licenseService.EntitlementChanged += OnEntitlementChanged;

            SaveSettingsCommand = new DelegateCommand(Settings.Save);
            ClosingCommand = new DelegateCommand(OnClosing);
            InitializeCommand = new DelegateCommand(async () => await InitializeAsync());
            ChangeRunAtStartupCommand = new DelegateCommand(async () => await ChangeRunAtStartupEnabledAsync());
            UnlockProCommand = new DelegateCommand(ShowPaywall);
            RestorePurchasesCommand = new DelegateCommand(async () => await RestorePurchasesAsync());
            OpenSupportEmailCommand = new DelegateCommand(OpenSupportEmail);
            OpenWebsiteCommand = new DelegateCommand(OpenWebsite);
            OpenProPageCommand = new DelegateCommand(OpenProPage);
            RateAppCommand = new DelegateCommand(RateApp);
        }

        public Settings Settings { get; }

        public bool IsPro => _licenseService.IsPro;

        public AppTheme[] ThemeModes { get; } = [AppTheme.Auto, AppTheme.Light, AppTheme.Dark];

        public AppTheme ThemeMode
        {
            get => _themeService.ThemeMode;
            set
            {
                if (value == ThemeMode)
                    return;

                _themeService.SetThemeMode(value);
                RaisePropertyChanged();
            }
        }

        public bool IsClickThrough
        {
            get => _licenseService.IsPro && _windowSettings.IsClickThrough;
            set
            {
                if (value == IsClickThrough)
                {
                    return;
                }

                if (value && !_licenseService.IsPro)
                {
                    ShowPaywall(PaywallSources.ClickThroughSettings);
                    if (!_licenseService.IsPro)
                    {
                        RaisePropertyChanged();
                        return;
                    }
                }

                _windowSettings.IsClickThrough = value;
                if (Application.Current?.MainWindow is MainWindow main)
                {
                    main.ApplySavedClickThrough();
                }

                RaisePropertyChanged();
            }
        }

        public void RefreshClickThrough() => RaisePropertyChanged(nameof(IsClickThrough));

        public bool HideWhenPaused
        {
            get => _windowSettings.HideWhenPaused;
            set
            {
                if (value == _windowSettings.HideWhenPaused)
                    return;

                _windowSettings.HideWhenPaused = value;
                if (Application.Current?.MainWindow is MainWindow main)
                    main.ApplyHideWhenPaused();

                RaisePropertyChanged();
            }
        }

        public string ProStatusText => IsPro
            ? "Thank you for supporting Lyrixound!"
            : "You are using the free version.";

        public string SupportEmail => ProConstants.SupportEmail;

        public string RestoreStatusMessage
        {
            get => _restoreStatusMessage;
            private set => SetProperty(ref _restoreStatusMessage, value);
        }

        public bool CanSimulatePro => _licenseService is IMockLicenseService;

        public bool SimulatePro
        {
            get => _licenseService is IMockLicenseService mock && mock.SimulatePro;
            set
            {
                if (_licenseService is IMockLicenseService mock)
                {
                    mock.SimulatePro = value;
                    RaisePropertyChanged(nameof(SimulatePro));
                    RaiseProStatusChanged();
                }
            }
        }

        public double CheckInterval
        {
            get => Settings.CheckInterval.TotalSeconds;
            set
            {
                Settings.CheckInterval = TimeSpan.FromSeconds(value);
                RaisePropertyChanged();
            }
        }

        public bool RunAtStartup
        {
            get => Settings.RunAtStartup;
            set
            {
                Settings.RunAtStartup = value;
                RaisePropertyChanged();
            }
        }

        public bool AnalyticsEnabled
        {
            get => Settings.AnalyticsEnabled;
            set
            {
                Settings.AnalyticsEnabled = value;
                RaisePropertyChanged();
            }
        }

        public string LyricsDirectory
        {
            get => _directoriesSettings.LyricsDirectories.FirstOrDefault();
            set
            {
                _directoriesSettings.LyricsDirectories[0] = value;
                RaisePropertyChanged();
            }
        }

        public string FileNamePattern
        {
            get => _directoriesSettings.LyricsFileNamePattern;
            set
            {
                if (value.Contains(DirectoriesTrackInfoProvider.ArtistMask) && value.Contains(DirectoriesTrackInfoProvider.TitleMask))
                {
                    _directoriesSettings.LyricsFileNamePattern = value;
                    RaisePropertyChanged();
                }
            }
        }

        public ICommand SaveSettingsCommand { get; }
        public ICommand ClosingCommand { get; }
        public ICommand InitializeCommand { get; }
        public ICommand ChangeRunAtStartupCommand { get; }
        public ICommand UnlockProCommand { get; }
        public ICommand RestorePurchasesCommand { get; }
        public ICommand OpenSupportEmailCommand { get; }
        public ICommand OpenWebsiteCommand { get; }
        public ICommand OpenProPageCommand { get; }
        public ICommand RateAppCommand { get; }

        private void OnClosing()
        {
            Settings.Save();
            Dispose();
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _licenseService.EntitlementChanged -= OnEntitlementChanged;
        }

        private void OnEntitlementChanged(object sender, EventArgs e)
        {
            RaiseProStatusChanged();
        }

        private async Task InitializeAsync()
        {
            await RefreshLicenseAsync();
            await GetRunAtStartupEnabledAsync();
        }

        private async Task RefreshLicenseAsync()
        {
            try
            {
                await _licenseService.RefreshAsync();
                RaiseProStatusChanged();
            }
            catch (Exception ex)
            {
                _logger.Warn(ex, "Failed to refresh license status");
            }
        }

        private void ShowPaywall() => ShowPaywall(PaywallSources.Settings);

        private void ShowPaywall(string source)
        {
            var owner = PaywallWindow.ResolveOwner(
                Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive)
                ?? Application.Current.MainWindow);

            PaywallWindow.Show(owner, _licenseService, _licenseAnalytics, source);
            RaiseProStatusChanged();
        }

        private async Task RestorePurchasesAsync()
        {
            RestoreStatusMessage = null;
            try
            {
                var result = await _licenseService.RestoreAsync(PaywallSources.Restore);
                RestoreStatusMessage = result is LicenseResult.Failed or LicenseResult.StoreUnavailable
                    ? LicenseMessages.RestoreFailed
                    : LicenseMessages.For(result);
                RaiseProStatusChanged();
            }
            catch (Exception ex)
            {
                _logger.Warn(ex, "Failed to restore purchases");
                RestoreStatusMessage = LicenseMessages.RestoreFailed;
            }
        }

        private void RaiseProStatusChanged()
        {
            RaisePropertyChanged(nameof(IsPro));
            RaisePropertyChanged(nameof(ProStatusText));
            RaisePropertyChanged(nameof(ThemeMode));
            RaisePropertyChanged(nameof(IsClickThrough));
        }

        private void OpenWebsite()
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = App.WebsiteUrlFor("settings"),
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                _logger.Warn(ex, "Failed to open the Lyrixound website");
            }
        }

        private void OpenProPage()
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = ProPageUrl.For("settings", PaywallSources.Settings),
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                _logger.Warn(ex, "Failed to open the Lyrixound Pro page");
            }
        }

        private void RateApp()
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = $"ms-windows-store://review/?ProductId={ProConstants.StoreAppId}",
                    UseShellExecute = true
                });

                Settings.DontShowRatingReminder = true;
                Settings.Save();
            }
            catch (Exception ex)
            {
                _logger.Warn(ex, "Failed to open the Microsoft Store review page");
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
            catch (Exception)
            {
                // ignored
            }
        }

        private static IAsyncOperation<StartupTask> GetStartupTaskAsync() => StartupTask.GetAsync(App.AppName);

        private async Task GetRunAtStartupEnabledAsync()
        {
            try
            {
                var startupTask = await GetStartupTaskAsync();
                RunAtStartup = startupTask.State == StartupTaskState.Enabled;
            }
            catch (Exception ex)
            {
                _logger.Warn(ex, "Cannot get run at startup status");
                RunAtStartup = false;
            }
        }

        private async Task ChangeRunAtStartupEnabledAsync()
        {
            try
            {
                var startupTask = await GetStartupTaskAsync();

                if (RunAtStartup)
                {
                    await startupTask.RequestEnableAsync();
                }
                else
                {
                    startupTask.Disable();
                }
                RunAtStartup = startupTask.State == StartupTaskState.Enabled;
            }
            catch (Exception ex)
            {
                _logger.Warn(ex, $"Cannot set run at startup to {RunAtStartup}");
                RunAtStartup = false;
            }
        }
    }
}
