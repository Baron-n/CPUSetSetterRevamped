using Microsoft.Win32;
using System.Windows;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;


namespace CPUSetSetter.Themes
{
    public static class AppTheme
    {
        // WPF-UI dictionaries occupy indices 0 (ThemesDictionary) and 1 (ControlsDictionary).
        // Our own color dictionary lives at index 2 and the control styles at index 3.
        private const int WpfUiDictionaryCount = 2;
        private const int ColorDictionaryIndex = WpfUiDictionaryCount; // 2
        private const int StylesDictionaryIndex = WpfUiDictionaryCount + 1; // 3

        private static Theme? _currentTheme;
        private static bool _eventsAttached;

        public static void ApplyTheme(Theme theme)
        {
            _currentTheme = theme;

            switch (theme)
            {
                case Theme.Light:
                    ApplyLight();
                    return;
                case Theme.Dark:
                    ApplyDark();
                    return;
                case Theme.System:
                    ApplySystemTheme();
                    return;
                default:
                    throw new ArgumentException("Invalid theme");
            }
        }

        private static void ApplyLight()
        {
            ApplyColors("Themes/FluentLight.xaml");
            ApplicationThemeManager.Apply(ApplicationTheme.Light, WindowBackdropType.Mica, true);
            AttachSystemThemeListener(_currentTheme == Theme.System);
        }

        private static void ApplyDark()
        {
            ApplyColors("Themes/FluentDark.xaml");
            ApplicationThemeManager.Apply(ApplicationTheme.Dark, WindowBackdropType.Mica, true);
            AttachSystemThemeListener(_currentTheme == Theme.System);
        }

        private static void ApplyColors(string themePath)
        {
            var mergedDicts = App.Current.Resources.MergedDictionaries;

            // Ensure the WPF-UI dictionaries are present
            if (mergedDicts.Count < WpfUiDictionaryCount)
                throw new InvalidOperationException($"Expected WPF-UI dictionaries, found only {mergedDicts.Count}");

            // (Re)set our color dictionary at index 2
            ResourceDictionary colorDict = new() { Source = new(themePath, UriKind.Relative) };
            if (mergedDicts.Count > ColorDictionaryIndex)
                mergedDicts[ColorDictionaryIndex] = colorDict;
            else
                mergedDicts.Insert(ColorDictionaryIndex, colorDict);

            // Ensure our Styles dictionary exists at index 3 (styles are theme-independent)
            if (mergedDicts.Count <= StylesDictionaryIndex)
                mergedDicts.Insert(StylesDictionaryIndex, new() { Source = new("Themes/Styles.xaml", UriKind.Relative) });
        }

        private static void ApplySystemTheme()
        {
            AttachSystemThemeListener(true);

            if (SystemUsesDarkTheme())
            {
                ApplyDark();
                return;
            }
            ApplyLight();
        }

        /// <summary>
        /// When the app follows the system theme, re-apply it live when Windows flips the light/dark switch
        /// </summary>
        private static void AttachSystemThemeListener(bool attach)
        {
            if (attach && !_eventsAttached)
            {
                SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
                _eventsAttached = true;
                return;
            }

            if (!attach && _eventsAttached)
            {
                SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
                _eventsAttached = false;
            }
        }

        private static void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category != UserPreferenceCategory.General || _currentTheme != Theme.System)
                return;

            // The event arrives on a system event thread; re-apply themed dictionaries on the UI thread
            App.Current.Dispatcher.Invoke(() =>
            {
                if (SystemUsesDarkTheme())
                {
                    ApplyDark();
                    return;
                }
                ApplyLight();
            });
        }

        private static bool SystemUsesDarkTheme()
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            object? value = key?.GetValue("AppsUseLightTheme");
            return value is int intValue && intValue == 0;
        }
    }

    public enum Theme
    {
        Light,
        Dark,
        System
    }
}
