using System;
namespace CelestiX {
public static class PointerTests {
    public static int Run() {
        int n=0;
        Action<bool,string> check=(ok,name)=>{if(!ok)throw new Exception(name);n++;};
        check(TerminalTargets.OpeningKey('у',false,0)&&TerminalTargets.OpeningKey('E',true,20),"open key");
        check(!TerminalTargets.OpeningKey('у',false,4)&&!TerminalTargets.OpeningKey('к',true,0),"intentional input");
        check(TerminalTargets.EmoteRow("* Dance A  // $120","Dance A")&&!TerminalTargets.EmoteRow("* Dance A // $120","Dance"),"exact offer");
        string home="\r\n TITLE\r\n\r\n<color=green> > ЛУНЫ</color>\r\nМАГАЗИН\r\nАРХИВ\r\n";
        string text="\u180e"+home+"\n[TAB]\u200b";
        int h=TerminalTargets.FirstRow("Home",0,home,"",31,text);
        check(h==3,"header");
        check(TerminalTargets.Row(TerminalTargets.Lines(text,text.IndexOf("ЛУНЫ",StringComparison.Ordinal)),h,0,3,3)==0,"green glyph");
        check(TerminalTargets.Row(TerminalTargets.Lines(text,text.IndexOf("ГАЗ",StringComparison.Ordinal)),h,0,3,3)==1,"cyrillic");
        check(TerminalTargets.Row(2,h,0,3,3)<0,"skip heading");
        check(TerminalTargets.Row(6,h,0,3,3)<0,"skip prompt");
        check(TerminalTargets.FirstRow("Home",0,home,null,31,text.Replace("\r",""))==3,"CRLF");
        check(TerminalTargets.FirstRow("Home",0,home,null,31,"STALE")==int.MinValue,"stale screen");
        check(TerminalTargets.FirstRow("Home",0,home,null,9,"\u180e\r\n<color=green> > ЛУНЫ</color>\r\nМАГАЗИН\r\nАРХИВ\r\n")==1,"clipped title");
        check(TerminalTargets.FirstRow("Home",0,home,"notice\n",10,text.Substring(1+("\r\n TITLE\r\n").Length))==1,"note");
        check(TerminalTargets.FirstRow("Other",2,home,null,31,text)==4,"scroll marker");
        check(TerminalTargets.FirstRow("Archive",6,home,null,31,text)==5,"archive");
        check(TerminalTargets.FirstRow("ShipUpgrades",0,home,null,31,text)==6,"upgrades");
        check(TerminalTargets.FirstRow("Store",2,home,null,31,text)==6,"store");
        check(TerminalTargets.FirstRow("Reader",0,home,null,31,text)==int.MinValue,"reader");
        check(TerminalTargets.Row(6,6,9,3,12)==9,"first visible");
        check(TerminalTargets.Row(8,6,9,3,12)==11,"last visible");
        check(TerminalTargets.Row(9,6,9,3,12)<0,"scrolling");
        check(TerminalTargets.Row(8,6,9,3,10)<0,"short final list");
        check(TerminalTargets.Row(8,int.MinValue,0,3,10)<0,"missing");
        check(TerminalTargets.Inside(2,7,0,3,5,10),"inside glyph");
        check(!TerminalTargets.Inside(4,7,0,3,5,10),"right margin");
        check(!TerminalTargets.Inside(2,4,0,3,5,10),"below glyph");
        check(TerminalTargets.Hint("[ENTER] confirm $200   [ESC] cancel",3,true)=="enter","explicit confirm");
        check(TerminalTargets.Hint("ENTER принять   ESC отмена",9,true)=="enter","explicit Russian confirm");
        check(TerminalTargets.Hint("ENTER купить   ESC назад",1,true)==null,"no blind confirmation");
        check(TerminalTargets.Hint("ENTER купить   ESC назад",21,true)=="back","cancel");
        check(TerminalTargets.Hint("[TAB] ввести команду",16,false)=="type","typing");
        check(TerminalTargets.Hint("[TAB] ввести команду",16,true)==null,"confirmation modal");
        check(TerminalTargets.Hint("ESCAPE",2,false)==null,"no partial");
        check(TerminalTargets.Hint("ENTER открыть",8,false)=="enter","open");
        check(TerminalTargets.Confirmation("Please CONFIRM or DENY.",8)=="confirm","confirm");
        check(TerminalTargets.Confirmation("ПОДТВЕРДИТЬ или ОТМЕНИТЬ",19)=="deny","deny");
        check(TerminalTargets.Confirmation("Do not RECONFIRM",11)==null,"whole token");
        check(TerminalTargets.At(" * Dance A   // 75",4,"dance a"),"display name");
        check(!TerminalTargets.At(" * Dance A   // 75",17,"dance a"),"unrelated price");
        check(TerminalTargets.Name("<color=#00f>ЛУНЫ</color>")=="ЛУНЫ","rich text");
        return n;
    }
}
}
