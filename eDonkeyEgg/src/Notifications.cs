using System;
using eDonkeyEgg.Core;

namespace eDonkeyEgg
{
    /// <summary>
    /// 下载完成通知：统一用托盘气泡（Shell_NotifyIcon 的 NIF_INFO），
    /// 这样 Windows 10 和 Windows 11 上弹出来的样子完全一样；
    /// 点一下气泡会打开主界面。
    /// </summary>
    internal sealed class CompletionNotifier
    {
        public string Mode
        {
            get { return "托盘气泡"; }
        }

        public void Initialize()
        {
            // Windows 11 的系统通知（AppNotification）是通知中心里的横幅，和 Win10 的托盘气泡
            // 不是一回事；这里两条路都走托盘气泡，保证 10 / 11 的观感一致。
            Log.Info("下载完成通知使用托盘气泡（Windows 10 / 11 表现一致）");
        }

        public void Notify(string title, string message, TrayIcon tray)
        {
            if (tray == null)
            {
                Log.Info("托盘不可用，跳过下载完成通知：" + title);
                return;
            }

            tray.ShowBalloon(title, message);
        }
    }
}
