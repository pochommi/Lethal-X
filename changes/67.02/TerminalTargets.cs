using System;
using System.Text.RegularExpressions;

namespace CelestiX {
// All positions refer to the displayed text. The editable input buffer, rich tags,
// layout and native keyboard state are left untouched.
internal static class TerminalTargets {
    internal static bool OpeningKey(char c,bool held,int frames) =>
        (held || frames<=1) && "eEуУ".IndexOf(c)>=0;
    internal static bool EmoteRow(string line,string label) {
        int sep=line.IndexOf("//",StringComparison.Ordinal);
        return sep>0 && line.Substring(0,sep).TrimStart(' ','*','>','\t').TrimEnd()
            .Equals(label,StringComparison.OrdinalIgnoreCase);
    }
    internal static int Lines(string text,int until=int.MaxValue) {
        int n=0;
        for(int i=0;text!=null && i<text.Length && i<until;i++)if(text[i]=='\n')n++;
        return n;
    }

    // ShipSystems 1.0.4 pins a prompt by trimming whole lines from the start.
    // Validate the actual visible suffix before translating display rows to data.
    internal static int FirstRow(string view,int top,string frame,string note,int budget,string displayed) {
        if(string.IsNullOrEmpty(frame)||string.IsNullOrEmpty(displayed)||budget<1)return int.MinValue;
        int skip=Math.Max(0,Lines(frame)+Lines(note)+1+(view=="Home"?4:1)-budget);
        int start=0;
        for(int i=0;i<skip;i++){
            int lf=frame.IndexOf('\n',start);
            if(lf<0)return int.MinValue;
            start=lf+1;
        }
        int prefix=displayed[0]=='\u180e'?1:0;
        if(start>=frame.Length||displayed.Length-prefix<frame.Length-start||
           string.CompareOrdinal(frame,start,displayed,prefix,frame.Length-start)!=0){
            // Multi-line input fields can normalize CRLF to LF.
            if(frame.IndexOf('\r')>=0||displayed.IndexOf('\r')>=0)
                return FirstRow(view,top,frame.Replace("\r",""),note,budget,displayed.Replace("\r",""));
            return int.MinValue;
        }
        // BuildText starts with a blank, one single-line header and a blank.
        // Ledger adds columns, blank and upper scroll indicator. Archive has
        // column titles and a ruler. Home / Other add only a scroll indicator.
        if(view=="Store"||view=="ShipUpgrades")return 6-skip;
        if(view=="Archive")return 5-skip;
        if(view=="Home"||view=="Other")return 3+(top>0?1:0)-skip;
        return int.MinValue;
    }
    internal static int Row(int line,int start,int top,int visible,int count) {
        if(start==int.MinValue||line<0||top<0||top>=count||line<start)return -1;
        int offset=line-start;
        return offset<visible && offset<count-top ? top+offset : -1;
    }
    internal static bool Inside(float x,float y,float left,float right,float bottom,float top) {
        return x>=left&&x<=right&&y>=bottom&&y<=top;
    }
    static readonly Regex tags=new Regex(@"<[^>]+>");
    internal static string Name(string label)=>string.IsNullOrEmpty(label)?"":tags.Replace(label,"").Trim();
    static bool Word(char c)=>char.IsLetterOrDigit(c)||c=='_';
    internal static bool At(string line,int index,string token) {
        if(string.IsNullOrWhiteSpace(token)||index<0||index>=line.Length)return false;
        int first=Math.Max(0,index-token.Length+1);
        int p=line.IndexOf(token,first,StringComparison.OrdinalIgnoreCase);
        return p>=0 && p<=index && index<p+token.Length &&
            (p==0 || !Word(token[0]) || !Word(line[p-1])) &&
            (p+token.Length==line.Length || !Word(token[token.Length-1]) || !Word(line[p+token.Length]));
    }
    static readonly Regex hotkeys=new Regex(@"(?<![\p{L}\d])\[?(ENTER|ESC|TAB)(?![\p{L}\d])\]?\s*(?:ввести команду|открыть|купить|принять|ввод|назад|установка|отмена|цвета|type a command|confirm|cancel|back|type|open|install|buy|run|colors)?",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal static string Hint(string line,int index,bool pending) {
        foreach(Match m in hotkeys.Matches(line)){
            if(index<m.Index||index>=m.Index+m.Length)continue;
            string key=m.Groups[1].Value.ToUpperInvariant();
            if(key=="ESC")return "back";
            if(key=="TAB")return pending?null:"type";
            // A generic "ENTER buy" prompt must not consent to an order.
            if(!pending || m.Value.IndexOf("confirm",StringComparison.OrdinalIgnoreCase)>=0 ||
                m.Value.IndexOf("принять",StringComparison.OrdinalIgnoreCase)>=0)return "enter";
        }
        return null;
    }
    internal static string Confirmation(string line,int index){
        foreach(var word in new[]{"CONFIRM","ПОДТВЕРДИТЬ","ПРИНЯТЬ"})if(At(line,index,word))return "confirm";
        foreach(var word in new[]{"DENY","ОТКАЗАТЬСЯ","ОТМЕНА","ОТМЕНИТЬ"})if(At(line,index,word))return "deny";
        return null;
    }
}
}
