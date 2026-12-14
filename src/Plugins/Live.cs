using System;
using System.IO;
using BepInEx;
using Newtonsoft.Json;

[BepInPlugin("local.aliya.progress", "Aliya Progress", "0.4.0")]
public class Live : BaseUnityPlugin
{
    readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
    long next, heartbeat;
    string previous, file;
    bool warned;

    void Awake()
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AliyaPet");
        Directory.CreateDirectory(dir);
        file = Path.Combine(dir, "live.json");
    }

    void Update()
    {
        long now = clock.ElapsedMilliseconds;
        if (now < next) return;
        next = now + 1000;
        try { Sample(now); }
        catch (Exception e) {
            if (!warned) Logger.LogWarning("Progress unavailable: " + e.GetType().Name);
            warned = true;
        }
    }

    void Sample(long now)
    {
        var game = GameMgr.GetInstance();
        if (!game || !game.GameLoadOver) return;
        var flow = FlowchartMgr.GetInstance();
        var ui = GameUI.MainUI.GetInstance();
        var time = TimeMgr.GetInstance();
        var daily = DailyPartMgr.GetInstance();
        var res = PlayerResMgr.GetInstance();
        var controls = PlayerInteractMgr.GetInstance();
        var audio = AudioMgr.GetInstance();
        if (!flow || !ui || !time || !res || !daily || string.IsNullOrEmpty(flow.NowFlowchartName)) return;
        var data = JsonConvert.SerializeObject(new {
            flowchartPrefabName = flow.NowFlowchartName,
            isDailyUndergoing = daily.DailyIsUndergoing,
            isInDailyInsert = daily.IsInDailyInsert,
            ended = game.CancelSave,
            choice = ui.PlayerChoiceWindow != null && ui.PlayerChoiceWindow.childCount > 0,
            warningAniIsOn = ui.WarningAni != null && ui.WarningAni.AniIsOn,
            radioPlaying = controls && audio && controls.RadioIsOpen && audio.RadioVolume > 0 &&
                audio.AllRadioAudioModifyVolumePercent > 0 && audio.RadioMusicModifyVolumePercent > .05f,
            commandToContinueTime = time.WaitTimeCheckingIsOn ? time.CommandContinueTime.ToString("s") : "",
            heartRateBaseNum = res.HeartRate >= 105 ? 105 : 0,
            o2Percent = Math.Round(res.O2Percent, 2)
        });
        if (data == previous && now < heartbeat) return;
        File.WriteAllText(file + ".tmp", data);
        if (File.Exists(file)) File.Replace(file + ".tmp", file, null);
        else File.Move(file + ".tmp", file);
        if (previous == null) Logger.LogInfo("Progress sync ready");
        previous = data;
        heartbeat = now + 5000;
    }

    void OnApplicationQuit()
    {
        try { if (file != null) File.Delete(file); } catch (IOException) {}
    }
}
