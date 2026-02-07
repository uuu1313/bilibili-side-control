using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;

namespace OverlayBrowser
{
    public partial class MainWindow : Window
    {
        private WebView2 _webview;
        private HotkeyManager _hotkey;
        private Actions _actions;
        private string _configPath;
        private Config _config;

        public MainWindow()
        {
            InitializeComponent();
            
            // 智能配置路径逻辑：
            // 1. 如果 exe 旁边有 Config.json，就用它（便携模式）
            // 2. 否则使用 AppData/Local/OverlayBrowser/Config.json（安装/干净模式）
            string localConfig = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Config.json");
            if (File.Exists(localConfig))
            {
                _configPath = localConfig;
            }
            else
            {
                string appDataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OverlayBrowser");
                Directory.CreateDirectory(appDataDir);
                _configPath = Path.Combine(appDataDir, "Config.json");
            }

            _config = Config.Load(_configPath);
            
            // 恢复窗口状态
            if (_config.WindowWidth > 0) Width = _config.WindowWidth;
            if (_config.WindowHeight > 0) Height = _config.WindowHeight;
            if (_config.WindowLeft != -1) Left = _config.WindowLeft;
            if (_config.WindowTop != -1) Top = _config.WindowTop;

            _webview = WebView;
            this.Loaded += async (_, __) =>
            {
                if (!await WebView2RuntimeHelper.EnsureRuntimeAvailableOrPromptInstallAsync(this))
                {
                    Close();
                    return;
                }
                try 
                {
                    string userDataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OverlayBrowser");
                    var env = await CoreWebView2Environment.CreateAsync(null, userDataFolder);
                    await _webview.EnsureCoreWebView2Async(env); 
                } 
                catch { }
                _actions = new Actions(_webview);
                UrlBox.Text = string.IsNullOrWhiteSpace(_config.LastUrl) ? "https://www.bilibili.com" : _config.LastUrl;
                LoadUrl(UrlBox.Text);
                _hotkey = new HotkeyManager(this, _actions, _configPath);
                MouseLeftButtonDown += (_, __) => DragMove();
            };
            this.Closed += MainWindow_Closed;
        }

        private void MainWindow_Closed(object sender, EventArgs e)
        {
            try 
            { 
                _hotkey?.Dispose(); 
                
                // 保存状态
                _config.LastUrl = UrlBox.Text;
                _config.WindowWidth = Width;
                _config.WindowHeight = Height;
                _config.WindowLeft = Left;
                _config.WindowTop = Top;
                
                Config.Save(_configPath, _config);
            } 
            catch { }
        }

        private void LoadUrl(string url)
        {
            try
            {
                if (_webview.CoreWebView2 != null)
                    _webview.CoreWebView2.Navigate(url);
            }
            catch { }
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void Load_Click(object sender, RoutedEventArgs e)
        {
            LoadUrl(UrlBox.Text);
        }

        private void Prev_Click(object sender, RoutedEventArgs e)
        {
            try { _actions?.PreviousVideo(); } catch { }
        }

        private void Next_Click(object sender, RoutedEventArgs e)
        {
            try { _actions?.NextVideo(); } catch { }
        }

        private void Settings_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var cfg = Config.Load(_configPath);
                var win = new SettingsWindow(cfg, _configPath, () => { try { _hotkey?.ReloadFromConfig(); } catch { } }) { Owner = this };
                win.ShowDialog();
            }
            catch
            {
                MessageBox.Show("设置窗口打开失败。", "设置", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
    }
}
