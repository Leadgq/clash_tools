using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Microsoft.Win32;

namespace ClashFloat
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            bool first;
            using (var mutex = new Mutex(true, @"Local\ClashFloatWidget", out first))
            {
                if (!first) return;
                var app = new Application();
                app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                app.Run(new FloatWindow());
            }
        }
    }

    internal sealed class ClashState
    {
        public bool Running;
        public bool? Proxy;
        public bool? Tun;
        public bool? WindowsProxy;
        public bool? RuntimeTun;
        public bool HotkeysReady;
    }

    internal static class ClashControl
    {
        private static readonly string LocalDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClashFloat");
        private static readonly string ConfigDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "io.github.clash-verge-rev.clash-verge-rev");
        private static readonly string VergeFile = Path.Combine(ConfigDir, "verge.yaml");
        private static readonly string RuntimeFile = Path.Combine(ConfigDir, "clash-verge.yaml");

        [DllImport("user32.dll", SetLastError = true)]
        private static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extraInfo);

        private const uint KEYUP = 0x0002;
        private const byte VK_CONTROL = 0x11;
        private const byte VK_MENU = 0x12;
        private const byte VK_F10 = 0x79;
        private const byte VK_F11 = 0x7A;

        private static string FindClashPath()
        {
            string[] candidates = {
                Path.Combine(LocalDir, "clash-path.txt"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Clash Verge", "clash-verge.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Clash Verge Rev", "clash-verge.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Clash Verge", "clash-verge.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Clash Verge Rev", "clash-verge.exe"),
                @"D:\Program Files\Clash Verge\clash-verge.exe"
            };
            foreach (string candidate in candidates)
            {
                try
                {
                    string path = candidate.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)
                        ? File.ReadAllText(candidate).Trim().Trim('"') : candidate;
                    if (File.Exists(path)) return path;
                }
                catch { }
            }
            try
            {
                foreach (var process in Process.GetProcessesByName("clash-verge"))
                    if (File.Exists(process.MainModule.FileName)) return process.MainModule.FileName;
            }
            catch { }
            return null;
        }

        public static ClashState Read()
        {
            var state = new ClashState();
            state.Running = Process.GetProcessesByName("clash-verge").Length > 0;
            try
            {
                string config = File.ReadAllText(VergeFile);
                state.Proxy = ReadYamlBool(config, "enable_system_proxy");
                state.Tun = ReadYamlBool(config, "enable_tun_mode");
                state.HotkeysReady = config.Contains("toggle_system_proxy,CTRL+ALT+F10")
                    && config.Contains("toggle_tun_mode,CTRL+ALT+F11");
            }
            catch { }

            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings"))
                {
                    if (key != null)
                    {
                        object enabled = key.GetValue("ProxyEnable");
                        string server = Convert.ToString(key.GetValue("ProxyServer")) ?? "";
                        state.WindowsProxy = enabled != null && Convert.ToInt32(enabled) != 0
                            && (server.IndexOf("127.0.0.1", StringComparison.OrdinalIgnoreCase) >= 0
                                || server.IndexOf("localhost", StringComparison.OrdinalIgnoreCase) >= 0);
                    }
                }
            }
            catch { }

            try
            {
                string runtime = File.ReadAllText(RuntimeFile);
                var match = Regex.Match(runtime, @"(?m)^tun:\s*\r?\n(?:^[ \t]+[^\r\n]*\r?\n)*?^[ \t]+enable:\s*(true|false)\s*$", RegexOptions.IgnoreCase);
                if (match.Success) state.RuntimeTun = match.Groups[1].Value.Equals("true", StringComparison.OrdinalIgnoreCase);
            }
            catch { }
            return state;
        }

        private static bool? ReadYamlBool(string yaml, string key)
        {
            var match = Regex.Match(yaml, @"(?m)^" + Regex.Escape(key) + @":\s*(true|false)\s*$", RegexOptions.IgnoreCase);
            if (!match.Success) return null;
            return match.Groups[1].Value.Equals("true", StringComparison.OrdinalIgnoreCase);
        }

        private static void EnsureRunning()
        {
            if (Process.GetProcessesByName("clash-verge").Length > 0) return;
            string clashPath = FindClashPath();
            if (clashPath == null) throw new InvalidOperationException("找不到 Clash Verge Rev，请重新运行安装程序并选择其位置");
            Process.Start(new ProcessStartInfo(clashPath) { UseShellExecute = true });
            for (int i = 0; i < 40; i++)
            {
                Thread.Sleep(250);
                if (Process.GetProcessesByName("clash-verge").Length > 0) break;
            }
            Thread.Sleep(3000);
            if (Process.GetProcessesByName("clash-verge").Length == 0)
                throw new InvalidOperationException("Clash Verge Rev 未能启动");
        }

        private static void SendShortcut(byte functionKey)
        {
            keybd_event(VK_CONTROL, 0, 0, UIntPtr.Zero);
            keybd_event(VK_MENU, 0, 0, UIntPtr.Zero);
            keybd_event(functionKey, 0, 0, UIntPtr.Zero);
            keybd_event(functionKey, 0, KEYUP, UIntPtr.Zero);
            keybd_event(VK_MENU, 0, KEYUP, UIntPtr.Zero);
            keybd_event(VK_CONTROL, 0, KEYUP, UIntPtr.Zero);
        }

        public static void SetProxy(bool target)
        {
            EnsureRunning();
            var before = Read();
            if (!before.HotkeysReady) throw new InvalidOperationException("Clash 快捷键未配置，请重新运行安装步骤");
            if (!before.Proxy.HasValue) throw new InvalidOperationException("无法读取系统代理状态");
            if (before.Proxy.Value == target) return;
            SendShortcut(VK_F10);
            WaitForState(target, true);
        }

        public static void SetTun(bool target)
        {
            EnsureRunning();
            var before = Read();
            if (!before.HotkeysReady) throw new InvalidOperationException("Clash 快捷键未配置，请重新运行安装步骤");
            if (!before.Tun.HasValue) throw new InvalidOperationException("无法读取 TUN 状态");
            if (before.Tun.Value == target) return;
            SendShortcut(VK_F11);
            WaitForState(target, false);
        }

        private static void WaitForState(bool target, bool proxy)
        {
            for (int i = 0; i < 24; i++)
            {
                Thread.Sleep(250);
                var state = Read();
                bool? value = proxy ? state.Proxy : state.Tun;
                if (value.HasValue && value.Value == target)
                {
                    // Verge writes its setting only after the toggle has reached its backend.
                    return;
                }
            }
            throw new InvalidOperationException(proxy ? "系统代理切换未生效" : "TUN 切换未生效");
        }

        public static void OpenClash()
        {
            string clashPath = FindClashPath();
            if (clashPath != null)
                Process.Start(new ProcessStartInfo(clashPath) { UseShellExecute = true });
        }
    }

    internal sealed class FloatWindow : Window
    {
        private readonly Border shell;
        private readonly StackPanel details;
        private readonly TextBlock headline;
        private readonly TextBlock summary;
        private readonly TextBlock feedback;
        private readonly Button proxyButton;
        private readonly Button tunButton;
        private readonly Button allOnButton;
        private readonly Button allOffButton;
        private readonly System.Windows.Threading.DispatcherTimer timer;
        private bool expanded;
        private bool busy;
        private Point dragStart;
        private bool dragging;
        private readonly string positionFile;

        private static readonly Brush White = Brush("#F5F6F9");
        private static readonly Brush Muted = Brush("#A2AAB8");
        private static readonly Brush Green = Brush("#6DE2B5");
        private static readonly Brush GrayButton = Brush("#282D36");

        private static Brush Brush(string hex) { return (Brush)new BrushConverter().ConvertFromString(hex); }

        public FloatWindow()
        {
            Title = "Clash Float";
            Width = 146;
            Height = 48;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            FontFamily = new FontFamily("Microsoft YaHei UI");

            positionFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClashFloat", "position.txt");
            shell = new Border {
                Background = Brush("#171A21"), BorderBrush = Brush("#353A45"), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(22), Margin = new Thickness(5),
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 18, ShadowDepth = 3, Opacity = 0.38 }
            };
            var main = new StackPanel();
            shell.Child = main;
            Content = shell;

            var header = new Grid { Height = 38, Cursor = Cursors.Hand };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var dot = new System.Windows.Shapes.Ellipse { Width = 9, Height = 9, Fill = Green, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(dot, 0); header.Children.Add(dot);
            headline = new TextBlock { Text = "Clash", Foreground = White, FontWeight = FontWeights.SemiBold, FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            Grid.SetColumn(headline, 1); header.Children.Add(headline);
            header.PreviewMouseLeftButtonDown += (s, e) => { dragStart = e.GetPosition(this); dragging = false; header.CaptureMouse(); };
            header.PreviewMouseMove += (s, e) => {
                if (e.LeftButton != MouseButtonState.Pressed || !header.IsMouseCaptured) return;
                Point p = e.GetPosition(this);
                if (!dragging && Math.Abs(p.X - dragStart.X) + Math.Abs(p.Y - dragStart.Y) > 8) dragging = true;
                if (dragging) { Left += p.X - dragStart.X; Top += p.Y - dragStart.Y; }
            };
            header.PreviewMouseLeftButtonUp += (s, e) => {
                if (header.IsMouseCaptured) header.ReleaseMouseCapture();
                if (dragging) SavePosition(); else SetExpanded(!expanded);
            };
            main.Children.Add(header);

            details = new StackPanel { Margin = new Thickness(14, 4, 14, 15), Visibility = Visibility.Collapsed };
            main.Children.Add(details);
            summary = new TextBlock { Foreground = Muted, FontSize = 11, Margin = new Thickness(0, 0, 0, 12) };
            details.Children.Add(summary);
            details.Children.Add(MakeSeparator());
            details.Children.Add(MakeRow("系统代理", out proxyButton, () => {
                var state = ClashControl.Read();
                if (state.Proxy.HasValue) RunChange(!state.Proxy.Value, null);
            }));
            details.Children.Add(MakeRow("TUN 虚拟网卡", out tunButton, () => {
                var state = ClashControl.Read();
                if (state.Tun.HasValue) RunChange(null, !state.Tun.Value);
            }));
            details.Children.Add(MakeSeparator());
            var title = new TextBlock { Text = "一键切换", Foreground = Muted, FontSize = 10, Margin = new Thickness(0, 11, 0, 8) };
            details.Children.Add(title);
            var actions = new Grid();
            actions.ColumnDefinitions.Add(new ColumnDefinition());
            actions.ColumnDefinitions.Add(new ColumnDefinition());
            allOffButton = MakeButton("公司模式 · 全关", GrayButton);
            allOnButton = MakeButton("个人模式 · 全开", Brush("#207258"));
            allOffButton.Margin = new Thickness(0, 0, 4, 0);
            allOnButton.Margin = new Thickness(4, 0, 0, 0);
            allOffButton.Click += (s, e) => RunChange(false, false);
            allOnButton.Click += (s, e) => RunChange(true, true);
            actions.Children.Add(allOffButton);
            Grid.SetColumn(allOnButton, 1); actions.Children.Add(allOnButton);
            details.Children.Add(actions);
            feedback = new TextBlock { Text = "", Foreground = Muted, FontSize = 10, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0) };
            details.Children.Add(feedback);

            var menu = new ContextMenu();
            var openItem = new MenuItem { Header = "打开 Clash Verge Rev" };
            openItem.Click += (s, e) => ClashControl.OpenClash();
            menu.Items.Add(openItem);
            var startupItem = new MenuItem { Header = "开机启动悬浮工具", IsCheckable = true, IsChecked = IsStartupEnabled() };
            startupItem.Click += (s, e) => SetStartupEnabled(startupItem.IsChecked);
            menu.Items.Add(startupItem);
            var quitItem = new MenuItem { Header = "退出悬浮工具" };
            quitItem.Click += (s, e) => Close();
            menu.Items.Add(quitItem);
            ContextMenu = menu;

            Loaded += (s, e) => { RestorePosition(); Refresh(); };
            timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            timer.Tick += (s, e) => { if (!busy) Refresh(); };
            timer.Start();
        }

        private Border MakeSeparator()
        {
            return new Border { Height = 1, Background = Brush("#343943"), Margin = new Thickness(0, 0, 0, 5) };
        }

        private Grid MakeRow(string label, out Button button, Action onClick)
        {
            var row = new Grid { Height = 38 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(65) });
            var text = new TextBlock { Text = label, Foreground = White, FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(text);
            button = MakeButton("…", GrayButton);
            button.Height = 27;
            button.Click += (s, e) => onClick();
            Grid.SetColumn(button, 1);
            row.Children.Add(button);
            return row;
        }

        private Button MakeButton(string caption, Brush background)
        {
            var button = new Button { Content = caption, Background = background, Foreground = White, BorderThickness = new Thickness(0),
                FontFamily = new FontFamily("Microsoft YaHei UI"), FontSize = 10, FontWeight = FontWeights.Medium,
                Height = 31, Cursor = Cursors.Hand };
            var template = new ControlTemplate(typeof(Button));
            var border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            border.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenter.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(presenter);
            template.VisualTree = border;
            button.Template = template;
            return button;
        }

        private void SetExpanded(bool value)
        {
            if (expanded == value) return;
            double right = Left + Width;
            expanded = value;
            Width = expanded ? 294 : 146;
            Height = expanded ? 276 : 48;
            details.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
            var area = SystemParameters.WorkArea;
            Left = Math.Max(area.Left + 6, Math.Min(right - Width, area.Right - Width - 6));
            Top = Math.Max(area.Top + 6, Math.Min(Top, area.Bottom - Height - 6));
            SavePosition();
            Refresh();
        }

        private void Refresh()
        {
            var state = ClashControl.Read();
            string shortStatus = !state.Running ? "未运行" :
                state.Proxy == true && state.Tun == true ? "个人网络" :
                state.Proxy == false && state.Tun == false ? "公司模式" : "混合状态";
            string compactStatus = !state.Running ? "未运行" :
                state.Proxy == true && state.Tun == true ? "双开" :
                state.Proxy == false && state.Tun == false ? "全关" : "部分";
            headline.Text = "Clash · " + (expanded ? shortStatus : compactStatus);
            summary.Text = "系统代理 " + StateText(state.Proxy) + "   ·   TUN " + StateText(state.Tun);
            proxyButton.Content = state.Proxy == true ? "关闭" : "开启";
            tunButton.Content = state.Tun == true ? "关闭" : "开启";
            proxyButton.Background = state.Proxy == true ? Brush("#207258") : GrayButton;
            tunButton.Background = state.Tun == true ? Brush("#207258") : GrayButton;
            if (!state.HotkeysReady) feedback.Text = "Clash 快捷键尚未配置";
            else if (!state.Running) feedback.Text = "点击开关时将启动 Clash";
            else if (state.Proxy.HasValue && state.WindowsProxy.HasValue && state.Proxy.Value != state.WindowsProxy.Value)
                feedback.Text = "系统代理状态与 Clash 设置不一致";
            else if (state.Tun.HasValue && state.RuntimeTun.HasValue && state.Tun.Value != state.RuntimeTun.Value)
                feedback.Text = "TUN 状态与运行配置不一致";
            else if (!busy) feedback.Text = "右键可打开 Clash 或退出悬浮工具";
        }

        private static string StateText(bool? value) { return value == true ? "开" : value == false ? "关" : "未知"; }

        private static bool IsStartupEnabled()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
                return key != null && key.GetValue("ClashFloat") != null;
        }

        private static void SetStartupEnabled(bool enabled)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
            {
                if (enabled) key.SetValue("ClashFloat", "\"" + Process.GetCurrentProcess().MainModule.FileName + "\"");
                else key.DeleteValue("ClashFloat", false);
            }
        }

        private async void RunChange(bool? proxyTarget, bool? tunTarget)
        {
            if (busy) return;
            busy = true;
            proxyButton.IsEnabled = tunButton.IsEnabled = allOnButton.IsEnabled = allOffButton.IsEnabled = false;
            feedback.Text = "正在切换…";
            try
            {
                await Task.Run(() => {
                    if (proxyTarget.HasValue) ClashControl.SetProxy(proxyTarget.Value);
                    if (tunTarget.HasValue) ClashControl.SetTun(tunTarget.Value);
                });
                feedback.Text = "切换完成";
            }
            catch (Exception ex) { feedback.Text = ex.Message; }
            finally
            {
                busy = false;
                proxyButton.IsEnabled = tunButton.IsEnabled = allOnButton.IsEnabled = allOffButton.IsEnabled = true;
                Refresh();
            }
        }

        private void SavePosition()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(positionFile));
                File.WriteAllText(positionFile, Left.ToString(System.Globalization.CultureInfo.InvariantCulture) + "," + Top.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
            catch { }
        }

        private void RestorePosition()
        {
            var area = SystemParameters.WorkArea;
            Left = area.Right - Width - 22;
            Top = area.Top + 75;
            try
            {
                string[] parts = File.ReadAllText(positionFile).Split(',');
                double x = double.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture);
                double y = double.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture);
                if (x >= area.Left && x + Width <= area.Right && y >= area.Top && y + Height <= area.Bottom)
                { Left = x; Top = y; }
            }
            catch { }
        }
    }
}
