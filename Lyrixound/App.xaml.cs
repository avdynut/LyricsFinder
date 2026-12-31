using LyricsFinder.Core.LyricTypes;
using LyricsProviders;
using LyricsProviders.BetterLyrics;
using LyricsProviders.DirectoriesProvider;
using LyricsProviders.KuGou;
using LyricsProviders.Limusic;
using LyricsProviders.LrcLib;
using LyricsProviders.LrcRed;
using LyricsProviders.LyricsOvh;
using LyricsProviders.MusixMatch;
using LyricsProviders.YouTubeCaptions;
using Lyrixound.Configuration;
using Lyrixound.Core.Rating;
using Lyrixound.Services;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using NLog;
using Nucs.JsonSettings;
using Nucs.JsonSettings.Autosave;
using Prism.Ioc;
using Prism.Ninject;
using SmtcWatcher;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace Lyrixound
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : PrismApplication
    {
        public const string WebsiteHomeUrl = "https://lyrixound.app/";

        public static string WebsiteUrlFor(string placement)
        {
            return WebsiteHomeUrl
                + "?utm_source=lyrixound&utm_medium=app&utm_campaign=in_app&utm_content="
                + Uri.EscapeDataString(placement);
        }

        public static string JumpListWebsiteUrl { get; } = WebsiteUrlFor("jumplist");

        private readonly ILogger _logger = LogManager.GetCurrentClassLogger();
        private readonly string _dataFolder;
        private readonly Mutex _instanceMutex;
        private readonly EventWaitHandle _activateEvent;
        private readonly bool _ownsInstance;
        private volatile bool _shuttingDown;

        private static readonly AssemblyName _assemblyName = Assembly.GetExecutingAssembly().GetName();
        public static string AppName { get; } = _assemblyName.Name;
        public static string AppNameWithVersion { get; } = $"{AppName} v{_assemblyName.Version.ToString(3)}";

        public App()
        {
            AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
            TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

#if PORTABLE
            _dataFolder = AppDomain.CurrentDomain.BaseDirectory;
#else
            _dataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppName);
            Directory.CreateDirectory(_dataFolder);
#endif
            _logger.Info($"Start {AppNameWithVersion}. Data folder={_dataFolder}");
            LyricsProviders.MusixMatch.MusixmatchAPI.SetCacheDirectory(_dataFolder);

            _activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, $@"Local\{AppName}.Activate");
            _instanceMutex = new Mutex(false, $@"Local\{AppName}");
            try
            {
                _ownsInstance = _instanceMutex.WaitOne(0);
            }
            catch (AbandonedMutexException)
            {
                _ownsInstance = true;
            }
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            if (!_ownsInstance)
            {
                _logger.Info("Another instance is already running");
                _activateEvent.Set();
                Shutdown();
                return;
            }

            var activationThread = new Thread(WaitForActivation)
            {
                IsBackground = true,
                Name = "Lyrixound activation"
            };
            activationThread.Start();
            base.OnStartup(e);
        }

        protected override void OnExit(ExitEventArgs e)
        {
            _shuttingDown = true;
            if (_ownsInstance)
            {
                _activateEvent.Set();
                _activateEvent.Dispose();
                _instanceMutex.ReleaseMutex();
            }
            else
            {
                _activateEvent.Dispose();
            }

            _instanceMutex.Dispose();
            base.OnExit(e);
        }

        private void WaitForActivation()
        {
            try
            {
                while (_activateEvent.WaitOne())
                {
                    if (_shuttingDown)
                        return;

                    Dispatcher.BeginInvoke(ActivateRunningInstance);
                }
            }
            catch (ObjectDisposedException)
            {
            }
        }

        private void ActivateRunningInstance()
        {
            if (MainWindow is Views.MainWindow main)
                main.ActivateFromAnotherInstance();
        }

        protected override void RegisterTypes(IContainerRegistry containerRegistry)
        {
            JsonSettings.SerializationSettings.Converters.Add(new StringEnumConverter());
            JsonSettings.SerializationSettings.MissingMemberHandling = MissingMemberHandling.Ignore;

            var settings = LoadSettings<Settings>("app.json");
            var directoriesSettings = LoadSettings<DirectoriesProviderSettings>("directories_provider.json");
            if (directoriesSettings.LyricsDirectories.Count == 0)
            {
                var lyricsFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "lyrics");
                directoriesSettings.LyricsDirectories.Add(lyricsFolder);
                directoriesSettings.Save();
            }

            containerRegistry
                .RegisterInstance(settings)
                .RegisterInstance(directoriesSettings)
                .RegisterInstance(LoadSettings<LyricsSettings>("lyrics.json"))
                .RegisterInstance(LoadSettings<WindowSettings>("window.json"))
                .RegisterSingleton<GaMeasurementClient>()
                .RegisterSingleton<FunnelAnalytics>()
                .RegisterSingleton<NLogLicenseAnalytics>()
                .RegisterSingleton<ILicenseAnalytics, GaLicenseAnalytics>();

#if DEBUG
            containerRegistry.RegisterSingleton<ILicenseService, MockLicenseService>();
#elif PORTABLE
            containerRegistry.RegisterSingleton<ILicenseService, FreeLicenseService>();
