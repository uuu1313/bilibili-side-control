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
    }
}
