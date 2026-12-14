using System;
using System.IO;
using System.Globalization;
using System.Web.Script.Serialization;

class Progress
{
    public string flowchartPrefabName { get; set; }
    public bool isDailyUndergoing { get; set; }
    public bool isInDailyInsert { get; set; }
    public bool ended { get; set; }
    public bool choice { get; set; }
    public bool radioPlaying { get; set; }
    public bool warningAniIsOn { get; set; }
    public double? o2Percent { get; set; }
    public int heartRateBaseNum { get; set; }
    public string commandToContinueTime { get; set; }

    static DateTime stamp;
    static string source;
    static Progress cached;
    public static string Status, Action, Detail;
    public static bool Online;
    public static string Stage;
    public static void Refresh(string home, string save)
    {
        string live = Path.Combine(home, "live.json");
        bool online = DateTime.UtcNow - File.GetLastWriteTimeUtc(live) < TimeSpan.FromSeconds(15);
        string path = online ? live : save;
        var modified = File.GetLastWriteTimeUtc(path);
        if (path != source || stamp != modified) {
            var data = File.Exists(path) ? new JavaScriptSerializer { MaxJsonLength = 16777216 }
                .Deserialize<Progress>(File.ReadAllText(path)) : null;
            cached = data;
            source = path;
            stamp = modified;
        }
        Online=online;
        Action = Status = Detail = null;
        Stage="early";
        if (cached != null && !string.IsNullOrWhiteSpace(cached.flowchartPrefabName)) cached.Resolve(online);
    }

    void Resolve(bool online)
    {
        string id = flowchartPrefabName.ToLowerInvariant().Replace("(clone)", "").Trim();
        if (id == "blank") return;
        bool daily = id.StartsWith("daily_") || isDailyUndergoing;
        Stage=daily ? "daily" : id.StartsWith("1-") || id=="first wake" ? "early" : "familiar";
        string activity=null, activityName=null;
        switch (id) {
            case "daily_2_factory": activity="factory"; activityName="工厂见闻"; break;
            case "daily_2_hospital": activity="hospital"; activityName="医院见闻"; break;
            case "daily_2_tv": activity="tv"; activityName="看电视"; break;
            case "mid-autumn_festival": activity="festival"; activityName="中秋特别通讯"; break;
        }
        bool special = isInDailyInsert || activity!=null;
        string phase = special ? "特别事件" : id.StartsWith("dlc_") ? "番外通讯" :
            daily ? "日常通讯" : id=="first wake" ? "初次联络" :
            id.StartsWith("re") ? "重新联络" : "主线通讯";
        string label = phase;
        DateTime until;
        bool timed = DateTime.TryParse(commandToContinueTime, CultureInfo.InvariantCulture, DateTimeStyles.None, out until)
            && until.Year < 9999 && until > DateTime.Now;
        if ((online && ended) || id=="end") {
            Action="end"; label="通讯结束";
        }
        else if (warningAniIsOn || id.StartsWith("o2runout") || (!daily && o2Percent.HasValue && o2Percent.Value <= .10)) {
            Action="alert"; label=warningAniIsOn ? "设备警报" : "氧气不足";
            if (online && choice) label+=" · 等你回复";
        }
        else if (online && choice) { Action="reply"; label="等你回复"; }
        else if (heartRateBaseNum >= 105 && !daily) { Action="tense"; label="心率偏高"; }
        else if (timed) {
            Action="wait";
            var remaining=until-DateTime.Now;
            label="等待通讯 · "+ (remaining.TotalHours >= 1 ? (int)remaining.TotalHours+"时" : "") + remaining.Minutes+"分"+remaining.Seconds+"秒";
        }
        else if (activity!=null) { Action=activity; label=activityName; }
        else if (special) Action="event";
        else if (online && radioPlaying) { Action="radio"; label="收听广播"; }
        else if (daily) Action="daily";
        else if (id.StartsWith("dlc_")) Action="dlc";
        if (online && radioPlaying && Action=="wait") {
            Action="radio";
            label=label.Replace("等待通讯","收听广播");
        }
        Status=label;
        Detail=(online ? "实时" : "最近存档")+" · "+phase+" · "+flowchartPrefabName;
    }
}
