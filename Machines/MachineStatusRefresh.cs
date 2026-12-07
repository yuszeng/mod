using System;
using System.Collections.Generic;

namespace MyFirstMod.Machines
{
    /// <summary>
    /// 机器窗口状态文本的“读档后统一刷新”登记处（造纸机 / 调墨机 / 印钞机 / 打包机共用）。
    ///
    /// 为什么不能在 <c>machine.onLoaded</c> 里刷新：onLoaded 发生在 <c>SaveManager.DecodeNodes</c> 期间，
    /// 此时创建/销毁物品会干扰它正在重建的物品树（实测表现为“子物品读不回来”）。
    /// 而状态预演（判断输出区放不放得下）需要临时造一个探测物品，
    /// 所以必须推迟到 <c>ModHook.OnGameLoadedLate</c>。
    /// </summary>
    internal static class MachineStatusRefresh
    {
        /// <summary>一条待刷新记录：刷新动作 + 存活判定（机器被卖掉后要能剔除）。</summary>
        private sealed class Entry
        {
            public Action Refresh;
            public Func<bool> IsAlive;
        }

        private static readonly List<Entry> entries = new List<Entry>();
        private static bool hooked;

        /// <summary>登记一台机器的刷新动作。同一台机器只登记一次。</summary>
        /// <param name="refresh">读档完成后要执行的动作（内部应自行兜住异常）。</param>
        /// <param name="isAlive">机器是否还存活：返回 false 时会被移出名单。</param>
        public static void Register(Action refresh, Func<bool> isAlive)
        {
            if (refresh == null || isAlive == null)
            {
                return;
            }

            if (!hooked)
            {
                hooked = true;
                ModHook.OnGameLoadedLate += RefreshAll;
            }

            entries.Add(new Entry { Refresh = refresh, IsAlive = isAlive });
        }

        /// <summary>机器被销毁时注销，避免静态名单一直持有已销毁对象。</summary>
        public static void Unregister(Action refresh)
        {
            if (refresh == null)
            {
                return;
            }

            for (int index = entries.Count - 1; index >= 0; index--)
            {
                if (entries[index].Refresh == refresh)
                {
                    entries.RemoveAt(index);
                }
            }
        }

        /// <summary>模组卸载时注销静态事件并清空名单。</summary>
        internal static void Shutdown()
        {
            if (!hooked)
            {
                return;
            }

            hooked = false;
            ModHook.OnGameLoadedLate -= RefreshAll;
            entries.Clear();
        }

        private static void RefreshAll()
        {
            for (int index = entries.Count - 1; index >= 0; index--)
            {
                Entry entry = entries[index];
                if (!IsAlive(entry))
                {
                    entries.RemoveAt(index);
                    continue;
                }

                try
                {
                    entry.Refresh();
                }
                catch (Exception exception)
                {
                    // 单台机器刷新失败不该影响其它机器，更不能中断读档后的回调链
                    ModEntry.Instance?.Log?.Warning("读档后刷新机器状态失败: " + exception.Message);
                }
            }
        }

        /// <summary>Unity 的 == null 能识别已销毁对象，不要写成 (object)x == null（那样恒为真）。</summary>
        private static bool IsAlive(Entry entry)
        {
            try
            {
                return entry.IsAlive();
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
