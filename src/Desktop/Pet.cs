using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Collections.Generic;
using System.Web.Script.Serialization;

class PetApp
{
    static readonly string root = AppDomain.CurrentDomain.BaseDirectory;
    static string home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AliyaPet");
    static string queue, position;
    static Window window;
    static FrameworkElement pet, bubble, dot;
    static TextBlock message;
    static DateTime hide;
    static readonly Stopwatch clock = Stopwatch.StartNew();
    static long nextScan;
    static string latest;
    static int unread;
    static Conversation conversation;
    static bool showingLine, latestIsLine;
    static long advanceAt, nextLineScan;
    static bool dragging;
    static readonly Touch gesture=new Touch();
    static long patUntil,lastPat=-30000;
    static string reaction,pressPose,patContext;
    static bool previousClick;
    static string Context() { return forced ?? (linked ? Progress.Action : null); }
    static readonly Routine routine=new Routine();
    static long waveUntil;

    // The status bar follows the game continuously; the sprite reacts only in short beats.
    sealed class Routine
    {
        string state, pose;
        long next;
        bool settled;
        long lastAlarm=-60000;

        public string At(string action,long ms)
        {
            bool changed=pose==null || state!=action;
            if (!changed && ms<next) return pose;
            state=action;
            if (changed) {
                settled=false;
                switch (action) {
                    case "alert": case "tense": case "hospital":
                        if (ms-lastAlarm<20000) return Hold("patComfort",ms,4,7);
                        lastAlarm=ms;
                        return Hold(action,ms,3,5);
                    case "reply": return Hold(action,ms,4,6);
                    case "event": case "festival": case "factory": case "dlc":
                        return Hold(action,ms,3,5);
                    case "end": return Hold(action,ms,5,7);
                    case "radio": return Hold(action,ms,8,14);
                    case "wait": case "daily": case "tv": return Hold(action,ms,10,18);
                    default: return Hold("idle",ms,23,43);
                }
            }
            if (action=="end") return Hold("sleep",ms,60,90);
            if (action=="alert" || action=="tense" || action=="hospital") {
                if (!settled && pose!="patComfort") {
                    settled=true;
                    return Hold("patComfort",ms,4,7);
                }
                settled=true;
                if (pose!="idle") return Hold("idle",ms,23,44);
                return Hold(random.Next(3)==0 ? "tense" : "patComfort",ms,3,5);
            }
            if (action=="reply") {
                if (pose=="reply") return Hold("idle",ms,18,32);
                if (pose=="idle") return Hold("sit",ms,12,24);
                return Hold("reply",ms,2,4);
            }
            if (action=="radio") {
                if (pose=="radio") return Hold(random.Next(2)==0 ? "idle" : "sit",ms,15,30);
                return Hold("radio",ms,7,12);
            }
            if (pose!="idle") return Hold("idle",ms,22,45);
            if (action=="wait" || action=="daily" || action=="tv") return Hold(action,ms,12,25);
            return random.Next(4)==0 ? Hold("float",ms,4,7) : Hold("sit",ms,12,24);
        }

        string Hold(string name,long ms,int min,int max)
        {
            next=ms+random.Next(min*1000,max*1000+1);
            return pose=name;
        }
    }

