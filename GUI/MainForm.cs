using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace KeyboardControlGUI
{
    public class MainForm : Form
    {
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern int SendMessage(IntPtr hWnd, int Msg, int wParam, int lParam);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);
        const int WM_NCLBUTTONDOWN = 0xA1;
        const int HT_CAPTION = 0x2;

        string baseDir;
        string filterExe;
        string filterDir;
        string stateFilePath;
        string webRoot;
        const string I8042_KEY = @"SYSTEM\CurrentControlSet\Services\i8042prt";
        const string BUILTIN_KEYWORD = "ACPI";

        WebView2 webView;
        JavaScriptSerializer json = new JavaScriptSerializer();

        public MainForm()
        {
            baseDir = AppDomain.CurrentDomain.BaseDirectory;
            filterDir = Path.Combine(Path.GetFullPath(Path.Combine(baseDir, "..")), "Interception");
            filterExe = Path.Combine(filterDir, "KeyboardFilter.exe");
            stateFilePath = Path.Combine(baseDir, "i8042_original_start.txt");
            webRoot = Path.Combine(baseDir, "web");

            InitializeUi();
        }

        void InitializeUi()
        {
            Text = "笔记本键盘控制工具";
            FormBorderStyle = FormBorderStyle.None;
            Size = new Size(820, 540);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(0x1b, 0x1c, 0x1e);
            try
            {
                string iconPath = Path.Combine(baseDir, "app.ico");
                if (File.Exists(iconPath)) Icon = new Icon(iconPath);
            }
            catch { }

            Resize += (s, e) => ApplyRoundedRegion();
            Load += async (s, e) =>
            {
                ApplyRoundedRegion();
                TryEnableDwmRoundCorners();
                await InitWebView();
            };

            webView = new WebView2 { Dock = DockStyle.Fill };
            Controls.Add(webView);
        }

        void ApplyRoundedRegion()
        {
            var path = new GraphicsPath();
            int r = 8;
            var rect = new Rectangle(0, 0, Width, Height);
            path.AddArc(rect.X, rect.Y, r, r, 180, 90);
            path.AddArc(rect.Right - r, rect.Y, r, r, 270, 90);
            path.AddArc(rect.Right - r, rect.Bottom - r, r, r, 0, 90);
            path.AddArc(rect.X, rect.Bottom - r, r, r, 90, 90);
            path.CloseFigure();
            Region = new Region(path);
        }

        void TryEnableDwmRoundCorners()
        {
            try { int pref = 2; DwmSetWindowAttribute(Handle, 33, ref pref, sizeof(int)); }
            catch { }
        }

        async System.Threading.Tasks.Task InitWebView()
        {
            var userDataFolder = Path.Combine(baseDir, "wv2_data");
            var env = await CoreWebView2Environment.CreateAsync(null, userDataFolder);
            await webView.EnsureCoreWebView2Async(env);
            webView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
            webView.CoreWebView2.Settings.AreDevToolsEnabled = false;
            webView.CoreWebView2.Settings.AreBrowserAcceleratorKeysEnabled = false;
            webView.CoreWebView2.WebMessageReceived += OnWebMessage;
            webView.CoreWebView2.Navigate(Path.Combine(webRoot, "index.html"));
        }

        void OnWebMessage(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            Dictionary<string, object> msg;
            try { msg = json.Deserialize<Dictionary<string, object>>(e.TryGetWebMessageAsString()); }
            catch { return; }

            string cmd = msg.ContainsKey("cmd") ? Convert.ToString(msg["cmd"]) : "";
            object id = msg.ContainsKey("id") ? msg["id"] : null;
            var response = new Dictionary<string, object> { { "id", id } };

            switch (cmd)
            {
                case "minimize":
                    WindowState = FormWindowState.Minimized;
                    break;
                case "close":
                    Close();
                    return;
                case "dragStart":
                    ReleaseCapture();
                    SendMessage(Handle, WM_NCLBUTTONDOWN, HT_CAPTION, 0);
                    break;
                case "getStatus":
                    FillStatus(response);
                    break;
                case "toggleTemp":
                    ToggleTempBlock();
                    FillStatus(response);
                    break;
                case "togglePermanent":
                    TogglePermanentBlock();
                    FillStatus(response);
                    break;
                case "reboot":
                    DoReboot();
                    break;
                case "getDevices":
                    response["devices"] = GetDeviceList();
                    break;
            }

            Reply(response);
        }

        void Reply(Dictionary<string, object> response)
        {
            try { webView.CoreWebView2.PostWebMessageAsJson(json.Serialize(response)); }
            catch { }
        }

        void FillStatus(Dictionary<string, object> response)
        {
            response["tempRunning"] = Process.GetProcessesByName("KeyboardFilter").Any();
            response["permanentDisabled"] = GetI8042Start() == 4;
        }

        void ToggleTempBlock()
        {
            bool running = Process.GetProcessesByName("KeyboardFilter").Any();
            if (running)
            {
                foreach (var proc in Process.GetProcessesByName("KeyboardFilter"))
                {
                    try { proc.Kill(); } catch { }
                }
            }
            else
            {
                if (!File.Exists(filterExe))
                {
                    MessageBox.Show("找不到 KeyboardFilter.exe，请确认 Interception 文件夹完整。", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                var psi = new ProcessStartInfo
                {
                    FileName = filterExe,
                    Arguments = BUILTIN_KEYWORD,
                    WorkingDirectory = filterDir,
                    UseShellExecute = true
                };
                Process.Start(psi);
            }
            System.Threading.Thread.Sleep(400);
        }

        int GetI8042Start()
        {
            using (var key = Registry.LocalMachine.OpenSubKey(I8042_KEY))
            {
                if (key == null) return -1;
                object v = key.GetValue("Start");
                return v == null ? -1 : (int)v;
            }
        }

        void SetI8042Start(int value)
        {
            using (var key = Registry.LocalMachine.OpenSubKey(I8042_KEY, true))
            {
                key.SetValue("Start", value, RegistryValueKind.DWord);
            }
        }

        void TogglePermanentBlock()
        {
            int current = GetI8042Start();
            bool isDisabled = current == 4;

            if (!isDisabled)
            {
                var r = MessageBox.Show(
                    "即将把 i8042prt 驱动服务设置为禁用启动。\n\n设置后需要重启电脑才会生效，生效后内置键盘将无法使用（外接键鼠不受影响）。\n\n确定继续吗？",
                    "确认永久禁用", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (r != DialogResult.Yes) return;

                File.WriteAllText(stateFilePath, current.ToString());
                SetI8042Start(4);
                MessageBox.Show("已设置完成，请重启电脑使其生效。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                int restoreValue = 3;
                if (File.Exists(stateFilePath))
                {
                    int saved;
                    if (int.TryParse(File.ReadAllText(stateFilePath).Trim(), out saved)) restoreValue = saved;
                }
                SetI8042Start(restoreValue);
                try { File.Delete(stateFilePath); } catch { }
                MessageBox.Show("已恢复默认启动设置，请重启电脑使其生效。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        void DoReboot()
        {
            var r = MessageBox.Show("确定要立即重启电脑吗？请先保存好工作。", "确认重启", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (r == DialogResult.Yes)
            {
                Process.Start(new ProcessStartInfo("shutdown", "/r /t 5") { UseShellExecute = true, CreateNoWindow = true });
            }
        }

        List<Dictionary<string, string>> GetDeviceList()
        {
            var rows = new List<Dictionary<string, string>>();
            try
            {
                using (var searcher = new ManagementObjectSearcher("root\\CIMV2", "SELECT Name, DeviceID, Status FROM Win32_PnPEntity WHERE PNPClass='Keyboard'"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        string status = Convert.ToString(obj["Status"]) ?? "";
                        string name = Convert.ToString(obj["Name"]) ?? "";
                        string id = Convert.ToString(obj["DeviceID"]) ?? "";
                        string tag = id.StartsWith("ACPI", StringComparison.OrdinalIgnoreCase) ? "可能是内置键盘" : "";
                        rows.Add(new Dictionary<string, string> { { "status", status }, { "name", name }, { "id", id }, { "tag", tag } });
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("读取键盘设备列表失败：\n" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            return rows.OrderBy(r => r["id"]).ToList();
        }

        [STAThread]
        public static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                Application.Run(new MainForm());
            }
            catch (Exception ex)
            {
                MessageBox.Show("程序启动失败：\n" + ex, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
