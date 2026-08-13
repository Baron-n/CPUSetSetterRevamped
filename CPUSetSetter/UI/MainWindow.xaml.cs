using CPUSetSetter.Platforms;
using CPUSetSetter.UI.Tabs.Processes;
using CPUSetSetter.Util;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Wpf.Ui.Controls;


namespace CPUSetSetter.UI
{
    public partial class MainWindow : FluentWindow
    {
        private bool _listIsPaused = false;

        /// <summary>
        /// The tag of the section currently shown in the content area, so background loops
        /// (CPU usage, restriction reads) can skip work that is only needed by the Processes page
        /// </summary>
        public static string ActiveSectionTag { get; set; } = "Processes";

        private const double OverlayFadeSeconds = 0.16;

        public string StatusText => $"Ready · {CpuInfo.LogicalProcessorCount} Cores Detected";

        public MainWindow()
        {
            InitializeComponent();

            // Set the title-bar status pill text directly (the RelativeSource binding is unreliable inside the fluent TitleBar template)
            StatusPillText.Text = StatusText;

            // Correct the WindowChrome maximized-window overshoot: when maximized, WPF sizes the window
            // larger than the monitor's work area by the resize border, so its content extends past the
            // left/top edge. Measure the actual overshoot after the window is placed and inset the content
            StateChanged += (_, _) => CorrectMaximizedOvershoot();

            // Listen for the Ctrl key, so the processes list's live sorting can be paused
            PreviewKeyDown += (_, e) => KeyPressed(e);
            PreviewKeyUp += (_, e) => KeyReleased(e);

            Deactivated += (_, _) => ResumeListUpdates();

            // Select the Processes page by default
            ApplySectionVisibility("Processes");
        }

        private void NavMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not NavigationViewItem item || item.Tag is not string tag)
                return;

