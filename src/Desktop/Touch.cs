using System;
using System.Windows;

// Coordinates are device-independent pixels measured from the original press.
class Touch
{
    bool head;
    double left, right;
    public bool Stroking { get; private set; }
    public bool Moving { get; private set; }
    public bool Moved { get; private set; }
    public double Lean { get; private set; }

    public void Begin(Point p, string pose)
    {
        Moving=Stroking=Moved=false;
        left=right=Lean=0;
        head=pose=="sleep" ? p.X>=31 && p.X<=130 && p.Y>=65 && p.Y<=148 :
            p.X>=43 && p.X<=162 && p.Y>=6 && p.Y<=106;
    }

    public void Move(Vector d)
    {
        if (Moving) return;
        if (d.Length>=5) Moved=true;
        if (!Moved) return;
        if (!Stroking) {
            if (!head || Math.Abs(d.Y)>21 || Math.Abs(d.X)>54) { Moving=true; return; }
            left=Math.Min(left,d.X);
            right=Math.Max(right,d.X);
            Stroking=(right>=13 && right-d.X>=11) || (left<=-13 && d.X-left>=11);
        }
        Lean=Math.Max(-1,Math.Min(1,d.X/32));
    }

    public static string Reaction(string pose,string stage,bool repeat)
    {
        switch (pose) {
            case "end": return null;
            case "alert": case "tense": case "hospital": return "patComfort";
            case "sleep": return "patSleep";
            case "reply": return "patShy";
            case "daily": case "event": case "festival": case "tv": case "factory":
                return repeat ? "patPlay" : "patHappy";
        }
        if (stage=="early") return "patShy";
        if (repeat && stage=="daily") return "patPlay";
        return "patHappy";
    }
}