#else
            containerRegistry.RegisterSingleton<ILicenseService, StoreLicenseService>();
#endif

            containerRegistry.RegisterSingleton<ThemeService>();
            containerRegistry.RegisterSingleton<ILineTranslator, GoogleLineTranslator>();
            containerRegistry.RegisterSingleton<ILyricTranslationService, LyricTranslationService>();

            containerRegistry
                .Register<ITrackInfoProvider, DirectoriesTrackInfoProvider>(DirectoriesTrackInfoProvider.Name)
                .Register<ITrackInfoProvider, LrcLibTrackInfoProvider>(LrcLibTrackInfoProvider.Name)
                .Register<ITrackInfoProvider, LrcRedTrackInfoProvider>(LrcRedTrackInfoProvider.Name)
                .Register<ITrackInfoProvider, BetterLyricsTrackInfoProvider>(BetterLyricsTrackInfoProvider.Name)
                .Register<ITrackInfoProvider, KuGouTrackInfoProvider>(KuGouTrackInfoProvider.Name)
                .Register<ITrackInfoProvider, MusixmatchTrackInfoProvider>(MusixmatchTrackInfoProvider.Name)
                .Register<ITrackInfoProvider, LyricsOvhTrackInfoProvider>(LyricsOvhTrackInfoProvider.Name)
                .Register<ITrackInfoProvider, LimusicTrackInfoProvider>(LimusicTrackInfoProvider.Name)
                .Register<ITrackInfoProvider, YouTubeCaptionsTrackInfoProvider>(YouTubeCaptionsTrackInfoProvider.Name);

            var providersByName = new Dictionary<string, ITrackInfoProvider>();
            foreach (var provider in settings.LyricsProviders)
            {
                if (containerRegistry.IsRegistered<ITrackInfoProvider>(provider.Name))
                    providersByName[provider.Name] = Container.Resolve<ITrackInfoProvider>(provider.Name);
            }

            containerRegistry
                .RegisterInstance(new CyclicalSmtcWatcher(settings.CheckInterval))
                .RegisterInstance(new MultiTrackInfoProvider(() => ActiveProviders(settings, providersByName)));
        }

        protected override Window CreateShell()
        {
            var mainWindow = Container.Resolve<Views.MainWindow>();

            var settings = Container.Resolve<Settings>();
            var licenseService = Container.Resolve<ILicenseService>();
            licenseService.StartWatching();
            _ = RefreshLicenseAtStartupAsync(licenseService);
            Container.Resolve<FunnelAnalytics>().TrackStartup();
            ShowRatingReminderIfNeeded(settings, mainWindow);

            return mainWindow;
        }

        private async Task RefreshLicenseAtStartupAsync(ILicenseService licenseService)
        {
            try
            {
                await licenseService.RefreshAsync();
            }
            catch (Exception ex)
            {
                _logger.Warn(ex, "Failed to refresh license at startup");
            }
        }

        private void ShowRatingReminderIfNeeded(Settings settings, Window owner)
        {
            settings.LaunchCount++;
            settings.Save();

            if (!RatingPromptPolicy.ShouldShow(
                    settings.DontShowRatingReminder,
                    settings.LaunchCount,
                    settings.LyricsShownDates))
            {
                return;
            }

            owner.Loaded += (s, e) =>
            {
                var ratingWindow = new Views.RatingReminderWindow(
                    settings,
                    Container.Resolve<ILicenseService>(),
                    Container.Resolve<ILicenseAnalytics>())
                {
                    Owner = owner
                };
                ratingWindow.ShowDialog();
            };
        }

        private T LoadSettings<T>(string filename) where T : JsonSettings
        {
            var filePath = Path.Combine(_dataFolder, "settings", filename);
            try
            {
                return JsonSettings.Load<T>(filePath).EnableAutosave();
            }
            catch (Exception ex)
            {
                _logger.Error(ex, $"Failed to load settings from {filename}, resetting to defaults");

                if (File.Exists(filePath))
                {
                    var backupPath = filePath + ".bak";
                    try { File.Copy(filePath, backupPath, overwrite: true); } catch { }
                    File.Delete(filePath);
                }

                return JsonSettings.Load<T>(filePath).EnableAutosave();
            }
        }

        private static List<ITrackInfoProvider> ActiveProviders(
            Settings settings,
            Dictionary<string, ITrackInfoProvider> providersByName)
        {
            var active = new List<ITrackInfoProvider>();
            foreach (var provider in settings.LyricsProviders.ToArray())
            {
                if (provider.IsEnabled && providersByName.TryGetValue(provider.Name, out var implementation))
                    active.Add(implementation);
            }

            return active;
        }

        private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            _logger.Fatal(e.Exception, "Unhandled dispatcher error");
            e.Handled = true;
        }

        private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            var exception = e.ExceptionObject as Exception;
            _logger.Fatal(exception, "Unhandled domain error. Terminating={isTerminating}", e.IsTerminating);
        }

        private void OnUnobservedTaskException(object sender, UnobservedTaskExceptionEventArgs e)
        {
            _logger.Error(e.Exception, "Unobserved task error");
            e.SetObserved();
        }
    }
}
