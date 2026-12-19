using HarmonyLib;
using System;
using System.Reflection;
using System.Reflection.Emit;
using System.Collections.Generic;

namespace CelestiX
{
    public sealed partial class ShipBridge
    {
        private static readonly string[] DisplayMethods = {
            "BuildHomeRows","GetTitle","HomeKeyHints","StoreKeyHints","UpgradeKeyHints","TypingKeyHints","ArchiveHints","RefitKeyHints",
            "BuildHomePromptBlock","BuildTabHint","LedgerSectionName","LedgerSectionDescription","AppendLedger","AppendLedgerFacts",
            "AppendLedgerScroll","AppendArchive","AppendRows","RebuildLedgerRows","AppendRefitDetail","RefitFacts","RefitCost",
            "FormatMoonPanelHeader","FormatConstellationHeader","MoonKeyHints"
        };
        // Exact display-only literals. Do not change raw lower-case command words or ledger status sentinels.
        private static readonly Dictionary<string,string> Texts=new Dictionary<string,string>(StringComparer.Ordinal)
        {
            {"MOONS","ЛУНЫ"},{"SHIP UPGRADES","МОДЕРНИЗАЦИЯ"},{"STORE","МАГАЗИН"},{"CONTRACTS","КОНТРАКТЫ"},
            {"BESTIARY","БЕСТИАРИЙ"},{"STORAGE","СКЛАД"},{"SCAN","СКАНИРОВАНИЕ"},{"VIEW MONITOR","МОНИТОР"},{"LOGS","ЖУРНАЛЫ"},
            {"HELP","СПРАВКА"},{"MONITOR AND RADIO COMMANDS","МОНИТОР И РАДИО"},{"DECOR","ДЕКОР"},{"OTHER","ПРОЧЕЕ"},
            {"BACK","НАЗАД"},{"MAIN TERMINAL","ГЛАВНЫЙ ТЕРМИНАЛ"},{"TERMINAL","ТЕРМИНАЛ"},
            {" type a command"," ввести команду"},{"move","выбор"},{"run","ввод"},{"open","открыть"},{"type","ввод"},
            {"cancel","отмена"},{"install","установка"},{"buy","купить"},{"back","назад"},{"confirm","принять"},
            {"colors","цвета"},{"route","курс"},{"list","список"},
            {"SYSTEMS","СИСТЕМЫ"},{"SHIP","КОРАБЛЬ"},{"FURNITURE","МЕБЕЛЬ"},{"ITEMS","ПРЕДМЕТЫ"},{"VEHICLES","ТРАНСПОРТ"},
            {"Ship systems from the game.","Базовые системы корабля."},
            {"Upgrades built for this ship and ship upgrades from other mods.","Улучшения корабля, включая другие моды."},
            {"Furniture and decor for the ship.","Мебель и декор для корабля."},{"Bought through the Lategame Upgrades store.","Покупка через Lategame Upgrades."},
            {"Equipment delivered by the dropship.","Снаряжение с доставкой."},{"Vehicles delivered by the dropship.","Транспорт с доставкой."},
            {"NO UPGRADES AVAILABLE","УЛУЧШЕНИЙ НЕТ"},{"NO ITEMS AVAILABLE","ПРЕДМЕТОВ НЕТ"},
            {"NAME","ИМЯ"},{"PRICE","ЦЕНА"},{"STATUS","СТАТУС"},{"PRICE ","ЦЕНА "},{"STATUS ","СТАТУС "},{"LEVEL ","УР. "},{" more"," ещё"},{" entries"," поз."},
            {"SCANNED CREATURES","ИЗУЧЕННЫЕ СУЩЕСТВА"},{"FILE","ФАЙЛ"},{"RECOVERED LOGS","НАЙДЕННЫЕ ЗАПИСИ"},{"DATE","ДАТА"},{"NEW","НОВ."},
            {"No creatures scanned.","Существа пока не изучены."},{"No logs recovered.","Записи пока не найдены."},
            {"  Open the file to see the scan and field notes.","  Откройте файл для просмотра заметок."},
            {"  Read the recovered entry.","  Прочитайте найденную запись."},{"  Scan creatures to add files to the bestiary.","  Сканируйте существ для бестиария."},
            {"  Find data chips to recover more logs.","  Ищите чипы с записями."},
            {"LEVEL {0} / {1}","УР. {0} / {1}"},{"PAINT","КРАСКА"},{"PAID","ОПЛАЧЕНО"},{"FREE","БЕСПЛАТНО"},{"REQUESTED","ЗАПРОС"},{"CONFIRM","ПРИНЯТЬ"},
            {"Unavailable","Недоступно"},{"Already owned","Уже куплено"},{"Free color changes","Смена цвета бесплатна"},{"Cost","Цена"},{"Paid","Оплачено"},
            {"Location","Место"},{"Immediately","Сейчас"},{"Installed","Готово"},{"Awaiting host","Ждём хоста"},{"Update pending","Ждём обновления"},
            {"Next lever pull","При следующем старте"},{"Install","Монтаж"},{"Makes the roof lights sweep from side to side.","Прожектор на крыше плавно поворачивается."},
            {"Spend $"+ "{0} on {1}?","Купить {1} за $"+"{0}?"},{"Apply ","Выбрать "},{" for free?"," бесплатно?"},
            {"Request sent. Waiting for the host.","Запрос отправлен. Ждём хоста."},{"Installed. ","Установлено. "},{" applied."," установлено."},
            {"Queued. Pull the lever to refit and depart.","Готово к установке. Потяните рычаг."},
            {"Save or update pending. The host will retry.","Сохранение отложено. Хост повторит попытку."},
            {"Door hold","Удержание"},{"Hangar doors","Двери ангара"},{"Fuel savings","Экономия"},{"Ship engines","Двигатели"},{"Free repairs","Бесплатный ремонт"},
            {"1 to 2 per landing","1–2 за посадку"},{"2 per landing","2 за посадку"},{"Exterior battery","Внешняя батарея"},{"Protection","Защита"},
            {"Less damage","Меньше урона"},{"Once per landing","Раз за посадку"},{"Effect","Эффект"},{"More floor space","Больше места"},
            {"Ship interior","Внутри корабля"},{"Upper deck","Верхняя палуба"},{"Color","Цвет"},{"Choose a color","Выбор цвета"},
            {"Inside and outside","Внутри и снаружи"},{"Coverage","Охват"},{"Front, rear and sides","Со всех сторон"},{"Ship exterior","Снаружи корабля"},
            {"Stock","Запас"},{"4 flashlights","4 фонаря"},{"Beside the terminal","У терминала"},{"Beam","Луч"},{"Wider and brighter","Шире и ярче"},
            {"Sweeping","Поворотный"},{"Ship roof","Крыша"},{"Ship defense","Оборона корабля"},{"Ship console","Консоль корабля"},
            {"Level","Уровень"},{"Ship","Корабль"},{"Free","Бесплатно"},
            {"$"+"{0}   $"+"{1} left","$"+"{0}   остаток $"+"{1}"},{"$"+"{0}   $"+"{1} short","$"+"{0}   не хватает $"+"{1}"},
            {"MOON","ЛУНА"},{"WEATHER","ПОГОДА"},{"CONTRACT","ЗАДАНИЕ"},{"RISK","РИСК"},{"COST","ЦЕНА"},{"FUEL","БАК"},{"CONSTELLATION","СОЗВЕЗДИЕ"},{"ARRIVE AT","ПРИБЫТИЕ"}
        };
        static void InstallTranslations()
        {
            var tr=new HarmonyMethod(M(typeof(ShipBridge),nameof(Translate)));
            foreach(string name in DisplayMethods)
                try { Hooks.Patch(M(Session,name),transpiler:tr); }
                catch(Exception e){log.LogWarning("Optional translation "+name+" "+e.Message);}
            // RTLC's default IgnoreTextStartingWith delimiter protects the custom dynamic pages only.
            // LGU uses its own text channel. No global component ignores or input changes.
            try {Hook(M(Session,"PinPrompt"),after:nameof(IgnoreGeneratedPage));}
            catch(Exception e){Warn(e);}
        }
        static void IgnoreGeneratedPage(ref string ____screenHead)
        {
            if(!string.IsNullOrEmpty(____screenHead) && ____screenHead[0]!='\u180e')
                ____screenHead="\u180e"+____screenHead;
        }
        static IEnumerable<CodeInstruction> Translate(IEnumerable<CodeInstruction> instructions,MethodBase original)
        {
            foreach(var instruction in instructions)
            {
                if(instruction.opcode==OpCodes.Ldstr && instruction.operand is string originalText &&
                   Texts.TryGetValue(originalText,out var text))
                    instruction.operand=text;
                yield return instruction;
            }
        }
    }
}
