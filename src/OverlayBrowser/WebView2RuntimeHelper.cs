using Microsoft.Web.WebView2.Core;
using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows;

namespace OverlayBrowser
{
    public static class WebView2RuntimeHelper
    {
        private const string EvergreenBootstrapperUrl = "https://go.microsoft.com/fwlink/p/?LinkId=2124703";

        public static bool IsRuntimeAvailable()
        {
            try
            {
                _ = CoreWebView2Environment.GetAvailableBrowserVersionString();
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static async Task<bool> EnsureRuntimeAvailableOrPromptInstallAsync(Window owner)
        {
            if (IsRuntimeAvailable()) return true;

            var result = MessageBox.Show(owner,
                "未检测到 Microsoft Edge WebView2 Runtime。\n是否下载安装？（安装后需重启本程序）",
                "缺少 WebView2 Runtime",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result != MessageBoxResult.Yes) return false;

            try
            {
                string installerPath = await DownloadEvergreenBootstrapperAsync();
                Process.Start(new ProcessStartInfo
                {
                    FileName = installerPath,
                    UseShellExecute = true
                });

                MessageBox.Show(owner, "安装程序已启动。安装完成后请重新启动本程序。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return false;
            }
            catch
            {
                try
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = EvergreenBootstrapperUrl,
                        UseShellExecute = true
                    });
                }
                catch { }

                MessageBox.Show(owner, "自动启动安装失败，已尝试打开下载链接。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return false;
            }
        }

        private static async Task<string> DownloadEvergreenBootstrapperAsync()
        {
            using var http = new HttpClient();
            byte[] bytes = await http.GetByteArrayAsync(EvergreenBootstrapperUrl);

            string tempDir = Path.Combine(Path.GetTempPath(), "OverlayBrowser");
            Directory.CreateDirectory(tempDir);
            string path = Path.Combine(tempDir, "MicrosoftEdgeWebview2Setup.exe");
            await File.WriteAllBytesAsync(path, bytes);
            return path;
        }
    }
}
