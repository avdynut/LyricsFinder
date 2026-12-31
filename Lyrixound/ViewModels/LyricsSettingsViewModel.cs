using Lyrixound.Configuration;
using Lyrixound.Core.Paywall;
using Lyrixound.Core.Preview;
using Lyrixound.Services;
using Lyrixound.Views;
using MaterialDesignThemes.Wpf;
using Prism.Commands;
using Prism.Mvvm;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Lyrixound.ViewModels
{
    public class LyricsSettingsViewModel : BindableBase
    {
        private readonly LyricsSettings _lyricsSettings;
        private readonly Settings _settings;
        private readonly ThemeService _themeService;
        private readonly ILicenseService _licenseService;
        private readonly ILicenseAnalytics _licenseAnalytics;
        private readonly ProPreviewPolicy _preview = new();
        private bool _applyingPreset;
        private bool _pointerOverLyrics;
        private string _currentSongKey;
        private TranslationDisplayMode _previewTranslationMode = TranslationDisplayMode.Off;
        private string _previewPresetName;
        private AppearanceSnapshot _appearanceBeforeStylePreview;

        public double FontSize
        {
            get => Math.Round(_lyricsSettings.FontSize, 0);
            set
            {
                _lyricsSettings.FontSize = Math.Round(Math.Clamp(value, 7, 200), 0);
                RaisePropertyChanged();
                RaisePropertyChanged(nameof(TranslationFontSize));
                UpdateSelectedPreset();
            }
        }

        public bool IsItalic
        {
            get => _lyricsSettings.IsItalic;
            set
            {
                _lyricsSettings.IsItalic = value;
                RaisePropertyChanged();
                RaisePropertyChanged(nameof(FontStyle));
                UpdateSelectedPreset();
            }
        }

        public bool IsBold
        {
            get => _lyricsSettings.IsBold;
            set
            {
                _lyricsSettings.IsBold = value;
                RaisePropertyChanged();
                RaisePropertyChanged(nameof(FontWeight));
                UpdateSelectedPreset();
            }
        }

        public FontFamily FontFamily
        {
            get => _lyricsSettings.FontFamily;
            set
            {
                _lyricsSettings.FontFamily = value;
                RaisePropertyChanged();
                UpdateSelectedPreset();
            }
        }

        public TextAlignment TextAlignment
        {
            get => _lyricsSettings.TextAlignment;
            set
            {
                _lyricsSettings.TextAlignment = value;
                RaisePropertyChanged();
                UpdateSelectedPreset();
            }
        }

        public Color TextColor
        {
            get => _lyricsSettings.TextColor;
            set
            {
                _lyricsSettings.TextColor = value;
                RaisePropertyChanged();
                UpdateSelectedPreset();
            }
        }

        public Color ShadowColor
        {
            get => _lyricsSettings.ShadowColor;
            set
            {
                _lyricsSettings.ShadowColor = value;
                RaisePropertyChanged();
                UpdateSelectedPreset();
            }
        }

        public Color ActiveLineBackgroundColor
        {
            get => _lyricsSettings.ActiveLineBackgroundColor;
            set
            {
                _lyricsSettings.ActiveLineBackgroundColor = value;
                RaisePropertyChanged();
                UpdateSelectedPreset();
            }
        }

        public double ShadowDepth
        {
            get => Math.Round(_lyricsSettings.ShadowDepth, 0);
            set
            {
                _lyricsSettings.ShadowDepth = Math.Round(Math.Clamp(value, -20, 20), 0);
                RaisePropertyChanged();
                UpdateSelectedPreset();
            }
        }

        public double BlurRadius
        {
            get => Math.Round(_lyricsSettings.BlurRadius, 0);
            set
            {
                _lyricsSettings.BlurRadius = Math.Round(Math.Clamp(value, 0, 100), 0);
                RaisePropertyChanged();
                UpdateSelectedPreset();
            }
        }

        public double TimeOffsetSeconds
        {
            get => Math.Round(_lyricsSettings.TimeOffsetSeconds, 1);
            set
            {
                _lyricsSettings.TimeOffsetSeconds = Math.Round(Math.Clamp(value, -10, 10), 1);
                RaisePropertyChanged();
            }
        }

        public double FloatingBackgroundOpacity
        {
            get => Math.Round(_lyricsSettings.FloatingBackgroundOpacity, 1);
            set
            {
                _lyricsSettings.FloatingBackgroundOpacity = Math.Round(Math.Clamp(value, 0, 1), 1);
                RaisePropertyChanged();
                UpdateSelectedPreset();
            }
        }

        public FontStyle FontStyle => IsItalic ? FontStyles.Italic : FontStyles.Normal;
        public FontWeight FontWeight => IsBold ? FontWeights.Bold : FontWeights.Normal;
        public double TranslationFontSize => Math.Max(11, Math.Round(FontSize * 0.8, 0));

        public IReadOnlyList<TranslationDisplayOption> TranslationDisplayOptions { get; } =
        [
            new TranslationDisplayOption(TranslationDisplayMode.Off, "Off"),
            new TranslationDisplayOption(TranslationDisplayMode.Always, "Always"),
            new TranslationDisplayOption(TranslationDisplayMode.OnHover, "On hover", "Does not work with click-through"),
        ];

        public IReadOnlyList<TranslationLanguageOption> TranslationLanguages { get; }

        public TranslationDisplayMode TranslationDisplay
        {
            get
            {
                if (_licenseService.IsPro)
                    return _lyricsSettings.TranslationDisplay;
                if (IsTranslationPreviewActive)
                    return _previewTranslationMode;
                return TranslationDisplayMode.Off;
            }
            set
            {
                if (!_licenseService.IsPro && value == TranslationDisplayMode.Off && IsTranslationPreviewActive)
                {
                    EndTranslationPreview("turned_off");
                    return;
                }

                if (value != TranslationDisplayMode.Off && !_licenseService.IsPro)
                {
                    if (TryStartTranslationPreview(value))
                        return;

                    ShowPaywall(PaywallSources.Translation);
                    if (_licenseService.IsPro)
                    {
                        _lyricsSettings.TranslationDisplay = value;
                        RaiseTranslationProperties();
                        return;
                    }

                    Dispatcher.CurrentDispatcher.BeginInvoke(
                        () => RaisePropertyChanged(nameof(TranslationDisplay)),
                        DispatcherPriority.Background);
                    return;
                }

                if (_lyricsSettings.TranslationDisplay == value)
                {
                    RaisePropertyChanged();
                    return;
                }

                _lyricsSettings.TranslationDisplay = value;
                RaiseTranslationProperties();
            }
        }

        public string TranslationLanguage
        {
            get => NormalizeLanguageCode(string.IsNullOrWhiteSpace(_lyricsSettings.TranslationLanguage)
                ? LyricsSettings.DefaultTranslationLanguage()
                : _lyricsSettings.TranslationLanguage);
            set
            {
                var language = string.IsNullOrWhiteSpace(value) ? LyricsSettings.DefaultTranslationLanguage() : value;
                if (_lyricsSettings.TranslationLanguage == language)
                    return;

                _lyricsSettings.TranslationLanguage = language;
                RaisePropertyChanged();
            }
        }

        public bool ShowTranslationLayout =>
            (_licenseService.IsPro && _lyricsSettings.TranslationDisplay != TranslationDisplayMode.Off)
            || IsTranslationPreviewActive;

        public bool TranslationRevealed
        {
            get
            {
                if (IsTranslationPreviewActive)
                {
                    return _previewTranslationMode switch
                    {
                        TranslationDisplayMode.Always => true,
                        TranslationDisplayMode.OnHover => _pointerOverLyrics,
                        _ => true
                    };
                }

                if (!_licenseService.IsPro)
                    return false;

                return _lyricsSettings.TranslationDisplay switch
                {
                    TranslationDisplayMode.Always => true,
                    TranslationDisplayMode.OnHover => _pointerOverLyrics,
                    _ => false
                };
            }
        }

        public bool ShowTranslationProBadge => !_licenseService.IsPro;

        public bool CanPreviewTranslation =>
            !_licenseService.IsPro
            && !IsTranslationPreviewActive
            && _preview.CanStartTranslationPreview(_currentSongKey);

        public bool IsTranslationPreviewActive =>
            !_licenseService.IsPro
            && !string.IsNullOrEmpty(_preview.ActiveTranslationSongKey)
            && string.Equals(_preview.ActiveTranslationSongKey, _currentSongKey, StringComparison.Ordinal);

        public bool ShowTranslationPreviewHint => IsTranslationPreviewActive;

        public bool IsStylePreviewActive => !_licenseService.IsPro && _preview.StylePreviewActive;

        public string StylePreviewHint =>
            string.IsNullOrWhiteSpace(_previewPresetName)
                ? null
                : $"Previewing the {_previewPresetName} style. Unlock Pro to keep it.";

        public void SetPointerOverLyrics(bool over)
        {
            if (_pointerOverLyrics == over)
                return;

            _pointerOverLyrics = over;
            RaisePropertyChanged(nameof(TranslationRevealed));
        }

        public IReadOnlyList<LyricsStylePreset> Presets { get; } =
        [
            new LyricsStylePreset("Classic", "Segoe UI", 18, bold: true, italic: false, TextAlignment.Center, "#FF000000", "#00000000", 0, 0, "#00000000", 0.4, useThemeTextColor: true),
            new LyricsStylePreset("Glow", "Segoe UI", 18, bold: true, italic: false, TextAlignment.Center, "#FFFFFFFF", "#FF7C4DFF", 0, 16, "#418571DE", 0.4),
            new LyricsStylePreset("Soft", "Georgia", 22, bold: false, italic: true, TextAlignment.Center, "#FFFFF8E1", "#FF5D4037", 1, 6, "#FF8D6E63", 0.3, requiresPro: true),
            new LyricsStylePreset("Poster", "Impact", 32, bold: false, italic: false, TextAlignment.Center, "#FFFFFFFF", "#FF000000", 3, 0, "#8FEB2424", 0.5, requiresPro: true),
            new LyricsStylePreset("Neon", "Consolas", 20, bold: false, italic: false, TextAlignment.Left, "#FF69F0AE", "#FF00E5FF", 0, 14, "#E60A7D69", 0.5, requiresPro: true),
        ];

        public ICommand ApplyPresetCommand { get; }

        public ICommand PreviewTranslationCommand { get; }

        public ICommand UnlockProFromPreviewCommand { get; }

        public Dictionary<TextAlignment, PackIconKind> TextAlignments { get; } = new Dictionary<TextAlignment, PackIconKind>
        {
            { TextAlignment.Left, PackIconKind.FormatAlignLeft },
            { TextAlignment.Center, PackIconKind.FormatAlignCenter },
            { TextAlignment.Right, PackIconKind.FormatAlignRight },
        };

        public LyricsSettingsViewModel(
            LyricsSettings lyricsSettings,
            Settings settings,
            ThemeService themeService,
            ILicenseService licenseService,
            ILicenseAnalytics licenseAnalytics)
        {
            _lyricsSettings = lyricsSettings;
            _settings = settings;
            _themeService = themeService;
            _licenseService = licenseService;
            _licenseAnalytics = licenseAnalytics;
            _preview.FirstLyricsShown = settings.FirstLyricsShown;
            _preview.TranslationPreviewSongsUsed = settings.TranslationPreviewSongsUsed;
            ApplyPresetCommand = new DelegateCommand<LyricsStylePreset>(ApplyPreset);
            PreviewTranslationCommand = new DelegateCommand(PreviewTranslationForCurrentSong, () => CanPreviewTranslation)
                .ObservesProperty(() => CanPreviewTranslation);
            UnlockProFromPreviewCommand = new DelegateCommand(UnlockFromPreview);
            TranslationLanguages = BuildTranslationLanguages(lyricsSettings.TranslationLanguage);
            _themeService.ThemeChanged += (_, _) => OnThemeChanged();
            _licenseService.EntitlementChanged += (_, _) => OnEntitlementChanged();
            ApplyThemeToPresets();
            RefreshProBadges();
            ApplySavedPreset();
        }

        public void NotifyFirstLyricsShown()
        {
            _preview.FirstLyricsShown = true;
            if (!_settings.FirstLyricsShown)
            {
                _settings.FirstLyricsShown = true;
                _settings.Save();
            }

            RaisePreviewProperties();
        }

        public void SetCurrentSong(string artist, string title, bool hasLyrics)
        {
            var songKey = hasLyrics ? BuildSongKey(artist, title) : null;
            if (string.Equals(_currentSongKey, songKey, StringComparison.Ordinal))
                return;

            if (_preview.EndTranslationPreviewIfSongChanged(songKey))
            {
                _previewTranslationMode = TranslationDisplayMode.Off;
                _licenseAnalytics.ProPreviewEnded("translation", "song_changed");
                RaiseTranslationProperties();
            }

            _currentSongKey = songKey;
            RaisePreviewProperties();
        }

        public void EndStylePreview(string reason)
        {
            if (!_preview.StylePreviewActive)
                return;

            _preview.EndStylePreview();
            _previewPresetName = null;
            _licenseAnalytics.ProPreviewEnded("style", reason);
            if (!_licenseService.IsPro)
                RestoreAppearanceAfterStylePreview();
            RaisePreviewProperties();
        }

        private void ApplySavedPreset()
        {
            if (_lyricsSettings.PresetName == "Custom")
            {
                UpdateSelectedPreset();
                return;
            }

            var preset = Presets.FirstOrDefault(item => item.Name == _lyricsSettings.PresetName)
                ?? Presets.First(item => item.Name == "Classic");
            if (preset.RequiresPro && !_licenseService.IsPro)
            {
                ApplyPresetVisuals(Presets.First(item => item.Name == "Classic"), persistName: false);
                return;
            }

            ApplyPresetVisuals(preset, persistName: true);
        }

        private void OnEntitlementChanged()
        {
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher != null && !dispatcher.CheckAccess())
            {
                dispatcher.Invoke(OnEntitlementChanged);
                return;
            }

            RefreshProBadges();
            if (_licenseService.IsPro)
            {
                if (_preview.StylePreviewActive)
                {
                    if (!string.IsNullOrWhiteSpace(_previewPresetName))
                        _lyricsSettings.PresetName = _previewPresetName;

                    _preview.EndStylePreview();
                    _previewPresetName = null;
                    _appearanceBeforeStylePreview = null;
                    _licenseAnalytics.ProPreviewEnded("style", "purchased");
                }

                if (!string.IsNullOrEmpty(_preview.ActiveTranslationSongKey))
                {
                    if (_previewTranslationMode != TranslationDisplayMode.Off)
                        _lyricsSettings.TranslationDisplay = _previewTranslationMode;

                    _preview.EndTranslationPreview();
                    _previewTranslationMode = TranslationDisplayMode.Off;
                    _licenseAnalytics.ProPreviewEnded("translation", "purchased");
                }

                ApplySavedPreset();
            }

            RaiseTranslationProperties();
            RaisePreviewProperties();
            if (_licenseService.IsPro || _applyingPreset)
                return;

            var selected = Presets.FirstOrDefault(preset => preset.IsSelected);
            if (selected?.RequiresPro == true && !_preview.StylePreviewActive)
                ApplyPresetVisuals(Presets.First(preset => preset.Name == "Classic"), persistName: false);
        }

        private void RefreshProBadges()
        {
            foreach (var preset in Presets)
                preset.SetProUnlocked(_licenseService.IsPro);
        }

        private void OnThemeChanged()
        {
            var classicSelected = Presets.First(preset => preset.Name == "Classic").IsSelected;
            ApplyThemeToPresets();
            if (classicSelected)
                TextColor = Presets.First(preset => preset.Name == "Classic").TextColor;

            UpdateSelectedPreset();
        }

        private void ApplyThemeToPresets()
        {
            foreach (var preset in Presets)
                preset.ApplyTheme();
        }

        private void UpdateSelectedPreset()
        {
            if (_applyingPreset)
                return;

            LyricsStylePreset selected = null;
            foreach (var preset in Presets)
            {
                preset.IsSelected = preset.Matches(this);
                if (preset.IsSelected)
                    selected = preset;
            }

            if (_preview.StylePreviewActive)
                return;

            var name = selected?.Name ?? "Custom";
            if (selected?.RequiresPro == true && !_licenseService.IsPro)
                name = "Custom";

            if (_lyricsSettings.PresetName != name)
                _lyricsSettings.PresetName = name;
        }

        private static string NormalizeLanguageCode(string code)
        {
            if (string.Equals(code, "zh", StringComparison.OrdinalIgnoreCase))
                return "zh-CN";
            if (string.Equals(code, "nb", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(code, "nn", StringComparison.OrdinalIgnoreCase))
                return "no";

            return code;
        }

        private static IReadOnlyList<TranslationLanguageOption> BuildTranslationLanguages(string selectedCode)
        {
            selectedCode = NormalizeLanguageCode(selectedCode);
            var languages = TranslationLanguageOption.Common.ToList();
            if (!string.IsNullOrWhiteSpace(selectedCode) &&
                languages.All(item => !string.Equals(item.Code, selectedCode, StringComparison.OrdinalIgnoreCase)))
            {
                languages.Add(new TranslationLanguageOption(selectedCode, selectedCode.ToUpperInvariant()));
            }

            return languages
                .OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        private void ShowPaywall(string source, string presetName = null)
        {
            var owner = PaywallWindow.ResolveOwner(
                Application.Current?.Windows.OfType<Window>().FirstOrDefault(window => window.IsActive)
                ?? Application.Current?.MainWindow);
            PaywallWindow.Show(owner, _licenseService, _licenseAnalytics, source, presetName);
        }

        private void ApplyPreset(LyricsStylePreset preset)
        {
            if (preset == null)
                return;

            if (preset.RequiresPro && !_licenseService.IsPro)
            {
                if (_preview.CanPreviewStyle)
                {
                    StartStylePreview(preset);
                    return;
                }

                ShowPaywall(PaywallSources.Preset, preset.Name);
                RefreshProBadges();
                if (!_licenseService.IsPro)
                    return;
            }

            if (_preview.StylePreviewActive)
                EndStylePreview("replaced");

            ApplyPresetVisuals(preset, persistName: true);
        }

        private void StartStylePreview(LyricsStylePreset preset)
        {
            if (!_preview.StylePreviewActive)
            {
                CaptureAppearanceSnapshot();
                _licenseAnalytics.ProPreviewStarted("style");
            }

            _preview.StartStylePreview();
            _previewPresetName = preset.Name;
            ApplyPresetVisuals(preset, persistName: false);
            RaisePreviewProperties();
        }

        private void CaptureAppearanceSnapshot()
        {
            _appearanceBeforeStylePreview = new AppearanceSnapshot(
                _lyricsSettings.PresetName,
                FontFamily,
                FontSize,
                IsBold,
                IsItalic,
                TextAlignment,
                TextColor,
                ShadowColor,
                ShadowDepth,
                BlurRadius,
                ActiveLineBackgroundColor,
                FloatingBackgroundOpacity);
        }

        private void RestoreAppearanceAfterStylePreview()
        {
            var snapshot = _appearanceBeforeStylePreview;
            _appearanceBeforeStylePreview = null;
            if (snapshot == null)
            {
                ApplySavedPreset();
                return;
            }

            _applyingPreset = true;
            try
            {
                FontFamily = snapshot.FontFamily;
                FontSize = snapshot.FontSize;
                IsBold = snapshot.IsBold;
                IsItalic = snapshot.IsItalic;
                TextAlignment = snapshot.TextAlignment;
                TextColor = snapshot.TextColor;
                ShadowColor = snapshot.ShadowColor;
                ShadowDepth = snapshot.ShadowDepth;
                BlurRadius = snapshot.BlurRadius;
                ActiveLineBackgroundColor = snapshot.ActiveLineBackgroundColor;
                FloatingBackgroundOpacity = snapshot.BackgroundOpacity;
            }
            finally
            {
                _applyingPreset = false;
            }

            if (_lyricsSettings.PresetName != snapshot.PresetName)
                _lyricsSettings.PresetName = snapshot.PresetName;

            foreach (var item in Presets)
                item.IsSelected = item.Name == snapshot.PresetName;
        }

        private void ApplyPresetVisuals(LyricsStylePreset preset, bool persistName)
        {
            _applyingPreset = true;
            try
            {
                FontFamily = preset.FontFamily;
                FontSize = preset.FontSize;
                IsBold = preset.IsBold;
                IsItalic = preset.IsItalic;
                TextAlignment = preset.TextAlignment;
                TextColor = preset.TextColor;
                ShadowColor = preset.ShadowColor;
                ShadowDepth = preset.ShadowDepth;
                BlurRadius = preset.BlurRadius;
                ActiveLineBackgroundColor = preset.ActiveLineBackgroundColor;
                FloatingBackgroundOpacity = preset.BackgroundOpacity;
            }
            finally
            {
                _applyingPreset = false;
            }

            foreach (var item in Presets)
                item.IsSelected = item.Name == preset.Name;

            if (persistName && _lyricsSettings.PresetName != preset.Name)
                _lyricsSettings.PresetName = preset.Name;
        }

        private void PreviewTranslationForCurrentSong()
        {
            TryStartTranslationPreview(TranslationDisplayMode.Always);
        }

        private void EndTranslationPreview(string reason)
        {
            if (!_preview.EndTranslationPreview())
                return;

            _previewTranslationMode = TranslationDisplayMode.Off;
            _licenseAnalytics.ProPreviewEnded("translation", reason);
            RaiseTranslationProperties();
            RaisePreviewProperties();
        }

        private bool TryStartTranslationPreview(TranslationDisplayMode mode)
        {
            if (!_preview.TryStartTranslationPreview(_currentSongKey))
                return false;

            _previewTranslationMode = mode == TranslationDisplayMode.Off ? TranslationDisplayMode.Always : mode;
            _licenseAnalytics.ProPreviewStarted("translation");
            RaiseTranslationProperties();
            RaisePreviewProperties();
            return true;
        }

        public void NotifyTranslationPreviewDisplayed()
        {
            if (_licenseService.IsPro || !IsTranslationPreviewActive)
                return;

            if (!_preview.ConfirmTranslationPreviewDisplayed())
                return;

            _settings.TranslationPreviewSongsUsed = _preview.TranslationPreviewSongsUsed;
            _settings.Save();
        }

        public void NotifyTranslationPreviewFailed()
        {
            if (_licenseService.IsPro || !IsTranslationPreviewActive)
                return;

            if (_preview.TranslationPreviewCounted)
                return;

            EndTranslationPreview("failed");
        }

        private void UnlockFromPreview()
        {
            var source = IsStylePreviewActive ? PaywallSources.Preset : PaywallSources.Translation;
            ShowPaywall(source, _previewPresetName);
        }

        private void RaiseTranslationProperties()
        {
            RaisePropertyChanged(nameof(TranslationDisplay));
            RaisePropertyChanged(nameof(ShowTranslationLayout));
            RaisePropertyChanged(nameof(TranslationRevealed));
            RaisePropertyChanged(nameof(ShowTranslationProBadge));
        }

        private void RaisePreviewProperties()
        {
            RaisePropertyChanged(nameof(CanPreviewTranslation));
            RaisePropertyChanged(nameof(IsTranslationPreviewActive));
            RaisePropertyChanged(nameof(ShowTranslationPreviewHint));
            RaisePropertyChanged(nameof(IsStylePreviewActive));
            RaisePropertyChanged(nameof(StylePreviewHint));
            RaisePropertyChanged(nameof(ShowTranslationLayout));
            RaisePropertyChanged(nameof(TranslationRevealed));
        }

        private static string BuildSongKey(string artist, string title) =>
            $"{artist?.Trim()}|{title?.Trim()}".ToLowerInvariant();

        private sealed record AppearanceSnapshot(
            string PresetName,
            FontFamily FontFamily,
            double FontSize,
            bool IsBold,
            bool IsItalic,
            TextAlignment TextAlignment,
            Color TextColor,
            Color ShadowColor,
            double ShadowDepth,
            double BlurRadius,
            Color ActiveLineBackgroundColor,
            double BackgroundOpacity);
    }
}
