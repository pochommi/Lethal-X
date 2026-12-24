using System;
using System.Collections.Generic;
namespace CelestiX {
public static class RussianCommands {
    static readonly Dictionary<string,string> Words = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase) {
        {"луны","moons"},{"планеты","moons"},{"карта","moons"},{"луна","moons"},{"планета","moons"},{"маршрут","route"},{"лететь","route"},
        {"компания","company"},{"магазин","store"},{"купить","buy"},{"декор","decor"},{"склад","storage"},
        {"хранилище","storage"},{"улучшения","upgrades"},{"модернизация","upgrades"},{"лгу","lgu"},
        {"эмоции","emotes"},{"эмоция","emote"},{"танцы","emotes"},{"контракт","contract"},{"контракты","contractlist"},
        {"скан","scan"},{"сканировать","scan"},{"сканирование","scan"},{"бестиарий","bestiary"},
        {"монитор","view monitor"},{"переключить","switch"},{"пинг","ping"},{"вспышка","flash"},{"передать","transmit"},
        {"журналы","sigurd"},{"логи","sigurd"},{"журнал","sigurd"},{"записи","sigurd"},{"прочее","other"},{"другое","other"},{"справка","help"},{"помощь","help"},
        {"инфо","info"},{"информация","info"},{"да","confirm"},{"подтвердить","confirm"},{"нет","deny"},{"отмена","deny"},
        {"фонарь","flashlight"},{"фонарик","flashlight"},{"про фонарь","pro-flashlight"},{"рация","walkie-talkie"},
        {"лопата","shovel"},{"лестница","extension ladder"},{"бумбокс","boombox"},{"гудок","loud horn"},
        {"телепорт","teleporter"},{"обратный телепорт","inverse teleporter"},{"джетпак","jetpack"},
        {"отмычка","lockpicker"},{"электрошокер","zap gun"},{"краска","spray paint"},
        {"граната","stun grenade"},{"радар","radar-booster"},
        {"экспериментация","experimentation"},{"эксперимент","experimentation"},{"ашуранс","assurance"},
        {"вау","vow"},{"оффенс","offense"},{"марч","march"},{"ренд","rend"},{"дайн","dine"},{"титан","titan"},
        {"артифис","artifice"},{"адаманс","adamance"},{"эмбрион","embrion"}
    };
    static string Item(string s) {
        string result;
        if(Words.TryGetValue(s,out result)) return result;
        int i=s.LastIndexOf(' '), count;
        if(i>0 && int.TryParse(s.Substring(i+1),out count) && Words.TryGetValue(s.Substring(0,i).TrimEnd(),out result))
            return result+s.Substring(i);
        return s;
    }
    public static string Translate(string text) {
        if (string.IsNullOrWhiteSpace(text)) return text;
        string s=text.Trim(), verb;
        int i=s.IndexOf(' ');
        if(!Words.TryGetValue(i<0?s:s.Substring(0,i),out verb)) return Item(s);
        if(i<0) return verb;
        string tail=s.Substring(i+1).TrimStart();
        if(verb=="buy" || verb=="route" || verb=="info" || verb=="storage") return verb+" "+Item(tail);
        if(verb=="emotes") verb="emote";
        string item=Item(s);
        return item==s?verb+" "+tail:item;
    }
}
}


