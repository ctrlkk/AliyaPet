using System;
using System.IO;
using BepInEx;
using HarmonyLib;

[BepInPlugin("local.aliya.pet", "Aliya Pet", "0.1.0")]
public class Bridge : BaseUnityPlugin
{
    static readonly object Gate = new object();
    static long last;
    static string exe, queue;
    static BepInEx.Logging.ManualLogSource log;

    void Awake()
    {
        log = Logger;
        exe = Path.Combine(Paths.GameRootPath, "AliyaPet", "AliyaPet.exe");
        queue = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AliyaPet", "queue");
        var h = new Harmony("local.aliya.pet");
        var type = AccessTools.TypeByName("YuzeToolkit.WinNotifications");
        try {
            Hook(h, type, "RemoveAllNotifications", "Clear");
            Hook(h, type, "AddNotification", "Send");
            Hook(h, type, "ScheduleNotification", "Schedule");
            StartPet();
            Logger.LogInfo("Pet notification bridge ready");
        } catch (Exception e) { Logger.LogError(e); }
    }

    static void Hook(Harmony h, Type type, string name, string handler)
    {
        h.Patch(AccessTools.Method(type, name), new HarmonyMethod(typeof(Bridge), handler));
    }

    static void StartPet()
    {
        using (var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe) {
            UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe)
        })) { if (p == null) throw new IOException("Pet did not start"); }
    }

    static bool Send(string __1) { return Schedule(__1, TimeSpan.Zero); }
    static void Clear() { Write(null, TimeSpan.Zero); } // also clear legacy Windows reminders
    static bool Schedule(string __1, TimeSpan __2) { return !Write(__1 ?? "", __2); }

    static bool Write(string text, TimeSpan delay)
    {
        lock (Gate) {
            try {
                Directory.CreateDirectory(queue);
                StartPet();
                var now = DateTime.UtcNow;
                last = Math.Max(last + 1, now.Ticks);
                var id = last.ToString("D19") + "-" + Guid.NewGuid().ToString("N");
                var path = Path.Combine(queue, id);
                var data = text == null ? "clear" : now.Add(delay).Ticks + "\n" + text;
                File.WriteAllText(path + ".tmp", data);
                File.Move(path + ".tmp", path + ".msg");
                return true;
            } catch (Exception e) { log.LogWarning(e); return false; }
        }
    }
}
