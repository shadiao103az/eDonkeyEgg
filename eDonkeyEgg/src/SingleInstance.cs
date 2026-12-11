using System;
using System.IO;
using System.Text;
using System.Threading;
using eDonkeyEgg.Core;
using Microsoft.UI.Dispatching;

namespace eDonkeyEgg
{
    /// <summary>
    /// 单实例控制：第二个进程把命令行参数留给正在运行的实例，并请它把窗口调出来，
    /// 而不是弹一个“已经在运行”的消息框。
    /// </summary>
    internal static class SingleInstance
    {
        private const string MutexName = "Local\\eDonkeyEgg.SingleInstance.v2";
        private const string EventName = "Local\\eDonkeyEgg.Activate.v2";

        private static Mutex _mutex;
        private static EventWaitHandle _activateEvent;

        /// <summary>尝试成为唯一实例；返回 false 表示已有实例在运行。</summary>
        public static bool TryAcquire()
        {
            bool created = false;
            try
            {
                _mutex = new Mutex(true, MutexName, out created);
            }
            catch
            {
                created = true;
            }
            if (!created) return false;

            try
            {
                _activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, EventName);
            }
            catch (Exception ex)
            {
                Log.Error("创建激活事件失败", ex);
            }
            return true;
        }

        /// <summary>已有实例在运行时调用：转发参数并唤醒它。</summary>
        public static void SignalExisting(string[] args)
        {
            try
            {
                if (args != null && args.Length > 0)
                {
                    AppPaths.Ensure();
                    File.WriteAllLines(AppPaths.PendingArgsFile, args, Encoding.UTF8);
                }
            }
            catch (Exception ex)
            {
                Log.Error("写入待处理参数失败", ex);
            }

            try
            {
                EventWaitHandle handle;
                if (EventWaitHandle.TryOpenExisting(EventName, out handle))
                {
                    using (handle)
                    {
                        handle.Set();
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error("唤醒已有实例失败", ex);
            }
        }

        /// <summary>在后台线程监听唤醒信号，收到后在 UI 线程回调。</summary>
        public static void Listen(DispatcherQueue queue, Action<string[]> onActivate)
        {
            EventWaitHandle handle = _activateEvent;
            if (handle == null || queue == null) return;
            Thread thread = new Thread(() =>
            {
                while (true)
                {
                    try
                    {
                        handle.WaitOne();
                    }
                    catch
                    {
                        return;
                    }
                    string[] args = TakePendingArgs();
                    queue.TryEnqueue(() =>
                    {
                        if (onActivate != null) onActivate(args);
                    });
                }
            });
            thread.IsBackground = true;
            thread.Name = "eDonkeyEgg.Activate";
            thread.Start();
        }

        private static string[] TakePendingArgs()
        {
            try
            {
                string file = AppPaths.PendingArgsFile;
                if (!File.Exists(file)) return Array.Empty<string>();
                string[] lines = File.ReadAllLines(file, Encoding.UTF8);
                File.Delete(file);
                return lines;
            }
            catch
            {
                return Array.Empty<string>();
            }
        }
    }
}
