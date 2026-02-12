using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace OverlayBrowser
{
    public partial class KeyBindingsWindow : Window
    {
        private readonly Config _config;
        private readonly string _configPath;
        private readonly Action _onConfigChanged;
        private TextBox _capturingBox;

        public KeyBindingsWindow(Config config, string configPath, Action onConfigChanged)
        {
            InitializeComponent();
            _config = config ?? new Config();
            _configPath = configPath;
            _onConfigChanged = onConfigChanged;
            Render();
            PreviewKeyDown += OnPreviewKeyDown;
        }

        private void Render()
        {
            string toggleKey = HotkeyManager.FormatKeyForDisplay(_config.TogglePlayPauseKey);
            string seekBackKey = HotkeyManager.FormatKeyForDisplay(_config.SeekBackKey);
            string mouseX1Key = HotkeyManager.FormatKeyForDisplay(_config.MouseX1TargetKey);
            string mouseX2Key = HotkeyManager.FormatKeyForDisplay(_config.MouseX2TargetKey);

            ToggleBindingBox.Text = toggleKey;
            SeekBackBindingBox.Text = seekBackKey;
            MouseX1BindingBox.Text = mouseX1Key;
            MouseX2BindingBox.Text = mouseX2Key;
        }

        private void BeginCapture(TextBox box)
        {
            _capturingBox = box;
            if (_capturingBox != null) _capturingBox.Text = "按下一个键...";
        }

        private void BindingBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is TextBox box)
            {
                box.Text = "";
                box.Focus();
                e.Handled = true;
            }
        }

        private void BindingBox_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            if (sender is TextBox tb) BeginCapture(tb);
        }

        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (_capturingBox == null) return;

            Key key = e.Key == Key.System ? e.SystemKey : e.Key;

            if (key == Key.Escape)
            {
                _capturingBox = null;
                Render();
                e.Handled = true;
                return;
            }

            if (key is Key.LeftShift or Key.RightShift
                or Key.LeftCtrl or Key.RightCtrl
                or Key.LeftAlt or Key.RightAlt
                or Key.LWin or Key.RWin)
            {
                e.Handled = true;
                return;
            }

            string keyName = NormalizeKeyName(key);

            if (ReferenceEquals(_capturingBox, ToggleBindingBox))
            {
                _config.TogglePlayPauseKey = keyName;
            }
            else if (ReferenceEquals(_capturingBox, SeekBackBindingBox))
            {
                _config.SeekBackKey = keyName;
            }
            else if (ReferenceEquals(_capturingBox, MouseX1BindingBox))
            {
                _config.MouseX1TargetKey = keyName;
            }
            else if (ReferenceEquals(_capturingBox, MouseX2BindingBox))
            {
                _config.MouseX2TargetKey = keyName;
            }

            _capturingBox = null;

            try
            {
                Config.Save(_configPath, _config);
            }
            catch { }

            try { _onConfigChanged?.Invoke(); } catch { }

            Render();
            e.Handled = true;
        }

        private static string NormalizeKeyName(Key key)
        {
            if (key == Key.Oem3) return "~";
            return key.ToString();
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            DragMove();
        }
    }
}
