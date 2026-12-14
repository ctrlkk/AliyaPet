using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;

class PetSkin
{
    readonly Dictionary<string,BitmapSource[]> clips = new Dictionary<string,BitmapSource[]>();
    readonly Image image;
    readonly ScaleTransform scale = new ScaleTransform();
    readonly RotateTransform rotate = new RotateTransform();
    readonly TranslateTransform motion = new TranslateTransform();
    string current;
    long start;
    double angle, velocity, prevX, prevY, tilt, lift;
    long lastFrame, released=-1000;
    public double StrokeLean;
    public static readonly string[] States = { "idle", "blink", "message", "float", "sit", "sleep", "click",
        "daily", "event", "wait", "end", "reply", "alert", "tense", "dlc",
        "radio", "factory", "hospital", "tv", "festival",
        "drag","patShy","patHappy","patComfort","patPlay","patSleep" };

    public void Drop(long ms) { released=ms; }

    public PetSkin(Image image, string path)
    {
        this.image = image;
        if (File.Exists(path)) Load("idle",path,1);
        else foreach (string state in States) {
            string single = Path.Combine(path,state+".png");
            if (File.Exists(single)) Load(state,single,1);
            else foreach (var file in Directory.GetFiles(path,state+".*.png")) {
                int count;
                if (int.TryParse(Path.GetExtension(Path.GetFileNameWithoutExtension(file)).TrimStart('.'),out count)) {
                    Load(state,file,count);
                    break;
                }
            }
        }
        if (!clips.ContainsKey("idle")) throw new InvalidDataException("idle.png");
        var group = new TransformGroup();
        group.Children.Add(scale);
        group.Children.Add(rotate);
        group.Children.Add(motion);
        image.RenderTransform = group;
        Frame("idle",0);
    }

    void Load(string state,string file,int count)
    {
        using (var input=File.OpenRead(file)) {
            var sheet=BitmapFrame.Create(input,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
            if (count<1 || count>128 || sheet.PixelWidth%count!=0) throw new InvalidDataException(file);
            int w=sheet.PixelWidth/count;
            var frames=new BitmapSource[count];
            for (int i=0;i<count;i++) {
                frames[i]=new CroppedBitmap(sheet,new Int32Rect(w*i,0,w,sheet.PixelHeight));
                frames[i].Freeze();
            }
            clips[state]=frames;
        }
    }

    public void Frame(string action,long ms,double x=0,double y=0)
    {
        if (current!=action) {
            current=action; start=ms;
            if (action=="drag") { prevX=x; prevY=y; released=-1000; }
        }
        long t=ms-start;
        string pose=action;
        if (!clips.ContainsKey(pose)) {
            switch (pose) {
                case "drag": pose="float"; break;
                case "patShy": case "patHappy": pose="blink"; break;
                case "patComfort": pose="tense"; break;
                case "patPlay": pose="message"; break;
                case "patSleep": pose="sleep"; break;
                case "factory": case "festival": pose="event"; break;
                case "hospital": pose="tense"; break;
                case "tv": case "radio": pose="sit"; break;
            }
        }
        if (!clips.ContainsKey(pose)) {
            switch (pose) {
                case "daily": case "wait": pose="sit"; break;
                case "event": case "reply": pose="message"; break;
                case "alert": pose="idle"; break;
                case "tense": case "dlc": pose="float"; break;
                case "end": pose="sleep"; break;
            }
        }
        if (pose=="click" && !clips.ContainsKey(pose)) pose="message";
        if (pose=="idle" && ms%4500>=4310 && clips.ContainsKey("blink")) pose="blink";
        if (!clips.ContainsKey(pose)) pose="idle";
        var frames=clips[pose];
        var frame=frames[(t/120)%frames.Length];
        if (image.Source!=frame) {
            image.Source=frame;
            image.Height=206;
            image.Width=206;
        }
        double breath=Math.Sin(ms/(action=="sleep"?880.0:560.0));
        double hop=action=="click" || action=="message" ? Math.Max(0,1-t/1150.0)*Math.Sin(t/71.0) : 0;
        scale.ScaleY=1+.011*breath+.045*hop;
        scale.ScaleX=1-.004*breath-.022*hop;
        rotate.Angle=action=="float"?4*Math.Sin(ms/320.0):3*hop;
        motion.X=motion.Y=0;
        switch (action) {
            case "drag":
                double dt=Math.Max(.008,Math.Min(.05,(ms-lastFrame)/1000.0));
                double target=Math.Max(-24,Math.Min(24,(x-prevX)*.036/dt));
                velocity+=((target-angle)*115-velocity*13)*dt;
                angle+=velocity*dt;
                lift+=.32*(Math.Max(-9,Math.Min(9,(prevY-y)*.35))-lift);
                prevX=x; prevY=y;
                rotate.Angle=angle;
                motion.X=-angle*2.1;
                motion.Y=lift-3+3*Math.Cos(t/255.0);
                break;
            case "patShy": case "patHappy": case "patComfort": case "patPlay": case "patSleep":
                tilt+=(StrokeLean-tilt)*.32;
                double strength=action=="patComfort" ? .4 : 1;
                rotate.Angle=strength*(tilt*5+2*Math.Sin(t/250.0));
                scale.ScaleY-=strength*.035*Math.Abs(Math.Sin(t/220.0));
                if (action=="patPlay") motion.Y=-6*Math.Abs(Math.Sin(t/225.0));
                break;
            case "radio":
                rotate.Angle=3.6*Math.Sin(t/230.0);
                motion.Y=-3*Math.Abs(Math.Sin(t/230.0));
                break;
            case "alert":
                scale.ScaleY=1+.019*Math.Sin(t/157.0);
                motion.X=t%2400<420 ? 1.6*Math.Sin(t/30.0) : 0;
                break;
            case "tense": case "hospital":
                motion.X=.8*Math.Sin(t/49.0);
                break;
            case "reply":
                rotate.Angle=2.6*Math.Sin(t/760.0);
                break;
            case "event": case "festival": case "factory":
                motion.Y=-10*Math.Abs(Math.Sin(Math.Min(1,t/1150.0)*Math.PI*2));
                break;
            case "end":
                rotate.Angle=1.5*Math.Sin(t/1150.0);
                break;
        }
        lastFrame=ms;
        if (ms-released<630 && action!="drag") {
            double u=(ms-released)/630.0;
            double settle=Math.Exp(-5*u)*Math.Cos(10*u);
            rotate.Angle+=angle*settle;
            motion.X-=angle*2.1*settle;
            motion.Y+=lift*settle-6*Math.Sin(12*u)*Math.Exp(-4*u);
            scale.ScaleY-=.045*Math.Sin(12*u)*Math.Exp(-4*u);
        }
    }
}
