using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ClashFloat
{
    internal static class Setup
    {
        private const string ConfigFolder = "io.github.clash-verge-rev.clash-verge-rev";
        private const string ResourceName = "ClashFloat.exe";
        private static readonly string InstallDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Clash Float");
        private static readonly string LocalDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClashFloat");

        [STAThread]
        private static void Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "--self-test") { SelfTest(); return; }
            if (args.Length > 0 && args[0] == "--check")
            {
                string configPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ConfigFolder, "verge.yaml");
                Console.WriteLine("Clash: " + (FindClash() ?? "not found"));
                Console.WriteLine("Config: " + (File.Exists(configPath) ? "found" : "not found"));
                if (File.Exists(configPath))
                {
                    string original = File.ReadAllText(configPath, Encoding.UTF8);
                    Console.WriteLine("Hotkeys need update: " + (UpdateHotkeys(original) != original));
                }
                return;
            }
            Application.EnableVisualStyles();
            try { Install(); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Clash Float 安装失败", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private static void Install()
        {
            string config = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ConfigFolder, "verge.yaml");
            if (!File.Exists(config))
                throw new InvalidOperationException("未找到 Clash Verge Rev 配置。请先安装并打开 Clash Verge Rev 一次，再运行本安装程序。\n\n本安装包只包含悬浮工具，不包含你的订阅和节点。");

            string clashPath = FindClash();
            if (clashPath == null)
            {
                using (var dialog = new OpenFileDialog { Title = "请选择 Clash Verge Rev 的 clash-verge.exe", Filter = "clash-verge.exe|clash-verge.exe", CheckFileExists = true })
                {
                    if (dialog.ShowDialog() != DialogResult.OK) return;
                    clashPath = dialog.FileName;
                }
            }

            string destination = Path.Combine(InstallDir, "ClashFloat.exe");
            string text = File.ReadAllText(config, Encoding.UTF8);
            string updated = UpdateHotkeys(text);
            bool needsConfigChange = updated != text;
            string message = "Clash Verge Rev：\n" + clashPath + "\n\n悬浮工具将安装到：\n" + destination
                + "\n\n" + (needsConfigChange ? "安装程序会备份 Clash 设置，并添加 Ctrl+Alt+F10 / F11 快捷键。" : "所需快捷键已配置。")
                + "\n\n继续安装吗？";
            if (MessageBox.Show(message, "安装 Clash Float", MessageBoxButtons.OKCancel, MessageBoxIcon.Information) != DialogResult.OK) return;

            if (needsConfigChange)
            {
                while (Process.GetProcessesByName("clash-verge").Length > 0)
                {
                    var choice = MessageBox.Show("需要先从系统托盘退出 Clash Verge Rev，避免它覆盖快捷键设置。\n\n退出后点击“重试”；点击“取消”可保留现状。",
                        "请先退出 Clash", MessageBoxButtons.RetryCancel, MessageBoxIcon.Warning);
                    if (choice != DialogResult.Retry) return;
                }
            }

            Directory.CreateDirectory(InstallDir);
            Directory.CreateDirectory(LocalDir);
            string pathFile = Path.Combine(LocalDir, "clash-path.txt");
            File.WriteAllText(pathFile, clashPath, new UTF8Encoding(false));
            if (needsConfigChange)
            {
                string backup = config + ".clashfloat-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".bak";
                string temporary = config + ".clashfloat-tmp";
                try
                {
                    File.WriteAllText(temporary, updated, new UTF8Encoding(false));
                    File.Replace(temporary, config, backup);
                }
                finally { if (File.Exists(temporary)) File.Delete(temporary); }
            }

            foreach (var old in Process.GetProcessesByName("ClashFloat"))
            {
                try { old.Kill(); old.WaitForExit(3000); }
                catch { }
            }
            using (var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName))
            {
                if (resource == null) throw new InvalidOperationException("安装包缺少悬浮工具程序。");
                using (var output = File.Create(destination)) resource.CopyTo(output);
            }
            using (var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
                key.SetValue("ClashFloat", "\"" + destination + "\"");

            Process.Start(new ProcessStartInfo(clashPath) { UseShellExecute = true });
            Process.Start(new ProcessStartInfo(destination) { UseShellExecute = true });
            MessageBox.Show("安装完成。Clash 和悬浮工具已启动。\n\n左键点击悬浮按钮即可展开；右键可关闭开机启动或退出。\n\nClash 配置备份保存在 verge.yaml 同目录。",
                "Clash Float", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private static string FindClash()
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

        private static string UpdateHotkeys(string content)
        {
            foreach (string line in Regex.Split(content, @"\r?\n"))
                if ((line.IndexOf("CTRL+ALT+F10", StringComparison.OrdinalIgnoreCase) >= 0
                    || line.IndexOf("CTRL+ALT+F11", StringComparison.OrdinalIgnoreCase) >= 0)
                    && !Regex.IsMatch(line, @"^\s*-\s*toggle_(system_proxy|tun_mode)\s*,", RegexOptions.IgnoreCase))
                    throw new InvalidOperationException("Ctrl+Alt+F10 或 F11 已分配给 Clash 中的其他操作。请先在 Clash 设置里调整冲突快捷键，再运行安装程序。");
            string newline = content.Contains("\r\n") ? "\r\n" : "\n";
            var lines = Regex.Split(content.TrimEnd('\r', '\n'), @"\r?\n").ToList();
            int start = lines.FindIndex(x => Regex.IsMatch(x, @"^hotkeys:\s*(?:\[\s*\]|null)?\s*(?:#.*)?$", RegexOptions.IgnoreCase));
            int end = lines.Count;
            if (start >= 0)
            {
                lines[start] = "hotkeys:";
                for (int i = start + 1; i < lines.Count; i++)
                    if (Regex.IsMatch(lines[i], @"^[A-Za-z_][A-Za-z0-9_-]*:\s*")) { end = i; break; }
                for (int i = end - 1; i > start; i--)
                {
                    if (Regex.IsMatch(lines[i], @"^\s*-\s*toggle_(system_proxy|tun_mode)\s*,", RegexOptions.IgnoreCase))
                    { lines.RemoveAt(i); end--; }
                }
                lines.Insert(end++, "- toggle_system_proxy,CTRL+ALT+F10");
                lines.Insert(end, "- toggle_tun_mode,CTRL+ALT+F11");
            }
            else
            {
                lines.Add("hotkeys:");
                lines.Add("- toggle_system_proxy,CTRL+ALT+F10");
                lines.Add("- toggle_tun_mode,CTRL+ALT+F11");
            }
            int global = lines.FindIndex(x => Regex.IsMatch(x, @"^enable_global_hotkey:\s*"));
            if (global >= 0) lines[global] = "enable_global_hotkey: true";
            else lines.Add("enable_global_hotkey: true");
            string result = String.Join(newline, lines) + newline;
            return result == content ? content : result;
        }

        private static void SelfTest()
        {
            string sample = "enable_system_proxy: false\r\nhotkeys:\r\n- other_action,CTRL+X\r\n- toggle_system_proxy,CTRL+P\r\nenable_global_hotkey: false\r\n";
            string result = UpdateHotkeys(sample);
            if (!result.Contains("- other_action,CTRL+X") || !result.Contains("toggle_system_proxy,CTRL+ALT+F10")
                || !result.Contains("toggle_tun_mode,CTRL+ALT+F11") || !result.Contains("enable_global_hotkey: true")
                || result.Contains("toggle_system_proxy,CTRL+P") || UpdateHotkeys(result) != result)
                throw new Exception("Hotkey migration self-test failed");
            if (!UpdateHotkeys("enable_tun_mode: true\n").Contains("hotkeys:\n- toggle_system_proxy,CTRL+ALT+F10"))
                throw new Exception("Missing hotkey section self-test failed");
        }
    }
}