    static void Pat(long ms)
    {
        string context=Context();
        string stage=linked && forced==null ? Progress.Stage : "early";
        string pose=pressPose=="sleep" && context!="alert" && context!="end" ? "sleep" : context ?? pressPose;
        reaction=Touch.Reaction(pose,stage,ms-lastPat<12000 && patContext==context);
        if (reaction==null || bubble.IsVisible) return;
        patContext=context;
        lastPat=ms;
        clickUntil=0;
        patUntil=ms+2600;
        aside.Visibility=Visibility.Collapsed;
        if (reaction!="patComfort" && reaction!="patSleep" && pose!="reply") Chatter(reaction,ms);
    }
    static PetSkin skin;
    static long clickUntil;
    static string forced;
    static string forcedLabel;
    static string choice;
    static readonly string save=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        "AppData","LocalLow","DefaultCompany","Aliya","PlayerData.json");
    static bool linked=true;
    static Border bar;
    static TextBlock status;
    static System.Windows.Shapes.Path pulse;
    static readonly Brush warning=new SolidColorBrush(Color.FromRgb(220,163,83));
    static readonly Brush signal=new SolidColorBrush(Color.FromRgb(137,177,132));
    static FrameworkElement aside;
    static TextBlock asideText;
    static readonly Random random=new Random();
    static bool chatEnabled;
    static long nextAside=25000, asideUntil, nextTap;
    static string asidePose;
    static readonly string dialogue=Path.Combine(root,"dialogue.zh-CN.json");
    static DateTime dialogueStamp;
    static Dialogue book;
    static readonly Dictionary<string,string> lastLines=new Dictionary<string,string>();
    public class Dialogue {
        public Dictionary<string,Scene> scenes {get;set;}
        public string[] silent {get;set;}
    }
    public class Scene { public string[] lines {get;set;} }

    static bool Quiet(long ms)
    {
        return !chatEnabled || unread!=0 || bubble.IsVisible || sleeping || dragging ||
            (linked && Progress.Action!=null && Array.IndexOf(book.silent,Progress.Action)>=0) ||
            Array.IndexOf(book.silent,Pose(ms))>=0;
    }

    static void Chatter(string key,long ms)
    {
        if (!chatEnabled || ms<nextTap || unread!=0 || bubble.IsVisible) return;
        try {
            var stamp=File.GetLastWriteTimeUtc(dialogue);
            if (book==null || stamp!=dialogueStamp) {
                var updated=new JavaScriptSerializer().Deserialize<Dialogue>(File.ReadAllText(dialogue));
                if (updated==null || updated.scenes==null || updated.silent==null) return;
                book=updated;
                dialogueStamp=stamp;
            }
        } catch (Exception) { return; }
        Scene scene;
        if (Quiet(ms) || !book.scenes.TryGetValue(key,out scene) || scene==null || scene.lines==null) return;
        var lines=new List<string>();
        foreach (string line in scene.lines)
            if (!string.IsNullOrWhiteSpace(line) && !lines.Contains(line)) lines.Add(line);
        string lastLine;
        if (lines.Count>1 && lastLines.TryGetValue(key,out lastLine)) lines.Remove(lastLine);
        if (lines.Count==0) return;
        asideText.Text=lastLines[key]=lines[random.Next(lines.Count)];
        aside.Visibility=Visibility.Visible;
        asidePose=key;
        asideUntil=ms+6000;
        nextTap=ms+8000;
        nextAside=ms+random.Next(480,841)*1000;
    }

    static void UpdateProgress()
    {
        if (forced!=null) {
            bar.Visibility=Visibility.Visible;
            bar.ToolTip="右键 → 动作 → 自动，恢复进度联动";
            status.Text=forcedLabel;
            pulse.Stroke=Brushes.DarkGray;
            status.Foreground=Brushes.Gainsboro;
            return;
        }
        bar.Visibility=Visibility.Collapsed;
        if (!linked) return;
        try { Progress.Refresh(home,save); }
        catch (Exception) { Progress.Action=null; return; }
        if (Progress.Status==null) return;
        status.Text=Progress.Status;
        bar.ToolTip=Progress.Detail;
        bool urgent=Progress.Action=="alert" || Progress.Action=="tense";
        status.Foreground=urgent ? warning : Brushes.Gainsboro;
        pulse.Stroke=urgent ? warning : Progress.Online ? signal : Brushes.Silver;
        bar.Visibility=Visibility.Visible;
    }
    static readonly string skins = Path.Combine(root,"skins");

    [StructLayout(LayoutKind.Sequential)]
    struct LastInput { public uint size, tick; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput info);
    static bool sleeping;

    static void SelectSkin(string path)
    {
        try {
            skin = new PetSkin((Image)window.FindName("Skin"),path);
            ((UIElement)window.FindName("Art")).Visibility=Visibility.Hidden;
            File.WriteAllText(choice,Path.GetFileName(path));
        } catch (Exception) { Show("皮肤加载失败，请检查待机图和帧数。"); }
    }

    static string Pose(long ms)
    {
        string action=linked ? Progress.Action : null;
        string background=routine.At(action,ms);
        if (dragging) return "drag";
        if (reaction!=null && ms<patUntil && patContext==Context() && !bubble.IsVisible) return reaction;
        if (forced==null && (action=="alert" || action=="end" || action=="tense" || action=="hospital")) return background;
        if (ms<clickUntil) return "click";
        if (bubble.IsVisible && ms<waveUntil) return "message";
        if (forced!=null) return forced;
        if (sleeping && !bubble.IsVisible) return "sleep";
        return background;
    }

    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr handle, int command);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr handle);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr handle);

    static void OpenGame()
    {
        foreach (var p in Process.GetProcessesByName("Aliya")) using (p) {
            var h = p.MainWindowHandle;
            if (h != IntPtr.Zero) {
                if (IsIconic(h)) ShowWindow(h, 9);
                SetForegroundWindow(h);
                Reset();
                return;
            }
        }
        try { Process.Start("steam://rungameid/2704110"); Reset(); }
        catch (Exception) { Show("无法打开 Steam，请手动启动游戏。"); }
    }

    static void Reset()
    {
        if (conversation!=null) conversation.Dismiss();
        showingLine=latestIsLine=false;
        message.Text="";
        bubble.ToolTip=null;
        unread = 0;
        latest = null;
        bubble.Visibility = Visibility.Collapsed;
        dot.Visibility = Visibility.Hidden;
    }

    static void Show(string text)
    {
        showingLine=false;
        patUntil=0;
        waveUntil=clock.ElapsedMilliseconds+2400;
        aside.Visibility=Visibility.Collapsed;
        nextAside=clock.ElapsedMilliseconds+480000;
        message.Text = text;
        bubble.ToolTip = text.Length>42 || text.Split('\n').Length>3 ? text : null;
        bubble.Visibility = Visibility.Visible;
        hide = DateTime.UtcNow.AddSeconds(15);
    }

    static void SyncLines(long ms)
    {
        if (conversation==null) return;
        int added=0;
        try {
            added=conversation.Refresh(save);
            if (conversation.Interrupted && latestIsLine) {
                latest=null;
                unread=0;
                dot.Visibility=Visibility.Hidden;
                latestIsLine=false;
                if (showingLine) {
                    showingLine=false;
                    bubble.Visibility=Visibility.Collapsed;
                    message.Text="";
                    bubble.ToolTip=null;
                }
            }
            unread+=added;
        }
        catch (IOException) {}
        catch (UnauthorizedAccessException) {}
        catch (ArgumentException) {}
        catch (InvalidOperationException) {}
        if (conversation.Pending==0 || (added==0 && showingLine && bubble.IsVisible && (ms<advanceAt || bubble.IsMouseOver))) return;
        bool continuing=showingLine && bubble.IsVisible;
        latest=conversation.Next();
        Show(latest);
        showingLine=latestIsLine=true;
        if (continuing) waveUntil=0;
        advanceAt=ms+Math.Min(4200,1200+latest.Length*75);
        dot.Visibility=Visibility.Visible;
    }

    static void Scan()
    {
        var files = Directory.GetFiles(queue, "*.msg");
        Array.Sort(files, StringComparer.Ordinal);
        // Apply cancellation before delivering anything overdue after sleep.
        int start = 0;
        for (int i = files.Length - 1; i >= 0; i--) {
            if (File.ReadAllText(files[i]) != "clear") continue;
            for (int j = 0; j <= i; j++) File.Delete(files[j]);
            start = i + 1;
            break;
        }
        for (int i = start; i < files.Length; i++) {
            var data = File.ReadAllText(files[i]);
            int split = data.IndexOf('\n');
            long due;
            if (split < 0 || !long.TryParse(data.Substring(0, split), out due) || due > DateTime.UtcNow.Ticks) continue;
            string body = data.Substring(split + 1).Trim();
            if (conversation!=null && (conversation.Pending>0 || (showingLine && bubble.IsVisible))) {
                // A generic instant toast should not appear after its actual dialogue.
                long created;
                if (long.TryParse(Path.GetFileName(files[i]).Split('-')[0],out created) &&
                    Math.Abs((double)due-created)<TimeSpan.TicksPerSecond) File.Delete(files[i]);
                continue;
            }
            File.Delete(files[i]);
            latestIsLine=false;
            latest = string.IsNullOrEmpty(body) ? "收到一条新消息！" : body;
            unread++;
            dot.Visibility = Visibility.Visible;
            Show(latest);
        }
    }

    static void MenuItem(ContextMenu menu, string title, Action action)
    {
        var item = new MenuItem { Header = title };
        item.Click += delegate { action(); };
        menu.Items.Add(item);
    }

    static void Place(double x, double y)
    {
        var area = SystemParameters.WorkArea;
        window.Left = Math.Max(area.Left, Math.Min(x, area.Right - window.Width));
        window.Top = Math.Max(area.Top, Math.Min(y, area.Bottom - window.Height));
    }

    [STAThread]
    static int Main(string[] args)
    {
        bool test = args.Length > 0 && args[0] == "--test";
        bool owner;
        using (var mutex = new Mutex(true, test ? "AliyaPetTest" : "AliyaPetDesktop", out owner)) {
            if (!owner) return 0;
            if (test) home = Path.Combine(Path.GetTempPath(), "PetTest-" + Guid.NewGuid());
            Directory.CreateDirectory(home);
            queue = Directory.CreateDirectory(Path.Combine(home, "queue")).FullName;
            position = Path.Combine(home, "position");
            var app = new Application();
            using (var stream = File.OpenRead(Path.Combine(root, "Pet.xaml")))
                window = (Window)XamlReader.Load(stream);
            app.Resources=window.Resources;
            pet = (FrameworkElement)window.FindName("Pet");
            dot = (FrameworkElement)window.FindName("Dot");
            bubble = (FrameworkElement)window.FindName("Bubble");
            message = (TextBlock)window.FindName("Message");
            pulse=(System.Windows.Shapes.Path)window.FindName("Pulse");
            aside=(FrameworkElement)window.FindName("Aside");
            asideText=(TextBlock)window.FindName("AsideText");
            aside.MouseLeftButtonUp+=delegate { aside.Visibility=Visibility.Collapsed; };
            string muted=Path.Combine(home,"chatter.disabled");
            chatEnabled=!File.Exists(muted);
            bar=(Border)window.FindName("StatusBar");
            status=(TextBlock)window.FindName("StatusText");
            string disabled=Path.Combine(home,"progress.disabled");
            linked=!File.Exists(disabled);
            var eyes = (System.Windows.Shapes.Path)window.FindName("Eyes");
            var normal = eyes.Data;
            var blink = Geometry.Parse("M50,61 L56,61 M84,61 L90,61");
            choice=Path.Combine(home,"skin");
            string png = Path.Combine(root, "pet.png");
            string selected=File.Exists(choice)?Path.GetFileName(File.ReadAllText(choice)):"Aliya";
            string folder=Path.Combine(skins,selected);
            SelectSkin(File.Exists(png) && (!File.Exists(choice) || selected=="pet.png") ? png :
                Directory.Exists(folder) ? folder : Path.Combine(skins,"Aliya"));
            if (skin==null && selected!="Aliya") SelectSkin(Path.Combine(skins,"Aliya"));
            Place(double.MaxValue, double.MaxValue);
            if (File.Exists(position)) {
                var coords = File.ReadAllLines(position);
                double x, y;
                if (coords.Length == 2 && double.TryParse(coords[0], out x) && double.TryParse(coords[1], out y)) Place(x, y);
            }
            Point origin=new Point(), initial=new Point();
            pet.MouseLeftButtonDown += (s,e) => {
                if (e.ClickCount == 2 && previousClick) { previousClick=false; OpenGame(); return; }
                previousClick=false;
                pressPose=Pose(clock.ElapsedMilliseconds);
                gesture.Begin(e.GetPosition(pet),pressPose);
                origin=window.PointToScreen(e.GetPosition(window));
                initial=new Point(window.Left,window.Top);
                pet.CaptureMouse();
            };
            pet.MouseMove += (s,e) => {
                if (!pet.IsMouseCaptured) return;
                var delta=window.PointToScreen(e.GetPosition(window))-origin;
                var diff=PresentationSource.FromVisual(window).CompositionTarget.TransformFromDevice.Transform(delta);
                bool wasStroking=gesture.Stroking;
                gesture.Move(diff);
                if (gesture.Stroking) {
                    long ms=clock.ElapsedMilliseconds;
                    if (!wasStroking) Pat(ms);
                    if (skin!=null) skin.StrokeLean=gesture.Lean;
                    if (reaction!=null && patUntil>ms) patUntil=ms+2200;
                    return;
                }
                if (!gesture.Moving) return;
                dragging=true;
                patUntil=clickUntil=0;
                window.Left=initial.X+diff.X;
                window.Top=initial.Y+diff.Y;
            };
            pet.LostMouseCapture += delegate {
                if (skin!=null) {
                    skin.StrokeLean=0;
                    if (dragging) skin.Drop(clock.ElapsedMilliseconds);
                }
                dragging=false;
            };
            pet.MouseLeftButtonUp += (s,e) => {
                if (!pet.IsMouseCaptured) return;
                bool moved=dragging;
                pet.ReleaseMouseCapture();
                dragging = false;
                long restStart=clock.ElapsedMilliseconds;
                if (gesture.Stroking || (!moved && gesture.Moved)) return;
                if (moved) {
                    File.WriteAllLines(position, new [] { window.Left.ToString(), window.Top.ToString() });
                    Chatter("drop",restStart);
                }
                else {
                    previousClick=true;
                    patUntil=0;
                    if (latest==null) Chatter("click",restStart);
                    clickUntil=restStart+1500;
                    if (latest != null) { Show(latest); showingLine=latestIsLine; }
                }
            };
            bubble.MouseLeftButtonUp += delegate { OpenGame(); };
            var menu = new ContextMenu { HasDropShadow=false };
            MenuItem(menu, "打开 Aliya", OpenGame);
            var follow=new MenuItem { Header="跟随游戏进度",IsCheckable=true,IsChecked=linked };
            follow.Click+=delegate {
                linked=follow.IsChecked;
                if (linked) { File.Delete(disabled); forced=null; }
                else File.WriteAllText(disabled,"");
                UpdateProgress();
            };
            menu.Items.Add(follow);
            string syncFile=Path.Combine(home,"conversation.enabled");
            var sync=new MenuItem { Header="同步游戏对话",IsCheckable=true,IsChecked=!test && File.Exists(syncFile) };
            if (sync.IsChecked) { conversation=new Conversation(); SyncLines(clock.ElapsedMilliseconds); }
            sync.Click+=delegate {
                if (sync.IsChecked) {
                    File.WriteAllText(syncFile,"");
                    conversation=new Conversation();
                    SyncLines(clock.ElapsedMilliseconds);
                } else {
                    File.Delete(syncFile);
                    if (latestIsLine) Reset();
                    conversation=null;
                }
            };
            menu.Items.Add(sync);
            var chatter=new MenuItem { Header="俏皮气泡",IsCheckable=true,IsChecked=chatEnabled };
            chatter.Click+=delegate {
                chatEnabled=chatter.IsChecked;
                if (chatEnabled) { File.Delete(muted); nextAside=clock.ElapsedMilliseconds+25000; }
                else { File.WriteAllText(muted,""); aside.Visibility=Visibility.Collapsed; }
            };
            menu.Items.Add(chatter);
            var poses=new MenuItem { Header="动作" };
            var labels=new [] {"自动","站立","漂浮","坐下喝茶","睡觉","挥手","等你回复","氧气警报","紧张","收听广播","摘星","挥手告别","日常互动"};
            var modes=new string[] {null,"idle","float","sit","sleep","message","reply","alert","tense","radio","event","end","daily"};
            for(int i=0;i<labels.Length;i++) {
                var mode=modes[i];
                var entry=new MenuItem { Header=labels[i] };
                entry.Click+=delegate {
                    forced=mode;
                    forcedLabel=(string)entry.Header;
                    patUntil=clickUntil=0;
                    bubble.Visibility=aside.Visibility=Visibility.Collapsed;
                    UpdateProgress();
                };
                poses.Items.Add(entry);
            }
            menu.Items.Add(poses);
            poses.SubmenuOpened+=delegate {
                for (int i=0;i<modes.Length;i++) ((MenuItem)poses.Items[i]).IsChecked=forced==modes[i];
            };
            var skinMenu=new MenuItem { Header="切换皮肤" };
            skinMenu.SubmenuOpened+=delegate {
                skinMenu.Items.Clear();
                var folders=new System.Collections.Generic.List<string>(Directory.GetDirectories(skins));
                if (File.Exists(png)) folders.Add(png);
                foreach (var path in folders) {
                    var entry=new MenuItem { Header=Path.GetFileName(path),
                        IsChecked=File.Exists(choice) && File.ReadAllText(choice)==Path.GetFileName(path) };
                    entry.Click+=delegate { SelectSkin(path); };
                    skinMenu.Items.Add(entry);
                }
                var open=new MenuItem { Header="打开皮肤文件夹" };
                open.Click+=delegate { Process.Start("explorer.exe","\""+skins+"\""); };
                skinMenu.Items.Add(open);
            };
            skinMenu.Items.Add(new MenuItem());
            menu.Items.Add(skinMenu);
            MenuItem(menu, "测试通知", () => Show("测试信号已收到，通讯正常！"));
            MenuItem(menu, "标为已读", Reset);
            MenuItem(menu, "退出桌宠（暂停提醒）", window.Close);
            pet.ContextMenu = menu;
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
            timer.Tick += delegate {
                long ms = clock.ElapsedMilliseconds;
                string pose=Pose(ms);
                ((TranslateTransform)pet.RenderTransform).Y = pose=="float" ? -7+7*Math.Cos(ms/350.0) : 0;
                if (skin!=null) skin.Frame(pose,ms,window.Left,window.Top);
                else eyes.Data = ms % 4650 < 150 ? blink : normal;
                if (DateTime.UtcNow >= hide && !bubble.IsMouseOver) bubble.Visibility = Visibility.Collapsed;
                if (aside.IsVisible && (ms>=asideUntil || Quiet(ms) ||
                    (asidePose!="click" && asidePose!="drop" && asidePose!=pose))) aside.Visibility=Visibility.Collapsed;
                if (conversation!=null && ms>=nextLineScan) {
                    nextLineScan=ms+300;
                    SyncLines(ms);
                }
                if (ms >= nextScan) {
                    nextScan = ms + 900;
                    UpdateProgress();
                    var info=new LastInput { size=8 };
                    sleeping=GetLastInputInfo(ref info) && unchecked((uint)Environment.TickCount-info.tick)>=300000;
                    try { Scan(); } catch (IOException) { }
                    if (chatEnabled && ms>=nextAside && ms>=patUntil) {
                        nextAside=ms+60000;
                        if (ms>=clickUntil && !menu.IsOpen) Chatter(Pose(ms),ms);
                    }
                }
            };
            if (args.Length > 0 && args[0] == "--preview") Show("测试信号已收到，通讯正常！");
            if (test) {
                window.Show();
                var cycle=new Routine();
                if (cycle.At("alert",0)!="alert" || cycle.At("alert",5100)!="patComfort" ||
                    cycle.At("alert",12500)!="idle" || cycle.At("alert",15000)!="idle") return 14;
                if (cycle.At("reply",16000)!="reply" || cycle.At("reply",22100)!="idle" ||
                    cycle.At("end",22200)!="end" || cycle.At("end",29500)!="sleep") return 15;
                gesture.Begin(new Point(90,45),"idle");
                gesture.Move(new Vector(20,4));
                gesture.Move(new Vector(-4,2));
                if (!gesture.Stroking || gesture.Moving) return 10;
                gesture.Begin(new Point(90,45),"idle");
                gesture.Move(new Vector(60,5));
                if (!gesture.Moving || gesture.Stroking) return 11;
                gesture.Begin(new Point(90,155),"idle");
                gesture.Move(new Vector(7,0));
                if (!gesture.Moving || Touch.Reaction("daily","daily",true)!="patPlay" ||
                    Touch.Reaction("alert","early",false)!="patComfort" || Touch.Reaction("end","daily",false)!=null) return 12;
                if (Touch.Reaction("wait","early",false)!="patShy" ||
                    Touch.Reaction("wait","familiar",false)!="patHappy" ||
                    Touch.Reaction("sleep","daily",false)!="patSleep") return 13;
                Chatter("click",0);
                if (!aside.IsVisible || unread!=0 || bubble.IsVisible) return 7;
                Show("notification");
                if (aside.IsVisible || !bubble.IsVisible) return 8;
                if (Pose(waveUntil-1)!="message" || Pose(waveUntil+1)=="message" || !bubble.IsVisible) return 16;
                Reset();
                var transcript=new Conversation();
                string sample=Path.Combine(home,"transcript.json");
                string history="{\"messageRecord\":{\"messages\":[{\"messageSource\":0,\"text\":\"old\"}";
                File.WriteAllText(sample,history+"]}}");
                if (transcript.Refresh(sample)!=0 || transcript.Pending!=0) return 17;
                File.WriteAllText(sample,history+",{\"messageSource\":1,\"text\":\"player\"},{\"messageSource\":2,\"text\":\"system\"},"+
                    "{\"messageSource\":0,\"text\":\"<b>你好</b>\"},{\"messageSource\":0,\"messageType\":1}]}}");
                File.SetLastWriteTimeUtc(sample,DateTime.UtcNow.AddSeconds(2));
                if (transcript.Refresh(sample)!=2 || transcript.Pending!=1 || transcript.Next()!="你好\n［图片］" ||
                    transcript.Refresh(sample)!=0) return 18;
                File.WriteAllText(sample,history+"]}}");
                if (transcript.Refresh(sample)!=0 || transcript.Pending!=0) return 19;
                string batch=history+",{\"messageSource\":0,\"text\":\""+new string('旧',130)+"\"}";
                File.WriteAllText(sample,batch+"]}}");
                File.SetLastWriteTimeUtc(sample,DateTime.UtcNow.AddSeconds(3));
                if (transcript.Refresh(sample)!=1 || transcript.Pending!=4) return 20;
                for (int i=0;i<60;i++) batch+=",{\"messageSource\":0,\"text\":\""+i+"\"}";
                File.WriteAllText(sample,batch+"]}}");
                File.SetLastWriteTimeUtc(sample,DateTime.UtcNow.AddSeconds(4));
                if (transcript.Refresh(sample)!=60 || transcript.Pending!=1 || transcript.Next()!="57\n58\n59") return 21;
                File.WriteAllText(sample,batch+",{\"messageSource\":0,\"text\":\"过时\"},{\"messageSource\":1,\"text\":\"已回复\"}]}}");
                File.SetLastWriteTimeUtc(sample,DateTime.UtcNow.AddSeconds(5));
                if (transcript.Refresh(sample)!=0 || !transcript.Interrupted || transcript.Pending!=0) return 22;
                File.WriteAllText(Path.Combine(home,"live.json"),"{\"flowchartPrefabName\":\"Daily_1-1\",\"hasGameOver\":true}");
                UpdateProgress();
                if (Progress.Action!="daily" || !bar.IsVisible) return 3;
                File.Delete(Path.Combine(home,"live.json"));
                string mock=Path.Combine(home,"mock.json");
                File.WriteAllText(mock,"{\"flowchartPrefabName\":\"1-2\",\"commandToContinueTime\":\"9999/12/31 23:59:59\"}");
                Progress.Refresh(home,mock);
                if (Progress.Action!=null) return 4;
                File.WriteAllText(Path.Combine(home,"live.json"),"{\"flowchartPrefabName\":\"1-1\",\"choice\":true}");
                UpdateProgress();
                if (Progress.Action!="reply") return 5;
                Chatter("click",10000);
                if (aside.IsVisible) return 9;
                var scenarios=new [] {
                    new { action="alert", json="\"flowchartPrefabName\":\"1-2\",\"choice\":true,\"o2Percent\":0.08" },
                    new { action="radio", json="\"flowchartPrefabName\":\"Daily_1-1\",\"radioPlaying\":true,\"commandToContinueTime\":\""+DateTime.Now.AddMinutes(2).ToString("s")+"\"" },
                    new { action="festival", json="\"flowchartPrefabName\":\"Mid-Autumn_Festival\"" },
                    new { action="end", json="\"flowchartPrefabName\":\"1-2\",\"ended\":true,\"choice\":true" }
                };
                foreach (var scenario in scenarios) {
                    var dir=Directory.CreateDirectory(Path.Combine(home,scenario.action));
                    File.WriteAllText(Path.Combine(dir.FullName,"live.json"),"{"+scenario.json+"}");
                    Progress.Refresh(dir.FullName,mock);
                    if (Progress.Action!=scenario.action) return 6;
                }
                if (skin==null) return 2;
                foreach (var pose in PetSkin.States) skin.Frame(pose,4400);
                skin.Frame("idle",4500);
                ((TranslateTransform)pet.RenderTransform).Y = -3;
                eyes.Data = blink;
                File.WriteAllText(Path.Combine(queue,"1.msg"), "0\ncancel");
                File.WriteAllText(Path.Combine(queue,"2.msg"), "clear");
                File.WriteAllText(Path.Combine(queue,"3.msg"), "0\n收到 测试\n✦");
                File.WriteAllText(Path.Combine(queue,"4.msg"), DateTime.MaxValue.Ticks + "\nlater");
                Scan();
                window.UpdateLayout();
                bool ok = unread == 1 && message.Text == "收到 测试\n✦" && bubble.IsVisible &&
                    Directory.GetFiles(queue).Length == 1 && pet.RenderTransform is TranslateTransform;
                File.WriteAllText(Path.Combine(queue,"4.msg"), "0\nlater");
                Scan();
                ok = ok && unread == 2 && latest == "later" && Directory.GetFiles(queue).Length == 0;
                window.Close();
                Directory.Delete(home, true);
                return ok ? 0 : 1;
            }
            timer.Start();
            return app.Run(window);
        }
    }
}
