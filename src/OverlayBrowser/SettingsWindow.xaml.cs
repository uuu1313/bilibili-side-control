using System;
using System.Windows;

namespace OverlayBrowser
{
    public partial class SettingsWindow : Window
    {
        private readonly Config _config;
        private readonly string _configPath;
        private readonly Action _onConfigChanged;

        public SettingsWindow(Config config, string configPath, Action onConfigChanged)
        {
            InitializeComponent();
            _config = config ?? new Config();
            _configPath = configPath;
            _onConfigChanged = onConfigChanged;
            
            // Initialize toggle state
            AutoFullscreenCheck.IsChecked = _config.AutoFullscreen;
        }

        private void KeyBindings_Click(object sender, RoutedEventArgs e)
        {
            var win = new KeyBindingsWindow(_config, _configPath, _onConfigChanged)
            {
                Owner = this
            };
            win.ShowDialog();
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void AutoFullscreen_Checked(object sender, RoutedEventArgs e)
        {
            _config.AutoFullscreen = true;
            SaveConfig();
        }

        private void AutoFullscreen_Unchecked(object sender, RoutedEventArgs e)
        {
            _config.AutoFullscreen = false;
            SaveConfig();
        }

        private void SaveConfig()
        {
            Config.Save(_configPath, _config);
            _onConfigChanged?.Invoke();
        }

        private void TitleBar_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            DragMove();
        }
    }
}
