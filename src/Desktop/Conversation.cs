using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

// Keep a cursor, not a second copy of the player's transcript.
class Conversation
{
    public class Save { public Record messageRecord { get; set; } }
    public class Record { public Line[] messages { get; set; } }
    public class Line
    {
        public int? messageSource { get; set; }
        public int? messageType { get; set; }
        public string text { get; set; }
        public string stringId { get; set; }
        public bool Matches(Line other)
        {
            return other!=null && messageSource==other.messageSource && messageType==other.messageType &&
                   stringId==other.stringId && text==other.text;
        }
    }
    readonly JavaScriptSerializer json=new JavaScriptSerializer { MaxJsonLength=16777216 };
    readonly Queue<string> pages=new Queue<string>();
    DateTime stamp;
    int count=-1;
    Line last;
    public bool Interrupted { get; private set; }
    public int Pending { get { return pages.Count; } }
    public string Next() { return pages.Dequeue(); }
    public void Dismiss() { pages.Clear(); }
    public void Clear()
    {
        pages.Clear();
        count=-1;
        last=null;
        stamp=DateTime.MinValue;
    }

    public int Refresh(string path)
    {
        Interrupted=false;
        if (!File.Exists(path)) { Interrupted=count>=0; Clear(); return 0; }
        DateTime modified=File.GetLastWriteTimeUtc(path);
        if (modified==stamp) return 0;
        var save=json.Deserialize<Save>(File.ReadAllText(path));
        if (save==null || save.messageRecord==null || save.messageRecord.messages==null) return 0;
        var lines=save.messageRecord.messages;
        int added=0;
        if (count<0 || count>lines.Length || (count>0 && (last==null || !last.Matches(lines[count-1])))) {
            Interrupted=count>=0;
            pages.Clear(); // First observation, rollback or another save: never replay history.
        } else {
            string recent=null;
            for (int i=count;i<lines.Length;i++) {
                var line=lines[i];
                if (line!=null && line.messageSource==1) {
                    Interrupted=true;
                    pages.Clear();
                    recent=null;
                    added=0;
                    continue;
                }
                if (line==null || line.messageSource!=0) continue;
                string body=line.messageType==1 ? "［图片］" : line.text;
                if (string.IsNullOrWhiteSpace(body)) continue;
                body=Regex.Replace(body,@"</?(?:b|i|u|s|color|size|sprite|link|font|mark)(?:[ =][^>]*)?>","",RegexOptions.IgnoreCase);
                body=Regex.Replace(body,@"\s+"," ").Trim();
                if (body.Length==0) continue;
                added++;
                // Only the newest turn can own the bubble. Keep its last few short lines together.
                var parts=(recent==null ? body : recent+"\n"+body).Split('\n');
                recent=body;
                int rows=(new StringInfo(body).LengthInTextElements+13)/14;
                for (int j=parts.Length-2;j>=0;j--) {
                    rows+=(new StringInfo(parts[j]).LengthInTextElements+13)/14;
                    if (rows>3) break;
                    recent=parts[j]+"\n"+recent;
                }
            }
            if (recent!=null) {
                pages.Clear();
                if (recent.Contains("\n")) pages.Enqueue(recent);
                else {
                    var text=new StringInfo(recent);
                    for (int start=0;start<text.LengthInTextElements;start+=42)
                        pages.Enqueue(text.SubstringByTextElements(start,Math.Min(42,text.LengthInTextElements-start)));
                }
            }
        }
        count=lines.Length;
        last=count==0 ? null : lines[count-1];
        stamp=modified;
        return added;
    }
}
