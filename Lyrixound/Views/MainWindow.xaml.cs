using LyricsFinder.Core;
using Lyrixound.Configuration;
using Lyrixound.Core.Lyrics;
using Lyrixound.Services;
using MaterialDesignThemes.Wpf;
using NLog;
using System;
using System.ComponentModel;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Lyrixound.Views
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TRANSPARENT = 0x00000020;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int WM_NCHITTEST = 0x0084;
        private const int HTCLIENT = 1;
        private const int HTLEFT = 10;
        private const int HTRIGHT = 11;
        private const int HTTOP = 12;
        private const int HTTOPLEFT = 13;
        private const int HTTOPRIGHT = 14;
        private const int HTBOTTOM = 15;
        private const int HTBOTTOMLEFT = 16;
        private const int HTBOTTOMRIGHT = 17;
        private const double ResizeBorderThickness = 6;
        private const int WH_MOUSE_LL = 14;
        private const int WM_LBUTTONDOWN = 0x0201;

        private static readonly Duration ShowDuration = TimeSpan.FromSeconds(0.3);
        private static readonly Duration FadeDuration = TimeSpan.FromSeconds(0.5);
        private static readonly TimeSpan IdleHideDelay = TimeSpan.FromSeconds(3);

        private static readonly Uri FreeIconUri = new Uri("pack://application:,,,/lyrics.ico");
        private static readonly Uri ProIconUri = new Uri("pack://application:,,,/lyrics-pro.ico");

        [LibraryImport("user32.dll", EntryPoint = "GetWindowLongW", SetLastError = true)]
        private static partial int GetWindowLong(IntPtr hwnd, int index);

        [LibraryImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)]
        private static partial int SetWindowLong(IntPtr hwnd, int index, int newStyle);

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);

        [LibraryImport("user32.dll", EntryPoint = "SetWindowsHookExW")]
        private static partial IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint threadId);

        [LibraryImport("user32.dll")]
        private static partial int UnhookWindowsHookEx(IntPtr hook);

        [LibraryImport("user32.dll")]
        private static partial IntPtr CallNextHookEx(IntPtr hook, int nCode, IntPtr wParam, IntPtr lParam);

        private readonly ILogger _logger = LogManager.GetCurrentClassLogger();
        private SolidColorBrush _lyricsPanelBrush;
        private readonly WindowSettings _settings;
        private readonly LyricsSettings _lyricsSettings;
        private readonly ILicenseService _licenseService;
        private readonly ILicenseAnalytics _licenseAnalytics;
        private readonly ThemeService _themeService;
        private readonly FunnelAnalytics _funnelAnalytics;
        private bool _isClickThrough;
        private bool _titleBarHovered;
        private bool _isForeground;
        private bool _focusedAtMouseDown;
        private WindowState _trackedWindowState = WindowState.Normal;
        private IntPtr _mouseHook;
        private LowLevelMouseProc _mouseProc;
        private bool _searchPanelDismissed;
        private LyricsSettingsWindow _lyricsSettingsWindow;
        private TranslationSettingsWindow _translationSettingsWindow;
        private SettingsWindow _settingsWindow;
        private readonly DispatcherTimer _idleHideTimer;
        private bool _hiddenByPlayback;
        private bool _userHidden;

        public MainWindow(
            WindowSettings settings,
            LyricsSettings lyricsSettings,
            ILicenseService licenseService,
            ILicenseAnalytics licenseAnalytics,
            ThemeService themeService,
            FunnelAnalytics funnelAnalytics)
        {
            _settings = settings;
            _lyricsSettings = lyricsSettings;
            _licenseService = licenseService;
            _licenseAnalytics = licenseAnalytics;
            _themeService = themeService;
            _funnelAnalytics = funnelAnalytics;
            InitializeComponent();

            _idleHideTimer = new DispatcherTimer { Interval = IdleHideDelay };
            _idleHideTimer.Tick += OnIdleHideTimerTick;

            _licenseService.EntitlementChanged += OnEntitlementChanged;
            _themeService.ThemeChanged += OnThemeChanged;
            Loaded += (_, _) =>
            {
                ApplyProUi();
                if (DataContext is ViewModels.MainWindowViewModel viewModel)
                {
                    viewModel.PropertyChanged += OnViewModelPropertyChanged;
                    viewModel.Track.PropertyChanged += OnTrackPropertyChanged;
                    _ = viewModel.DetectCurrentTrackAsync();
                }

                UpdateSearchPanelForContent();
                UpdateChrome();
                UpdatePlaybackVisibility();
                UpdateFirstLaunchHint();
                NotifyLyricsVisibleIfNeeded();
            };
            ContentRoot.SizeChanged += (_, e) =>
            {
                ContentRoot.Clip = new RectangleGeometry(new Rect(e.NewSize), 8, 8);
            };
        }

        private void OnEntitlementChanged(object sender, EventArgs e) => InvokeOnDispatcher(ApplyProUi);

        private void OnThemeChanged(object sender, EventArgs e)
        {
            InvokeOnDispatcher(ApplyLyricsPanelBrush);
        }

        private void InvokeOnDispatcher(Action action)
        {
            if (Dispatcher.CheckAccess())
            {
                action();
            }
            else
            {
                Dispatcher.Invoke(action);
            }
        }

        private void ApplyProUi()
        {
            ApplyProBranding();
        }

        private void ApplyProBranding()
        {
            var isPro = _licenseService.IsPro;
            var uri = isPro ? ProIconUri : FreeIconUri;
            var image = new BitmapImage(uri);

            Title = isPro ? "LyrixoundPro" : App.AppName;
            Icon = image;
            TrayIcon.IconSource = image;

            if (TrayTooltipLabel != null)
            {
                TrayTooltipLabel.Content = isPro
                    ? $"LyrixoundPro v{Assembly.GetExecutingAssembly().GetName().Version.ToString(3)}"
                    : App.AppNameWithVersion;
            }

            if (SupportAuthorMenuItem != null)
            {
                SupportAuthorMenuItem.Visibility = isPro
                    ? Visibility.Collapsed
                    : Visibility.Visible;
            }

            if (ClickThroughMenuItem != null)
            {
                ClickThroughMenuItem.Header = isPro ? "Click Through" : "Click Through (Pro)";
            }

            if (TranslationMenuItem != null)
            {
                TranslationMenuItem.Header = isPro ? "Lyrics Translation" : "Lyrics Translation (Pro)";
            }

            if (SupportAuthorMenuItem != null && !isPro)
            {
                SupportAuthorMenuItem.Header = "Get Lyrixound Pro";
            }

            ApplySavedClickThrough();
        }

        private void OnSyncedLyricsSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ScrollToCenterCurrentLine();
        }

        private void OnSyncedLyricsListSizeChanged(object sender, SizeChangedEventArgs e)
        {
            ScrollToCenterCurrentLine();
        }

        private void ScrollToCenterCurrentLine()
        {
            if (SyncedLyricsList?.SelectedItem == null)
                return;

            var selectedIndex = SyncedLyricsList.SelectedIndex;
            if (selectedIndex < 0)
                return;

            // Get the ScrollViewer from the ListBox
            var scrollViewer = FindVisualChild<ScrollViewer>(SyncedLyricsList);
            if (scrollViewer == null)
                return;

            // Get the container for the selected item
            var container = SyncedLyricsList.ItemContainerGenerator.ContainerFromIndex(selectedIndex) as ListBoxItem;
            if (container != null)
            {
                // Get the position of the item relative to the ListBox
                var transform = container.TransformToAncestor(SyncedLyricsList);
                var position = transform.Transform(new Point(0, 0));

                // Calculate offset to center the item
                var itemHeight = container.ActualHeight;
                var viewportHeight = scrollViewer.ViewportHeight;
                var currentOffset = scrollViewer.VerticalOffset;

                // Target: center of viewport
                var targetOffset = currentOffset + position.Y - (viewportHeight / 2) + (itemHeight / 2);

                scrollViewer.ScrollToVerticalOffset(Math.Max(0, targetOffset));
            }
            else
            {
                // Fallback: estimate scroll position if container not generated
                var itemCount = SyncedLyricsList.Items.Count;
                if (itemCount > 0 && scrollViewer.ExtentHeight > 0)
                {
                    var estimatedItemHeight = scrollViewer.ExtentHeight / itemCount;
                    var targetOffset = (selectedIndex * estimatedItemHeight) - (scrollViewer.ViewportHeight / 2);
                    scrollViewer.ScrollToVerticalOffset(Math.Max(0, targetOffset));
                }
            }
        }

        private static T FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
        {
            if (parent == null)
                return null;

            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T typedChild)
                {
                    return typedChild;
                }

                var result = FindVisualChild<T>(child);
                if (result != null)
                {
                    return result;
                }
            }
            return null;
        }

        protected override void OnInitialized(EventArgs e)
        {
            base.OnInitialized(e);

            RestoreWindowParameters();
            ApplyLyricsPanelBrush();
        }

        private void ApplyLyricsPanelBrush()
        {
            var color = TryFindResource("MaterialDesignPaper") is SolidColorBrush paper
                ? paper.Color
                : (Color)ColorConverter.ConvertFromString("#FFFAFAFA");
            var opacity = _lyricsPanelBrush?.Opacity ?? 1;
            _lyricsPanelBrush = new SolidColorBrush(color) { Opacity = opacity };
            if (ContentRoot != null)
            {
                ContentRoot.Background = _lyricsPanelBrush;
            }
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            ((HwndSource)PresentationSource.FromVisual(this)).AddHook(WndProc);
            _trackedWindowState = WindowState;
            _mouseProc = OnLowLevelMouse;
            InstallMouseHook();
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg != WM_NCHITTEST || IsClickThroughEngaged || WindowState != WindowState.Normal)
                return IntPtr.Zero;

            var packed = lParam.ToInt64();
            var mouse = PointFromScreen(new Point((short)packed, (short)(packed >> 16)));
            var onLeft = mouse.X <= ResizeBorderThickness;
            var onRight = mouse.X >= ActualWidth - ResizeBorderThickness;
            var onTop = mouse.Y <= ResizeBorderThickness;
            var onBottom = mouse.Y >= ActualHeight - ResizeBorderThickness;

            var hit = (onTop, onBottom, onLeft, onRight) switch
            {
                (true, _, true, _) => HTTOPLEFT,
                (true, _, _, true) => HTTOPRIGHT,
                (true, _, _, _) => HTTOP,
                (_, true, true, _) => HTBOTTOMLEFT,
                (_, true, _, true) => HTBOTTOMRIGHT,
                (_, true, _, _) => HTBOTTOM,
                (_, _, true, _) => HTLEFT,
                (_, _, _, true) => HTRIGHT,
                _ => HTCLIENT
            };

            if (hit == HTCLIENT)
                return IntPtr.Zero;

            handled = true;
            return hit;
        }

        protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
        {
            base.OnRenderSizeChanged(sizeInfo);
            _settings.WindowSize = sizeInfo.NewSize;
        }

        protected override void OnLocationChanged(EventArgs e)
        {
            base.OnLocationChanged(e);
            _settings.WindowPosition = new Point(Left, Top);
        }

        protected override void OnStateChanged(EventArgs e)
        {
            base.OnStateChanged(e);
            _trackedWindowState = WindowState;

            var iconKind = WindowState == WindowState.Maximized ? PackIconKind.WindowRestore : PackIconKind.WindowMaximize;
            MaximizeButton.Content = new PackIcon { Kind = iconKind };
            _settings.WindowState = WindowState;
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            _isForeground = true;
            _idleHideTimer.Stop();
            UpdateTaskbarButton();
            SetClickThroughEngaged(false);
            UpdateChrome();
            UpdateSearchPanelForContent();
        }

        protected override void OnDeactivated(EventArgs e)
        {
            base.OnDeactivated(e);
            _isForeground = false;
            // After the click finishes, so a minimize in this same click is not cancelled.
            Dispatcher.BeginInvoke(UpdateTaskbarButton, DispatcherPriority.ApplicationIdle);

            Lyrics.IsReadOnly = true;
            SetClickThroughEngaged(true);
            UpdateChrome();
            UpdateSearchPanelForContent();
            ScheduleIdleHide();
        }

        private void UpdateTaskbarButton()
        {
            if (_trackedWindowState == WindowState.Minimized)
                return;

            if (ShowInTaskbar != _isForeground)
                ShowInTaskbar = _isForeground;
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);

            if (IsClickThroughEngaged)
                return;

            DragMove();
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            _logger.Trace("Disposing before exit");
            _idleHideTimer.Stop();

            if (DataContext is IDisposable disposable)
            {
                disposable.Dispose();
            }

            if (_mouseHook != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_mouseHook);
                _mouseHook = IntPtr.Zero;
            }

            TrayIcon.Dispose();
            _licenseService.EntitlementChanged -= OnEntitlementChanged;
            _themeService.ThemeChanged -= OnThemeChanged;
            if (DataContext is ViewModels.MainWindowViewModel viewModel)
            {
                viewModel.PropertyChanged -= OnViewModelPropertyChanged;
                viewModel.Track.PropertyChanged -= OnTrackPropertyChanged;
            }

            _settings.Topmost = Topmost;
            _settings.Save();
            base.OnClosing(e);
        }

        private void RestoreWindowParameters()
        {
            Width = _settings.WindowSize.Width;
            Height = _settings.WindowSize.Height;
            WindowState = _settings.WindowState;
            Topmost = _settings.Topmost;

            if (_settings.WindowPosition.HasValue)
            {
                Left = _settings.WindowPosition.Value.X;
                Top = _settings.WindowPosition.Value.Y;
            }
        }

        private void InstallMouseHook()
        {
            if (_mouseHook != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_mouseHook);
                _mouseHook = IntPtr.Zero;
            }

            _mouseHook = SetWindowsHookEx(WH_MOUSE_LL, _mouseProc, IntPtr.Zero, 0);
            if (_mouseHook == IntPtr.Zero)
                _logger.Error("Failed to install tray focus hook");
        }

        private IntPtr OnLowLevelMouse(int nCode, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                if (nCode >= 0 && wParam == WM_LBUTTONDOWN)
                {
                    // Plain fields only. Touching WPF properties here is slow enough that
                    // Windows removes the hook, and later tray clicks use a stale value.
                    _focusedAtMouseDown = _isForeground && _trackedWindowState != WindowState.Minimized;
                }
            }
            catch
            {
                // An exception escaping this hook makes Windows uninstall it permanently.
            }

            return CallNextHookEx(_mouseHook, nCode, wParam, lParam);
        }

        private void OnTaskbarIconTrayLeftMouseUp(object sender, RoutedEventArgs e)
        {
            if (_trackedWindowState == WindowState.Minimized || !_focusedAtMouseDown)
                ShowAndActivate();
            else
                MinimizeWindow();
        }

        public void ActivateFromAnotherInstance() => ShowAndActivate();

        private void ShowAndActivate()
        {
            _userHidden = false;
            _hiddenByPlayback = false;
            _idleHideTimer.Stop();
            ShowInTaskbar = true;
            Show();
            if (WindowState == WindowState.Minimized)
                WindowState = WindowState.Normal;

            try
            {
                if (_isClickThrough)
                    SetClickThroughStyle(false);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Failed to clear click-through before tray activation");
            }

            Show();
            Activate();
            NotifyLyricsVisibleIfNeeded();
        }

        private void OnMinimizeButtonClick(object sender, RoutedEventArgs e)
        {
            MinimizeWindow();
        }

        private void OnMaximizeButtonClick(object sender, RoutedEventArgs e)
        {
            MaximizeWindow();
        }

        private void OnExitClick(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void OnTitleBarMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount >= 2)
            {
                MaximizeWindow();
            }
        }

        private void MinimizeWindow()
        {
            _userHidden = true;
            _hiddenByPlayback = false;
            _idleHideTimer.Stop();
            // ShowInTaskbar=false cannot stay minimized; WPF cancels it and only unfocuses the window.
            // Hide after minimizing so the taskbar button goes away with the window.
            ShowInTaskbar = true;
            WindowState = WindowState.Minimized;
            Hide();
        }

        private void MaximizeWindow()
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }

        private void OnLyricsMouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            Lyrics.IsReadOnly = false;
        }

        private bool IsClickThroughEngaged => _isClickThrough && !IsActive;

        private void SetClickThroughEngaged(bool engaged)
        {
            try
            {
                SetClickThroughStyle(_isClickThrough && engaged);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Failed to update click-through for focus");
            }
        }

        private void SetClickThroughStyle(bool enabled)
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero)
            {
                return;
            }

            var extStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
            var newStyle = enabled
                ? extStyle | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE
                : extStyle & ~WS_EX_TRANSPARENT & ~WS_EX_NOACTIVATE;

            if (newStyle != extStyle)
            {
                SetWindowLong(hwnd, GWL_EXSTYLE, newStyle);
            }
        }

        public void ApplySavedClickThrough()
        {
            ApplyClickThroughState(_licenseService.IsPro && _settings.IsClickThrough);
        }

        public void ApplyHideWhenPaused()
        {
            if (!Dispatcher.CheckAccess())
            {
                InvokeOnDispatcher(ApplyHideWhenPaused);
                return;
            }

            if (_settings.HideWhenPaused)
            {
                UpdatePlaybackVisibility();
                return;
            }

            _idleHideTimer.Stop();
            if (_hiddenByPlayback)
            {
                _hiddenByPlayback = false;
                ShowWithoutActivating();
            }
        }

        private void ApplyClickThroughState(bool enable)
        {
            try
            {
                SetClickThroughStyle(enable && !IsActive);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Failed to toggle click-through");
                _settings.IsClickThrough = _isClickThrough;
                if (ClickThroughMenuItem != null)
                {
                    ClickThroughMenuItem.IsChecked = _isClickThrough;
                }

                NotifySettingsClickThrough();
                return;
            }

            if (ClickThroughMenuItem != null)
            {
                ClickThroughMenuItem.IsChecked = enable;
            }

            NotifySettingsClickThrough();

            if (enable == _isClickThrough)
            {
                return;
            }

            _isClickThrough = enable;

            if (IsClickThroughEngaged)
            {
                Lyrics.IsReadOnly = true;
                SetSearchPanelOpen(false);
                UpdateChrome(animate: false);
            }
            else
            {
                UpdateChrome();
                UpdateSearchPanelForContent();
            }
        }

        private static void NotifySettingsClickThrough()
        {
            foreach (Window window in Application.Current.Windows)
            {
                if (window.DataContext is ViewModels.SettingsWindowViewModel viewModel)
                {
                    viewModel.RefreshClickThrough();
                }
            }
        }

        private void OnClickThroughToggle(object sender, RoutedEventArgs e)
        {
            var enable = !_isClickThrough;

            if (enable && !_licenseService.IsPro)
            {
                ClickThroughMenuItem.IsChecked = false;
                PaywallWindow.Show(this, _licenseService, _licenseAnalytics, Lyrixound.Core.Paywall.PaywallSources.ClickThroughTray);
                if (!_licenseService.IsPro)
                {
                    ApplyProUi();
                    return;
                }
            }

            _settings.IsClickThrough = enable;
            ApplyProUi();
        }

        private void OnTitleBarMouseEnter(object sender, MouseEventArgs e)
        {
            _titleBarHovered = true;
            UpdateChrome();
        }

        private void OnTitleBarMouseLeave(object sender, MouseEventArgs e)
        {
            _titleBarHovered = false;
            UpdateChrome();
        }

        private void OnLyricsChromeAreaMouseEnter(object sender, MouseEventArgs e)
        {
            Dispatcher.BeginInvoke(() => UpdateChrome(), DispatcherPriority.Input);
        }

        private void OnLyricsChromeAreaMouseLeave(object sender, MouseEventArgs e)
        {
            Dispatcher.BeginInvoke(() => UpdateChrome(), DispatcherPriority.Input);
        }

        private void UpdateChrome(bool animate = true)
        {
            if (!Dispatcher.CheckAccess())
            {
                InvokeOnDispatcher(() => UpdateChrome(animate));
                return;
            }

            var allowChrome = IsActive;
            var viewModel = DataContext as ViewModels.MainWindowViewModel;
            if (viewModel != null)
                viewModel.IsOverlayActive = allowChrome;
            SetChromeElementVisible(TitleBarButtons, allowChrome && _titleBarHovered, animate);
            var overLyricsChrome = LyricsPanel.IsMouseOver || TrackHeader.IsMouseOver;
            SetChromeElementVisible(LyricsChrome, allowChrome && overLyricsChrome, animate);
            var hasSyncedLyrics = viewModel != null && viewModel.Track.HasSyncedLyrics;
            viewModel?.LyricsSettings.SetPointerOverLyrics(LyricsPanel.IsMouseOver);
            SetChromeElementVisible(TimeOffsetBar, allowChrome && LyricsPanel.IsMouseOver && hasSyncedLyrics, animate);

            var engaged = allowChrome && IsActive;
            var scrollBars = engaged ? ScrollBarVisibility.Auto : ScrollBarVisibility.Hidden;
            Lyrics.VerticalScrollBarVisibility = scrollBars;
            ScrollViewer.SetVerticalScrollBarVisibility(SyncedLyricsList, scrollBars);
            if (ContentRoot.Background == null)
                return;

            var hasLyrics = viewModel != null
                && viewModel.Track.Lyrics?.Text?.Length > 0
                && LyricsOverlayVisibility.ShowLyricsBody(viewModel.Track.IsInstrumental, IsActive);
            var hideEmptyBackground = !engaged && hasLyrics != true;
            ContentRoot.Background.Opacity = hideEmptyBackground
                ? 0
                : engaged
                    ? 1
                    : Math.Round(Math.Clamp(_lyricsSettings.FloatingBackgroundOpacity, 0, 1), 1);
        }

        private static void SetChromeElementVisible(UIElement element, bool visible, bool animate)
        {
            element.IsHitTestVisible = visible;
            var target = visible ? 1.0 : 0.0;
            if (animate)
            {
                element.BeginAnimation(OpacityProperty, new DoubleAnimation(target, visible ? ShowDuration : FadeDuration));
            }
            else
            {
                element.BeginAnimation(OpacityProperty, null);
                element.Opacity = target;
            }
        }

        private void OnViewModelPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ViewModels.MainWindowViewModel.TrackSession))
            {
                _searchPanelDismissed = false;
            }

            if (e.PropertyName is nameof(ViewModels.MainWindowViewModel.SearchInProgress)
                or nameof(ViewModels.MainWindowViewModel.RecognizeInProgress)
                or nameof(ViewModels.MainWindowViewModel.TrackSession))
            {
                UpdateSearchPanelForContent();
                UpdateChrome();
            }

            if (e.PropertyName == nameof(ViewModels.MainWindowViewModel.PlayerState))
                UpdatePlaybackVisibility();
        }

        private void OnTrackPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ViewModels.TrackViewModel.Lyrics))
            {
                if (DataContext is ViewModels.MainWindowViewModel lyricsViewModel)
                    lyricsViewModel.RaiseOverlayVisibility();
                UpdateSearchPanelForContent();
                UpdateChrome();
                NotifyLyricsVisibleIfNeeded();
            }

            if (e.PropertyName is nameof(ViewModels.TrackViewModel.HasSyncedLyrics)
                or nameof(ViewModels.TrackViewModel.UseLineList)
                or nameof(ViewModels.TrackViewModel.IsInstrumental))
            {
                if (DataContext is ViewModels.MainWindowViewModel viewModel)
                    viewModel.RaiseOverlayVisibility();
                UpdateChrome();
            }
        }

        private void UpdatePlaybackVisibility()
        {
            if (!Dispatcher.CheckAccess())
            {
                InvokeOnDispatcher(UpdatePlaybackVisibility);
                return;
            }

            if (DataContext is not ViewModels.MainWindowViewModel viewModel)
                return;

            if (viewModel.PlayerState == PlayerState.Playing)
            {
                _idleHideTimer.Stop();
                if (_hiddenByPlayback)
                {
                    _hiddenByPlayback = false;
                    ShowWithoutActivating();
                }

                return;
            }

            if (viewModel.PlayerState is PlayerState.Paused or PlayerState.Stopped)
            {
                ScheduleIdleHide();
                return;
            }

            _idleHideTimer.Stop();
        }

        private void ScheduleIdleHide()
        {
            if (!_settings.HideWhenPaused || _userHidden || _hiddenByPlayback)
                return;

            if (DataContext is not ViewModels.MainWindowViewModel viewModel)
                return;

            if (viewModel.PlayerState is not (PlayerState.Paused or PlayerState.Stopped))
                return;

            if (IsActive)
                return;

            if (!_idleHideTimer.IsEnabled)
                _idleHideTimer.Start();
        }

        private void OnIdleHideTimerTick(object sender, EventArgs e)
        {
            _idleHideTimer.Stop();
            if (!_settings.HideWhenPaused || _userHidden || _hiddenByPlayback)
                return;

            if (DataContext is not ViewModels.MainWindowViewModel viewModel)
                return;

            if (viewModel.PlayerState is not (PlayerState.Paused or PlayerState.Stopped))
                return;

            if (IsActive)
                return;

            if (HasOwnedWindowOpen())
            {
                _idleHideTimer.Start();
                return;
            }

            _hiddenByPlayback = true;
            Hide();
        }

        private void ShowWithoutActivating()
        {
            var showActivated = ShowActivated;
            ShowActivated = false;
            try
            {
                Show();
            }
            finally
            {
                ShowActivated = showActivated;
            }

            UpdateTaskbarButton();
        }

        private bool HasOwnedWindowOpen()
        {
            foreach (Window window in OwnedWindows)
            {
                if (window.IsVisible)
                    return true;
            }

            return false;
        }

        private void UpdateSearchPanelForContent()
        {
            if (!Dispatcher.CheckAccess())
            {
                InvokeOnDispatcher(UpdateSearchPanelForContent);
                return;
            }

            UpdateFirstLaunchHint();

            if (!IsActive)
            {
                _searchPanelDismissed = false;
                SetSearchPanelOpen(false);
                return;
            }

            if (DataContext is not ViewModels.MainWindowViewModel viewModel)
            {
                return;
            }

            if (viewModel.SearchInProgress)
            {
                return;
            }

            UpdateFirstLaunchHint();

            if (viewModel.Track.Lyrics?.Text?.Length > 0)
            {
                _searchPanelDismissed = false;
                SetSearchPanelOpen(false);
                return;
            }

            if (_searchPanelDismissed)
                return;

            SetSearchPanelOpen(true);
        }

        private void OnSearchButtonClick(object sender, RoutedEventArgs e)
        {
            var open = SearchPanel.Visibility != Visibility.Visible;
            _searchPanelDismissed = !open;
            SetSearchPanelOpen(open);
            if (open)
            {
                Activate();
                Dispatcher.BeginInvoke(() => SearchTitleBox.Focus(), DispatcherPriority.Input);
            }

            if (DataContext is ViewModels.MainWindowViewModel viewModel && !(viewModel.Track.Lyrics?.Text?.Length > 0))
            {
                _ = viewModel.DetectCurrentTrackAsync();
            }
        }

        private void SetSearchPanelOpen(bool isOpen)
        {
            SearchPanel.Visibility = isOpen ? Visibility.Visible : Visibility.Collapsed;
        }

        private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (SearchPanel.Visibility == Visibility.Visible)
                return;
            if (Keyboard.Modifiers != ModifierKeys.Control)
                return;
            if (DataContext is not ViewModels.MainWindowViewModel viewModel)
                return;

            if (e.Key == Key.Left)
            {
                viewModel.MoveLyricsSource(-1);
                e.Handled = true;
            }
            else if (e.Key == Key.Right)
            {
                viewModel.MoveLyricsSource(1);
                e.Handled = true;
            }
        }

        private void OnSearchPanelKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape)
                return;

            _searchPanelDismissed = true;
            SetSearchPanelOpen(false);
            e.Handled = true;
        }

        private void OnLyricsSettingsButtonClick(object sender, RoutedEventArgs e)
        {
            if (_lyricsSettingsWindow != null)
            {
                _lyricsSettingsWindow.Activate();
                return;
            }

            if (DataContext is not ViewModels.MainWindowViewModel { LyricsSettings: var lyricsSettings })
                return;

            _lyricsSettingsWindow = new LyricsSettingsWindow(_themeService)
            {
                Owner = this,
                DataContext = lyricsSettings
            };
            lyricsSettings.PropertyChanged += OnLyricsSettingsPropertyChanged;
            _lyricsSettingsWindow.Closed += (_, _) =>
            {
                lyricsSettings.PropertyChanged -= OnLyricsSettingsPropertyChanged;
                lyricsSettings.EndStylePreview("closed");
                _lyricsSettingsWindow = null;
            };
            _lyricsSettingsWindow.Show();
        }

        private void OnTranslationSettingsButtonClick(object sender, RoutedEventArgs e)
        {
            if (_translationSettingsWindow != null)
            {
                _translationSettingsWindow.Activate();
                return;
            }

            if (DataContext is not ViewModels.MainWindowViewModel { LyricsSettings: var lyricsSettings })
                return;

            _translationSettingsWindow = new TranslationSettingsWindow(_themeService)
            {
                Owner = this,
                DataContext = lyricsSettings
            };
            _translationSettingsWindow.Closed += (_, _) => _translationSettingsWindow = null;
            _translationSettingsWindow.Show();
        }

        private void OnLyricsSettingsPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(LyricsSettings.FloatingBackgroundOpacity))
            {
                UpdateChrome(animate: false);
            }
        }

        private void OnSettingsButtonClick(object sender, RoutedEventArgs e)
        {
            if (_settingsWindow != null)
            {
                if (_settingsWindow.WindowState == WindowState.Minimized)
                    _settingsWindow.WindowState = WindowState.Normal;

                _settingsWindow.Activate();
                return;
            }

            _settingsWindow = new SettingsWindow(_themeService) { Owner = this };
            _settingsWindow.Closed += (_, _) => _settingsWindow = null;
            _settingsWindow.Show();
            ApplyProUi();
        }

        private void OnSupportAuthorClick(object sender, RoutedEventArgs e)
        {
            PaywallWindow.Show(this, _licenseService, _licenseAnalytics, Lyrixound.Core.Paywall.PaywallSources.Tray);
            ApplyProUi();
        }

        private void UpdateFirstLaunchHint()
        {
            if (FirstLaunchHint == null)
                return;

            var viewModel = DataContext as ViewModels.MainWindowViewModel;
            if (viewModel != null)
                viewModel.IsOverlayActive = IsActive;
            FirstLaunchHint.Visibility = viewModel?.ShowEmptyState == true ? Visibility.Visible : Visibility.Collapsed;
        }

        private void NotifyLyricsVisibleIfNeeded()
        {
            if (!IsVisible)
                return;

            if (DataContext is not ViewModels.MainWindowViewModel viewModel)
                return;

            if (!(viewModel.Track.Lyrics?.Text?.Length > 0))
                return;

            _funnelAnalytics.OnLyricsVisible();
            viewModel.LyricsSettings.NotifyFirstLyricsShown();
        }
    }
}