            SetActiveNavItem(tag);
            ApplySectionVisibility(tag);
        }

        private void SetActiveNavItem(string tag)
        {
            foreach (var navItem in MainNav.MenuItems.OfType<NavigationViewItem>()
                         .Concat(MainNav.FooterMenuItems.OfType<NavigationViewItem>()))
            {
                navItem.IsActive = navItem.Tag as string == tag;
            }
        }

        private void ApplySectionVisibility(string tag)
        {
            ProcessesPage.Visibility = tag == "Processes" ? Visibility.Visible : Visibility.Collapsed;
            BenchmarkPage.Visibility = tag == "Benchmark" ? Visibility.Visible : Visibility.Collapsed;
            MasksPage.Visibility = tag == "Masks" ? Visibility.Visible : Visibility.Collapsed;
            RulesPage.Visibility = tag == "Rules" ? Visibility.Visible : Visibility.Collapsed;
            SettingsPage.Visibility = tag == "Settings" ? Visibility.Visible : Visibility.Collapsed;

            ActiveSectionTag = tag;
            AnimatePageEntrance();
        }

        /// <summary>
        /// Fade (and very slightly scale) the freshly shown page in, so switching sections feels animated
        /// </summary>
        private void AnimatePageEntrance()
        {
            var page = ActiveSectionTag switch
            {
                "Benchmark" => (UIElement)BenchmarkPage,
                "Masks" => MasksPage,
                "Rules" => RulesPage,
                "Settings" => SettingsPage,
                _ => ProcessesPage,
            };

            var fade = new DoubleAnimation(0, 1, TimeSpan.FromSeconds(OverlayFadeSeconds))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            };
            page.BeginAnimation(UIElement.OpacityProperty, fade);
        }

        // ============ Overlay helpers ============

        /// <summary>
        /// Show a full-window modal overlay with a spinning ring and a message
        /// </summary>
        public void ShowBusyOverlay(string message)
        {
            BusyText.Text = message;
            ShowOverlay(BusyOverlay);
        }

        /// <summary>
        /// Hide the busy overlay (fades out)
        /// </summary>
        public void HideBusyOverlay() => HideOverlay(BusyOverlay);

        /// <summary>
        /// Show the "a new version is available" dialog overlay
        /// </summary>
        public void ShowUpdateAvailable(string latestVersionTag)
        {
            UpdateMessageText.Text =
                $"A new version of CPU Set Setter Revamped is available!\n" +
                $"Current: {VersionChecker.Instance.VersionString} · New: {latestVersionTag}\n\n" +
                "Open the Release page to download it?\n" +
                "(This popup can be disabled in the Settings tab)";
            ShowOverlay(UpdateOverlay);
        }

        private void ShowOverlay(Grid overlay)
        {
            overlay.Visibility = Visibility.Visible;
            overlay.IsHitTestVisible = true;
            overlay.BeginAnimation(UIElement.OpacityProperty,
                new DoubleAnimation(0, 1, TimeSpan.FromSeconds(OverlayFadeSeconds)));

            if (overlay == BusyOverlay)
            {
                BusyCardScale.BeginAnimation(ScaleTransform.ScaleXProperty,
                    new DoubleAnimation(0.96, 1, TimeSpan.FromSeconds(OverlayFadeSeconds)));
                BusyCardScale.BeginAnimation(ScaleTransform.ScaleYProperty,
                    new DoubleAnimation(0.96, 1, TimeSpan.FromSeconds(OverlayFadeSeconds)));
            }
        }

        private void HideOverlay(Grid overlay)
        {
            var fade = new DoubleAnimation(overlay.Opacity, 0, TimeSpan.FromSeconds(OverlayFadeSeconds));
            fade.Completed += (_, _) =>
            {
                overlay.Visibility = Visibility.Collapsed;
                overlay.IsHitTestVisible = false;
            };
            overlay.BeginAnimation(UIElement.OpacityProperty, fade);
        }

        private void UpdateOpenButton_Click(object sender, RoutedEventArgs e)
        {
            HideOverlay(UpdateOverlay);
            VersionChecker.OpenLatestReleasePage();
        }

        private void UpdateLaterButton_Click(object sender, RoutedEventArgs e)
        {
            HideOverlay(UpdateOverlay);
        }

        private void CorrectMaximizedOvershoot()
        {
            if (WindowState != WindowState.Maximized)
            {
                RootLayout.Margin = new Thickness(0);
                return;
            }

            // Measure after the window has been sized/positioned, so this works no matter how the
            // window was maximized (title-bar double click, Win+Up, dragging to the screen edge, our button...)
            Dispatcher.BeginInvoke(() =>
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                if (!GetWindowRect(hwnd, out RECT wndRect))
                    return;

                MONITORINFO monitorInfo = new() { cbSize = Marshal.SizeOf<MONITORINFO>() };
                if (!GetMonitorInfo(MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST), ref monitorInfo))
                    return;

                RECT work = monitorInfo.rcWork;
                int left = Math.Max(0, work.Left - wndRect.Left);
                int top = Math.Max(0, work.Top - wndRect.Top);
                int right = Math.Max(0, wndRect.Right - work.Right);
                int bottom = Math.Max(0, wndRect.Bottom - work.Bottom);

                if (left == 0 && top == 0 && right == 0 && bottom == 0)
                {
                    RootLayout.Margin = new Thickness(0);
                    return;
                }

                double dpiScale = VisualTreeHelper.GetDpi(this).PixelsPerDip;
                RootLayout.Margin = new Thickness(left / dpiScale, top / dpiScale, right / dpiScale, bottom / dpiScale);
            }, DispatcherPriority.Background);
        }

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hwnd, out RECT lpRect);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("user32.dll")]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        private const uint MONITOR_DEFAULTTONEAREST = 0x00000002;

        protected override void OnClosing(CancelEventArgs e)
        {
            e.Cancel = true;
            Hide();
            base.OnClosing(e);
        }

        private void KeyPressed(System.Windows.Input.KeyEventArgs e)
        {
            if ((e.Key == Key.LeftCtrl || e.Key == Key.RightCtrl) && !_listIsPaused)
            {
                _listIsPaused = true;
                ProcessesTabViewModel.Instance?.PauseListUpdates();
            }
        }

        private void KeyReleased(System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == Key.LeftCtrl || e.Key == Key.RightCtrl)
            {
                ResumeListUpdates();
            }
        }

        private void ResumeListUpdates()
        {
            if (_listIsPaused)
            {
                _listIsPaused = false;
                ProcessesTabViewModel.Instance?.ResumeListUpdates();
            }
        }

        /// <summary>
        /// Switch to the Benchmark page, refreshing its target list so it is never stale
        /// </summary>
        public void SelectBenchmarkTab()
        {
            SetActiveNavItem("Benchmark");
            ApplySectionVisibility("Benchmark");
        }
    }
}