using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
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

                // Address Sync & Auto Fullscreen
                _webview.NavigationCompleted += (s, args) =>
                {
                    if (args.IsSuccess) InjectScripts();
                };
                
                _webview.SourceChanged += (s, args) => 
                {
                    try { UrlBox.Text = _webview.Source.ToString(); } catch {}
                    // Removed InjectScripts() from here to prevent re-triggering auto-fullscreen
                    // when switching videos in a playlist (which are handled by SPA navigation).
                    // Bilibili keeps fullscreen state between videos, so we only need to trigger once on initial load.
                };
            };
            this.Closed += MainWindow_Closed;
        }

        private async void InjectScripts()
         {
              try 
              { 
                  if (!_webview.Source.Host.Contains("bilibili.com")) return;
 
                  // Script for Auto Fullscreen (Delayed Start + Single Execution)
                  string script = $@"
                      (function() {{
                          // 1. Prevent multiple scripts from running
                          if (window.overlayAutoFullTimer) clearTimeout(window.overlayAutoFullTimer);
                          if (window.overlayAutoFullInterval) clearInterval(window.overlayAutoFullInterval);

                          var autoFull = {_config.AutoFullscreen.ToString().ToLower()};
                          if (!autoFull) return;

                          // 2. Wait 1 second before starting to poll (Let Bilibili initialize)
                          window.overlayAutoFullTimer = setTimeout(function() {{
                              var attempts = 0;
                              var maxAttempts = 50; // 5 seconds
                              
                              window.overlayAutoFullInterval = setInterval(function() {{
                                  attempts++;
                                  var btn = document.querySelector('.bpx-player-ctrl-web') || document.querySelector('[aria-label=""网页全屏""]');
                                  
                                  if (btn) {{
                                      var player = document.querySelector('#bilibili-player') || document.querySelector('.bpx-player-container');
                                      // Only click if NOT already fullscreen
                                      if (player && !player.classList.contains('bpx-state-web-fullscreen')) {{
                                          btn.click();
                                      }}
                                      // Stop immediately after finding & acting
                                      clearInterval(window.overlayAutoFullInterval);
                                      window.overlayAutoFullInterval = null;
                                  }} else if (attempts >= maxAttempts) {{
                                      clearInterval(window.overlayAutoFullInterval);
                                      window.overlayAutoFullInterval = null;
                                  }}
                              }}, 100);
                          }}, 1000); // 1000ms Startup Delay
                      }})();
                  ";
                  await _webview.CoreWebView2.ExecuteScriptAsync(script);
              } 
              catch {}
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

        private void Maximize_Click(object sender, RoutedEventArgs e)
        {
            if (WindowState == WindowState.Maximized)
            {
                WindowState = WindowState.Normal;
                MaximizeBtn.Content = "□";
                
                // 还原时：如果开启了自动化全屏，则进入全屏
                if (_config.AutoFullscreen)
                {
                    // enter=true: 期望进入全屏
                    ToggleWebpageFullscreen(enter: true);
                }
            }
            else
            {
                WindowState = WindowState.Maximized;
                MaximizeBtn.Content = "❐";
                
                // 最大化时：如果开启了自动化全屏，则退出全屏
                if (_config.AutoFullscreen)
                {
                    // enter=false: 期望退出全屏
                    ToggleWebpageFullscreen(enter: false);
                }
            }
        }

        private async void ToggleWebpageFullscreen(bool enter)
        {
            if (_webview.CoreWebView2 == null) return;
            try
            {
                // 通用脚本：检测 B站播放器状态并切换
                // enter=true: 只有当当前不是全屏时才点击 (期望进入)
                // enter=false: 只有当当前是全屏时才点击 (期望退出)
                string script = $@"
                    (function() {{
                        var btn = document.querySelector('.bpx-player-ctrl-web') || document.querySelector('[aria-label=""网页全屏""]');
                        if (btn) {{
                            var player = document.querySelector('#bilibili-player') || document.querySelector('.bpx-player-container');
                            if (player) {{
                                var isFullscreen = player.classList.contains('bpx-state-web-fullscreen');
                                var shouldEnter = {enter.ToString().ToLower()};
                                
                                // 如果当前状态 != 期望状态，则点击按钮切换
                                if (isFullscreen !== shouldEnter) {{
                                    btn.click();
                                }}
                            }}
                        }}
                    }})();
                ";
                await _webview.CoreWebView2.ExecuteScriptAsync(script);
            }
            catch { }
        }

        private void Minimize_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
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

        private void Favorite_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_webview.CoreWebView2 == null) return;
                string title = _webview.CoreWebView2.DocumentTitle;
                string url = _webview.CoreWebView2.Source;
                if (string.IsNullOrEmpty(title)) title = url;

                _config.Favorites.Add(new FavoriteItem { Title = title, Url = url });
                Config.Save(_configPath, _config);
                
                MessageBox.Show("已添加到收藏夹！", "收藏", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("收藏失败: " + ex.Message);
            }
        }

        private void FavoritesList_Click(object sender, RoutedEventArgs e)
        {
            FavoritesPopup.IsOpen = !FavoritesPopup.IsOpen;
            if (FavoritesPopup.IsOpen)
            {
                FavoritesListBox.ItemsSource = null;
                FavoritesListBox.ItemsSource = _config.Favorites;
            }
        }

        private void DeleteFavorite_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.DataContext is FavoriteItem item)
            {
                _config.Favorites.Remove(item);
                Config.Save(_configPath, _config);
                
                FavoritesListBox.ItemsSource = null;
                FavoritesListBox.ItemsSource = _config.Favorites;
            }
        }

        private void NavigateFavorite_Click(object sender, MouseButtonEventArgs e)
        {
            if (sender is TextBlock tb && tb.DataContext is FavoriteItem item)
            {
                LoadUrl(item.Url);
                FavoritesPopup.IsOpen = false;
            }
        }

        private void UrlBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                LoadUrl(UrlBox.Text);
            }
        }
    }
}
