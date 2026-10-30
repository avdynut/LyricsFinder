using Lyrixound.Services;
using System.Windows;

namespace Lyrixound.Views;

public partial class TranslationSettingsWindow : Window
{
    public TranslationSettingsWindow(ThemeService themeService)
    {
        InitializeComponent();
        NativeWindowTheme.BindTitleBarTheme(this, themeService);
    }
}
