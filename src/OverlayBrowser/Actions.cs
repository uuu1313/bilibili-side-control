using Microsoft.Web.WebView2.Wpf;
using System.Text.Json;

namespace OverlayBrowser
{
    public class Actions
    {
        private readonly WebView2 _wv;
        public Actions(WebView2 wv) { _wv = wv; }

        public void TogglePlayPause()
        {
            string js = "(()=>{const b=document.querySelector('.bpx-player-ctrl-play, .bpx-player-ctrl-pause');if(b){b.click();return;}let v=document.pictureInPictureElement||document.querySelector('.bpx-player-video-wrap video')||document.querySelector('video');if(!v)return;v.paused?v.play():v.pause();})()";
            _wv.CoreWebView2.ExecuteScriptAsync(js);
        }

        public void SeekSeconds(int seconds)
        {
            int steps = Math.Abs(seconds) / 5;
            string key = seconds < 0 ? "ArrowLeft" : "ArrowRight";
            string js = $@"(()=>{{
                // 1) 尝试用键盘事件触发播放器内部逻辑（更稳）
                for(let i=0;i<{steps};i++){{
                    window.dispatchEvent(new KeyboardEvent('keydown',{{key:'{key}',code:'{key}',bubbles:true}}));
                }}
                // 2) 直接修改 video.currentTime 作为兜底
                let v=document.pictureInPictureElement
                    ||document.querySelector('.bpx-player-video-wrap video')
                    ||document.querySelector('video');
                if(!v) return;
                v.currentTime += {seconds};
            }})()";
            _wv.CoreWebView2.ExecuteScriptAsync(js);
        }

        public void PreviousVideo()
        {
            string js = @"(()=> {
                const tryClick = (selectors) => {
                    for (const sel of selectors) {
                        const el = document.querySelector(sel);
                        if (el) { el.click(); return true; }
                    }
                    return false;
                };

                if (tryClick([
                    '.bpx-player-ctrl-btn.bpx-player-ctrl-prev',
                    '.bpx-player-ctrl-prev',
                    '.bilibili-player-video-btn-prev'
                ])) return;

                history.back();
            })()";
            _wv.CoreWebView2.ExecuteScriptAsync(js);
        }

        public void NextVideo()
        {
            string js = @"(()=> {
                const tryClick = (selectors) => {
                    for (const sel of selectors) {
                        const el = document.querySelector(sel);
                        if (el) { el.click(); return true; }
                    }
                    return false;
                };

                if (tryClick([
                    '.bpx-player-ctrl-btn.bpx-player-ctrl-next',
                    '.bpx-player-ctrl-next',
                    '.bilibili-player-video-btn-next'
                ])) return;

                history.forward();
            })()";
            _wv.CoreWebView2.ExecuteScriptAsync(js);
        }
    }
}
