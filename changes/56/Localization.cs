// UI text only. Never change item IDs, route parsing, network messages, prefab paths or serialized data.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;

namespace CelestiX
{
    [BepInPlugin("celestix.localization","CelestiX Localization","1.1.0")]
    [BepInDependency("local.paranoiamod", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("baconterminal", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("daniel.lethalcompany.heavyscrap", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("Tomatobird.ScrapOutside", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("Epicool.InsanityRemastered", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("SlapitNow.LethalHands", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("Chaos.Diversity", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("CodeRebirth", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed partial class Localization : BaseUnityPlugin
    {
        private static readonly Dictionary<MethodBase, Dictionary<string,string>> Patches = new Dictionary<MethodBase, Dictionary<string,string>>();
        private const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;

        private void Awake()
        {
            // Bind exclusively to known versions. New upstream UI code needs review before enabling.
            var harmony = new Harmony("celestix.localization");
            var map = new Dictionary<string, Dictionary<string,string>>();
            void Line(string target, string from, string to)
            {
                if (!map.TryGetValue(target, out var texts)) map[target] = texts = new Dictionary<string,string>(StringComparer.Ordinal);
                texts[from] = to;
            }
            Line("baconterminal~1.6.0~BaconTerminal.ModernPages~MoonsPage", " amount: the weather's scrap bonus", " кол-во за погоду");
            Line("baconterminal~1.6.0~BaconTerminal.ModernPages~MoonsPage", " buy scrap at {0}%.\n", " принимают лом по {0}%.\n");
            Line("baconterminal~1.6.0~BaconTerminal.ModernPages~MoonsPage", " value  ", " цена  ");
            Line("baconterminal~1.6.0~BaconTerminal.ModernPages~MoonsPage", "MOON", "ЛУНА");
            Line("baconterminal~1.6.0~BaconTerminal.ModernPages~MoonsPage", "MOONS", "ЛУНЫ");
            Line("baconterminal~1.6.0~BaconTerminal.ModernPages~MoonsPage", "PRICE", "ЦЕНА");
            Line("baconterminal~1.6.0~BaconTerminal.ModernPages~MoonsPage", "ROUTE or INFO and a moon's name.", "ROUTE или INFO и название луны.");
            Line("baconterminal~1.6.0~BaconTerminal.ModernPages~MoonsPage", "SORT BONUS lists the best-paying moons first.", "SORT BONUS покажет сначала выгодные луны.");
            Line("baconterminal~1.6.0~BaconTerminal.ModernPages~MoonsPage", "WEATHER", "ПОГОДА");
            Line("baconterminal~1.6.0~BaconTerminal.ModernPages~StorePage", "BUY or INFO and an item. Add a number for more.", "BUY или INFO и товар. Число задаёт количество.");
            Line("baconterminal~1.6.0~BaconTerminal.ModernPages~StorePage", "COMPANY STORE", "МАГАЗИН КОМПАНИИ");
            Line("baconterminal~1.6.0~BaconTerminal.ModernPages~StorePage", "OWNED", "ЕСТЬ");
            Line("baconterminal~1.6.0~BaconTerminal.ModernPages~StorePage", "PRICE", "ЦЕНА");
            Line("baconterminal~1.6.0~BaconTerminal.RouteDetails~DayLength", " min", " мин");
            Line("baconterminal~1.6.0~BaconTerminal.RouteDetails~DayLength", "DAY LENGTH: ", "ДЕНЬ ");
            Line("baconterminal~1.6.0~BaconTerminal.RouteDetails~DayLength", "DAY LENGTH: no clock here", "ДЕНЬ без таймера");
            Line("baconterminal~1.6.0~BaconTerminal.RouteDetails~Loot", "LOOT: about ${0} ({1} items)", "ДОБЫЧА около ${0} ({1} шт.)");
            Line("baconterminal~1.6.0~BaconTerminal.RouteDetails~NameSellingMoons", "The Company // Buying at", "Компания // Скупка по");
            Line("baconterminal~1.6.0~BaconTerminal.RouteDetails~NameSellingMoons", "The Company and Galetry // Buying at", "Компания и Galetry // Скупка по");
            Line("baconterminal~1.6.0~BaconTerminal.RouteDetails~Selling", "SELLS SCRAP: buying at {0}%", "ПРОДАЁТ ЛОМ: buying at {0}%");
            Line("baconterminal~1.6.0~BaconTerminal.StarMap~Apply", "Star map:", "Карта лун");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapCatalog~WeatherDangerNote", "Active weather hazard on surface.", "На поверхности опасная погода.");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapCatalog~WeatherDangerNote", "Beeping mines outside. Blasts can kill.", "На улице мины. Взрыв смертелен.");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapCatalog~WeatherDangerNote", "Blood rain. Wail inside, Emma at 2PM.", "Кровавый дождь. Вой внутри. Эмма в 14 ч.");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapCatalog~WeatherDangerNote", "Dust storm, low visibility outside.", "Пыльная буря. Плохая видимость.");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapCatalog~WeatherDangerNote", "Extreme surface heat hazard.", "На поверхности сильный зной.");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapCatalog~WeatherDangerNote", "Falling meteors strike outdoors.", "Снаружи падают метеоры.");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapCatalog~WeatherDangerNote", "Falling trees deal 50 and knock back.", "Падение дерева отбрасывает и ранит на 50.");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapCatalog~WeatherDangerNote", "Heavy snowfall reduces outdoor visibility.", "Снегопад мешает обзору снаружи.");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapCatalog~WeatherDangerNote", "Lightning strikes metal items outside.", "Молнии бьют в металл на улице.");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapCatalog~WeatherDangerNote", "Many more enemies spawn from the start.", "Сразу появляется больше врагов.");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapCatalog~WeatherDangerNote", "Mud slows you down, watch for quicksand.", "Грязь и зыбучие пески тормозят шаг.");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapCatalog~WeatherDangerNote", "Roof collapses inside crush players.", "Внутри возможны обвалы потолка.");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapCatalog~WeatherDangerNote", "Scrap heads bite for 99, new enemies.", "Головы кусают на 99. Новые враги.");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapCatalog~WeatherDangerNote", "Thick fog, very low visibility outside.", "Густой туман. Снаружи почти не видно.");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapCatalog~WeatherDangerNote", "Water rises during the day, can drown.", "Вода поднимается. Можно утонуть.");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~<RefreshSideList>g__MakeMoonRow|200_0", " <color=#7DFF9E>SELL</color>", " <color=#7DFF9E>СДАТЬ</color>");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~BuildBriefingPanel", "CLEAR", "ЯСНО");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~BuildBriefingPanel", "MOON", "ЛУНА");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~BuildBriefingPanel", "ORBITAL SCAN", "СКАН ОРБИТЫ");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~BuildBriefingPanel", "READY", "ГОТОВ");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~BuildTerminalUi", "BUYS SCRAP", "ПРИНИМАЕТ ЛОМ");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~BuildTerminalUi", "MOONS", "ЛУНЫ");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~BuildTerminalUi", "SELLS SCRAP", "ПРОДАЁТ ЛОМ");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~BuildTerminalUi", "STAR MAP", "КАРТА ЛУН");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", "  <color=#64FF98>(-{0}% CARD · WAS ${1:N0})</color>", "  <color=#64FF98>(-{0}% КАРТА · БЫЛО ${1:N0})</color>");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", "  <color=#64FF98>[CLEAR SKIES {0}d]</color>", "  <color=#64FF98>[ЧИСТОЕ НЕБО {0} д.]</color>");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", "  |  moons for star map", "  |  moons для карты");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", " · RISK ", " · РИСК ");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", "<color=#{0}>CARD BONUS</color>  <color=#64FF98>+{1}% SCRAP VALUE (QUOTA CARD)</color>", "<color=#{0}>КАРТА</color>  <color=#64FF98>+{1}% К ЦЕНЕ ЛОМА</color>");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", "<color=#7DFF9E>Clear</color>", "<color=#7DFF9E>Ясно</color>");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", "<color=#7DFF9E>FREE ($0)</color>", "<color=#7DFF9E>БЕСПЛАТНО ($0)</color>");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", "<color=#FF6464>${0:N0} (HAVE ${1:N0})</color>{2}", "<color=#FF6464>${0:N0} (ЕСТЬ ${1:N0})</color>{2}");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", "<color=#FF8A65>DANGER:</color>     ", "<color=#FF8A65>ОПАСНОСТЬ</color>     ");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", "<color=#FFD859>${0:N0}</color>{1}  <color=#9AD8A8>(AFTER: ${2:N0})</color>", "<color=#FFD859>${0:N0}</color>{1}  <color=#9AD8A8>(БУДЕТ ${2:N0})</color>");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", "<color=#FFD859>${0:N0}</color>{1}  <color=#9AD8A8>(BAL: ${2:N0})</color>", "<color=#FFD859>${0:N0}</color>{1}  <color=#9AD8A8>(СЧЁТ ${2:N0})</color>");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", "<color=#FFD859>CONFIRM</color> to route  |  <color=#FF8888>DENY</color> back to map  |  moons", "<color=#FFD859>CONFIRM</color> в путь  |  <color=#FF8888>DENY</color> к карте  |  moons");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", ">AUTOPILOT ENGAGED</color>  |  moons for star map", ">АВТОПИЛОТ ВКЛЮЧЁН</color>  |  moons для карты");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", ">AUTOPILOT LOCKED · EN ROUTE</color>", ">КУРС ПРИНЯТ · В ПУТИ</color>");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", ">COMMERCE</color>    <color=#7DFF9E>", ">ТОРГОВЛЯ</color>    <color=#7DFF9E>");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", ">DAY LENGTH</color>  ", ">ДЕНЬ</color>  ");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", ">EST. LOOT</color>   <color=#FFE28A>", ">ДОБЫЧА</color>   <color=#FFE28A>");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", ">INTERIORS</color>   <color=#9AD8FF>", ">ИНТЕРЬЕРЫ</color>   <color=#9AD8FF>");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", ">RISK GRADE</color>  <color=#", ">РИСК</color>  <color=#");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", ">SCRAP BONUS</color> <color=#FFE28A>", ">БОНУС ЛОМА</color> <color=#FFE28A>");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", ">SECTOR:</color> ", ">СЕКТОР</color> ");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", ">STATUS</color>      <color=#FF7878>LOCKED (", ">СТАТУС</color>      <color=#FF7878>ЗАКРЫТО (");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", ">THREATS</color>     <color=#FFA899>", ">УГРОЗЫ</color>     <color=#FFA899>");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", ">TRIP COST</color>   ", ">ПЕРЕЛЁТ</color>   ");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", ">UNLOCK</color>      Meet a quota & pick its reward card.", ">ДОСТУП</color>      Выполните квоту и возьмите карту.");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", ">WEATHER</color>     ", ">ПОГОДА</color>     ");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", "AUTOPILOT ENGAGED", "АВТОПИЛОТ ВКЛЮЧЁН");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", "AWAITING CONFIRM", "ЖДУ РЕШЕНИЯ");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", "CLEAR SKIES", "ЧИСТОЕ НЕБО");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", "COMPANY HUB", "БАЗА КОМПАНИИ");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", "CURRENT ORBIT", "НА ОРБИТЕ");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", "MOON DOSSIER", "ДОСЬЕ ЛУНЫ");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", "ORBITAL SCAN · ", "СКАН ОРБИТЫ · ");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", "READY TO ROUTE", "ГОТОВ К ВЫЛЕТУ");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", "ROUTE BRIEFING", "О МАРШРУТЕ");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", "ROUTE LOCKED", "КУРС ЗАКРЫТ");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", "ROUTING CONFIRMED", "КУРС ПРИНЯТ");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", "SHIP LANDED", "НА ПОВЕРХНОСТИ");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~PopulateBriefingPanel", "SHORT ${0:N0}", "НЕ ХВАТАЕТ ${0:N0}");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RebuildCatalogAndPages", "ALL SECTORS ({0})", "ВСЕ СЕКТОРЫ ({0})");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshCloseupBox", "   RISK: <color=#", "   РИСК <color=#");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshCloseupBox", "  <color=#789A82>+{0} more...</color>", "  <color=#789A82>ещё {0}...</color>");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshCloseupBox", "←/→ switch", "←/→ выбор");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshCloseupBox", "↓ sites", "↓ объекты");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshCloseupBox", "<color=#78E8FF>SITE {0}/{1} · {2} ({3})</color>", "<color=#78E8FF>ОБЪЕКТ {0}/{1} · {2} ({3})</color>");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshCloseupBox", "<color=#7DFF9E>> CURRENT ORBIT</color>", "<color=#7DFF9E>> НА ОРБИТЕ</color>");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshCloseupBox", "<color=#7DFF9E>Clear</color>", "<color=#7DFF9E>Ясно</color>");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshCloseupBox", "<color=#7DFF9E>FREE ($0)</color>", "<color=#7DFF9E>БЕСПЛАТНО ($0)</color>");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshCloseupBox", "<color=#FF6464>${0:N0} (SHORT)</color>", "<color=#FF6464>${0:N0} (МАЛО СРЕДСТВ)</color>");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshCloseupBox", "<color=#FF7878>ROUTE LOCKED</color>", "<color=#FF7878>КУРС ЗАКРЫТ</color>");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshCloseupBox", ">[PLANET]</color>", ">[ПЛАНЕТА]</color>");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshCloseupBox", ">> PRESS ↓ OR ENTER FOR MOONS</color>", ">> ↓ ИЛИ ENTER — ЛУНЫ</color>");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshCloseupBox", ">> PRESS ENTER FOR BRIEFING</color>", ">> ENTER — СВОДКА</color>");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshCloseupBox", "BONUS: <color=#FFE28A>", "БОНУС <color=#FFE28A>");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshCloseupBox", "CARD: <color=#64FF98>+{0}% SCRAP VALUE</color>", "КАРТА <color=#64FF98>+{0}% К ЦЕНЕ ЛОМА</color>");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshCloseupBox", "COST: ", "ЦЕНА ");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshCloseupBox", "DAY: ", "ДЕНЬ ");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshCloseupBox", "FREE", "БЕСПЛ.");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshCloseupBox", "INTERIOR: <color=#9AD8FF>", "ОБЪЕКТ <color=#9AD8FF>");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshCloseupBox", "LOCKED", "ЗАКРЫТО");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshCloseupBox", "LOOT: <color=#FFE28A>", "ДОБЫЧА <color=#FFE28A>");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshCloseupBox", "ORBITING MOONS: <color=#{0}>{1}</color>", "ЛУН НА ОРБИТЕ <color=#{0}>{1}</color>");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshCloseupBox", "SECTOR: ", "СЕКТОР ");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshCloseupBox", "THREATS: <color=#FFA899>", "УГРОЗЫ <color=#FFA899>");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshCloseupBox", "WEATHER: ", "ПОГОДА ");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshGordionDock", "BUYS SCRAP", "ПРИНИМАЕТ ЛОМ");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshGordionDock", "SELLS SCRAP", "ПРОДАЁТ ЛОМ");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshHeaderAndTabs", "  ·  CLEAR SKIES ({0}d)", "  ·  ЧИСТОЕ НЕБО ({0} д.)");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshHeaderAndTabs", "<color=#{0}><b>[ ALL ({1}) ]</b></color>", "<color=#{0}><b>[ ВСЕ ({1}) ]</b></color>");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshHeaderAndTabs", "<color=#789A82>←/→ SECTOR:</color>  ", "<color=#789A82>←/→ СЕКТОР</color>  ");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshHeaderAndTabs", "<color=#789A82>←/→ SYSTEM:</color>  ", "<color=#789A82>←/→ СИСТЕМА</color>  ");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshHeaderAndTabs", "<color=#789A82>NAV:</color>  <color=#{0}>{1}</color>  ›  {2}  ›  <color=#{3}><b>[ {4} ]</b></color>  <color=#789A82>({5}/{6})</color>", "<color=#789A82>НАВ:</color>  <color=#{0}>{1}</color>  ›  {2}  ›  <color=#{3}><b>[ {4} ]</b></color>  <color=#789A82>({5}/{6})</color>");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshHeaderAndTabs", "<color=#789A82>NAV:</color>  ALL  ›  <color=#{0}>{1}</color>  ›  <color=#{2}><b>[ {3} ]</b></color>  <color=#789A82>({4}/{5})</color>", "<color=#789A82>НАВ:</color>  ВСЕ  ›  <color=#{0}>{1}</color>  ›  <color=#{2}><b>[ {3} ]</b></color>  <color=#789A82>({4}/{5})</color>");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshHeaderAndTabs", ">■FREE</color> <color=#", ">■БЕСПЛ.</color> <color=#");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshHeaderAndTabs", ">■HIGH</color> <color=#", ">■ДОРОГО</color> <color=#");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshHeaderAndTabs", ">■LOW</color> <color=#", ">■МАЛО</color> <color=#");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshHeaderAndTabs", ">■MAX</color>", ">■МАКС.</color>");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshHeaderAndTabs", ">■OPEN</color> <color=#", ">■ОТКР.</color> <color=#");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshHeaderAndTabs", ">■PAID</color> <color=#", ">■ПЛАТНО</color> <color=#");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshHeaderAndTabs", ">ALL</color>", ">ВСЕ</color>");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshHeaderAndTabs", "MOON", "ЛУНА");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshHeaderAndTabs", "STAR MAP", "КАРТА ЛУН");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshSideList", "<color=#688872>▲ +{0} more</color>", "<color=#688872>▲ ещё {0}</color>");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshSideList", "<color=#688872>▼ +{0} more</color>", "<color=#688872>▼ ещё {0}</color>");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~RefreshSideList", "MOONS ({0})", "ЛУНЫ ({0})");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~UpdateHintBar", "←/→ moons | Enter route | ↑ back | type moon", "←/→ луны | Enter курс | ↑ назад | имя луны");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~UpdateHintBar", "←/→ planets | ↓ sites | Enter route | ↑ back", "←/→ планеты | ↓ объекты | Enter курс | ↑ назад");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~UpdateHintBar", "←/→ planets | ↓/Enter moons | ↑ back | type moon", "←/→ планеты | ↓/Enter луны | ↑ назад | имя луны");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~UpdateHintBar", "←/→ planets | Enter route | ↑ back | type moon", "←/→ планеты | Enter курс | ↑ назад | имя луны");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~UpdateHintBar", "←/→ sectors | ↑/↓ browse | type moon + Enter | moons text", "←/→ секторы | ↑/↓ выбор | имя луны + Enter | moons text");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~UpdateHintBar", "←/→ systems | ↓ enter | type moon + Enter | moons text", "←/→ системы | ↓ вход | имя луны + Enter | moons text");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~UpdateHintBar", "←/→ systems | ↓ focus planet | ↑ back | type moon", "←/→ системы | ↓ планета | ↑ назад | имя луны");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~UpdateHintBar", "↑/↓ browse | Enter route | Backspace back | ←/→ sectors", "↑/↓ выбор | Enter курс | Backspace назад | ←/→ секторы");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~UpdateHintBar", "↑/↓ browse | type moon + Enter | starmap off | moons text", "↑/↓ выбор | имя луны + Enter | starmap off | moons text");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~UpdateNoMatchHint", "\"</color>  |  ↑/↓ browse | ←/→ sectors", "»</color>  |  ↑/↓ выбор | ←/→ секторы");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~UpdateNoMatchHint", "<color=#FF9C8A>no moon matches \"", "<color=#FF9C8A>нет луны «");
            Line("baconterminal~1.6.0~BaconTerminal.StarMapUi~UpdatePromptBarOnly", "> STANDBY", "> ОЖИДАНИЕ");
            Line("baconterminal~1.6.0~BaconTerminal.TerminalHelp~MoonPageLines", " and ", " и ");
            Line("baconterminal~1.6.0~BaconTerminal.TerminalHelp~MoonPageLines", "dangers", "угрозы");
            Line("baconterminal~1.6.0~BaconTerminal.TerminalHelp~MoonPageLines", "day length", "длина дня");
            Line("baconterminal~1.6.0~BaconTerminal.TerminalHelp~MoonPageLines", "likely loot and interiors", "добыча и интерьеры");
            Line("baconterminal~1.6.0~BaconTerminal.TerminalHelp~MoonPageLines", "likely loot", "добыча");
            Line("baconterminal~1.6.0~BaconTerminal.TerminalHelp~MoonPageLines", "weather bonus", "бонус погоды");
            Line("baconterminal~1.6.0~BaconTerminal.TerminalHelp~Text", ". Then CONFIRM or DENY.", ". Затем CONFIRM или DENY.");
            Line("baconterminal~1.6.0~BaconTerminal.TerminalHelp~Text", ">MOON NAME\nTo see a moon's ", ">НАЗВАНИЕ ЛУНЫ\nО луне ");
            Line("baconterminal~1.6.0~BaconTerminal.TerminalHelp~Text", ">SORT BONUS\nTo list moons with the best weather bonus first. SORT NONE puts the order back.", ">SORT BONUS\nЛуны с лучшим бонусом погоды идут первыми. SORT NONE вернёт исходный порядок.");
            Line("baconterminal~1.6.0~BaconTerminal.TerminalLook~Apply", "Terminal style:", "Стиль");
            Line("baconterminal~1.6.0~BaconTerminal.TerminalLook~Apply", "Terminal theme:", "Тема");
            Line("baconterminal~1.6.0~BaconTerminal.TerminalQuality~Apply", "Terminal quality:", "Чёткость");
            Line("daniel.lethalcompany.heavyscrap~0.3.2~HeavyScrap.Carry~ApplySlam", "Too heavy to lift alone. [E] again to drag it (slow and loud).", "Одному не поднять. Ещё раз [E], чтобы волочить груз. Медленно и шумно.");
            Line("daniel.lethalcompany.heavyscrap~0.3.2~HeavyScrap.Carry~ApplySlam", "Too heavy. It needs a second person on the other handle.", "Слишком тяжело. Нужен напарник у второй ручки.");
            Line("daniel.lethalcompany.heavyscrap~0.3.2~HeavyScrap.Carry~DrawHud", "[G] let go", "[G] отпустить");
            Line("daniel.lethalcompany.heavyscrap~0.3.2~HeavyScrap.Carry~DrawHud", "both crouch 1 s: set down      [G] let go", "Вместе присядьте на 1 с, чтобы поставить      [G] отпустить");
            Line("daniel.lethalcompany.heavyscrap~0.3.2~HeavyScrap.Carry~DrawHud", "Carrying with ", "Напарник ");
            Line("daniel.lethalcompany.heavyscrap~0.3.2~HeavyScrap.Carry~DrawHud", "Dragging it alone", "Тащите в одиночку");
            Line("daniel.lethalcompany.heavyscrap~0.3.2~HeavyScrap.Carry~LocalTryLift", "Hands full. Pocket what you're holding first.", "Сначала освободите руки.");
            Line("daniel.lethalcompany.heavyscrap~0.3.2~HeavyScrap.Carry~LocalTryLift", "Lifting... it needs someone on the other handle [E]", "Поднимаем… Напарник должен взяться за другую ручку [E]");
            Line("daniel.lethalcompany.heavyscrap~0.3.2~HeavyScrap.Carry~LocalUseDoor", "Your partner needs to be with you.", "Дождитесь напарника.");
            Line("daniel.lethalcompany.heavyscrap~0.3.2~HeavyScrap.Carry~ReasonText", "It slipped when you jumped. It crashed to the floor.", "При прыжке груз выскользнул и упал.");
            Line("daniel.lethalcompany.heavyscrap~0.3.2~HeavyScrap.Carry~ReasonText", "Let go.", "Вы отпустили груз.");
            Line("daniel.lethalcompany.heavyscrap~0.3.2~HeavyScrap.Carry~ReasonText", "On the counter.", "Груз на прилавке.");
            Line("daniel.lethalcompany.heavyscrap~0.3.2~HeavyScrap.Carry~ReasonText", "Set down.", "Груз поставлен.");
            Line("daniel.lethalcompany.heavyscrap~0.3.2~HeavyScrap.Carry~ReasonText", "Something grabbed one of you. It crashed to the floor.", "Одного из вас схватили. Груз упал.");
            Line("daniel.lethalcompany.heavyscrap~0.3.2~HeavyScrap.Carry~ReasonText", "The ship is leaving.", "Корабль улетает.");
            Line("daniel.lethalcompany.heavyscrap~0.3.2~HeavyScrap.Carry~ReasonText", "You lost your grip on it: walk steady together.", "Груз выскользнул. Идите в ногу.");
            Line("daniel.lethalcompany.heavyscrap~0.3.2~HeavyScrap.Carry~ReasonText", "You pulled it out of your partner's hands.", "Вы вырвали груз из рук напарника.");
            Line("daniel.lethalcompany.heavyscrap~0.3.2~HeavyScrap.Carry~ReasonText", "You split up. It crashed to the floor.", "Вы разошлись. Груз упал.");
            Line("daniel.lethalcompany.heavyscrap~0.3.2~HeavyScrap.Carry~ReasonText", "Your partner left. It crashed to the floor.", "Напарник ушёл. Груз упал.");
            Line("daniel.lethalcompany.heavyscrap~0.3.2~HeavyScrap.Carry~ReasonText", "Your partner went down. It crashed to the floor.", "Напарник погиб. Груз упал.");
            Line("daniel.lethalcompany.heavyscrap~0.3.2~HeavyScrap.Patches~Ladder", "Not up a ladder with that.", "С таким грузом на лестницу нельзя.");
            Line("daniel.lethalcompany.heavyscrap~0.3.2~HeavyScrap.Patches~UseTerminal", "Your hands are full.", "Руки заняты.");
            Line("daniel.lethalcompany.heavyscrap~0.3.2~HeavyScrap.Registry~BuildOne", "Lift together : [E]", "Поднять вдвоём [E]");
            Line("daniel.lethalcompany.heavyscrap~0.3.2~HeavyScrap.Registry~ScanText", "Value: ${0}\n{1:F0} lb · two-person lift", "Цена ${0}\n{1:F0} фунт. · поднять вдвоём");
            Line("local.paranoiamod~2.8.1~ParanoiaMod.FakeRadio~ShowCaption", "[SIGNAL LOST]", "[СИГНАЛ ПОТЕРЯН]");
            Line("local.paranoiamod~2.8.1~ParanoiaMod.TerminalHaunt+<AlertSequence>d__86~MoveNext", "EMERGENCY TRANSMISSION", "ЭКСТРЕННАЯ ПЕРЕДАЧА");
            Line("local.paranoiamod~2.8.1~ParanoiaMod.TerminalHaunt~BuildAlertSign", "EMERGENCY MESSAGE", "ТРЕВОЖНОЕ СООБЩЕНИЕ");
            Line("local.paranoiamod~2.8.1~ParanoiaMod.TerminalHaunt~BuildAlertSign", "WARNING", "ВНИМАНИЕ");
            Line("local.paranoiamod~2.8.1~ParanoiaMod.TerminalHaunt~TryStart", "UNSCHEDULED TRANSMISSION", "ВНЕПЛАНОВЫЙ СЕАНС СВЯЗИ");
            Line("local.paranoiamod~2.8.1~ParanoiaMod.WorldEvents+<FakeHudRoutine>d__46~MoveNext", "LOW OXYGEN", "МАЛО КИСЛОРОДА");
            Line("local.paranoiamod~2.8.1~ParanoiaMod.WorldEvents+<FakeHudRoutine>d__46~MoveNext", "WARNING", "ВНИМАНИЕ");
            Line("Tomatobird.ScrapOutside~2.0.2~LC_ScrapOutside.Patches.SpawnScrap~WaitForScrapToSpawn_Prefix", "Error spawning outside scrap! Check logs.", "Не удалось разместить лом снаружи. Проверьте журнал.");
            Line("Chaos.Diversity~3.1.0~DiversityRemastered.DiversityManager~SetupRound", "Locked\nThis door looks odd...", "Заперто\nСтранная какая-то дверь…");
            Line("Chaos.Diversity~3.1.0~DiversityRemastered.DiversityManager~SetupRound", "Use door : [LMB]\nThis door looks odd...", "Открыть дверь [ЛКМ]\nСтранная какая-то дверь…");
            Line("Chaos.Diversity~3.1.0~DiversityRemastered.Items.FloppyDisk~EquipItem", "Can be inserted in the Floppy Reader", "Вставьте дискету в дисковод.");
            Line("Chaos.Diversity~3.1.0~DiversityRemastered.Items.FloppyDisk~EquipItem", "Floppy Disks:", "Дискеты");
            Line("Chaos.Diversity~3.1.0~DiversityRemastered.Misc.FloppyReader~DisplayError", "Data corrupted. Can't read the disk's content.", "Данные повреждены. Не удалось прочитать дискету.");
            Line("Chaos.Diversity~3.1.0~DiversityRemastered.Misc.FloppyReader~PlayDataMissing", "Error reading floppy disk!", "Ошибка чтения дискеты!");
            Line("Chaos.Diversity~3.1.0~DiversityRemastered.Misc.FloppyReader~PlayDataMissing", "Error. Missing data to properly read the disk.", "Ошибка. Для чтения дискеты не хватает данных.");
            Line("Chaos.Diversity~3.1.0~DiversityRemastered.Player.PlayerRevamp~Update", "Break out! : [E]", "Вырваться! [E]");
            Line("Chaos.Diversity~3.1.0~DiversityRemastered.Player.PlayerRevamp~Update", "Free from head : [E]", "Снять с головы [E]");
            Line("Chaos.Diversity~3.1.0~DiversityRemastered.Player.PlayerRevamp~Update", "You are going insane!", "Ты сходишь с ума!");
            Line("Chaos.Diversity~3.1.0~DiversityRemastered.Player.PlayerRevamp~Update", "You are not going insane... Yet...", "Ты ещё в своём уме… Пока что…");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Enemies.CutieFlyAI+<HandleSpawningMonarch>d__14~MoveNext", "SEISMIC ACTIVITY DETECTED", "ОБНАРУЖЕНА СЕЙСМИЧЕСКАЯ АКТИВНОСТЬ");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Enemies.CutieFlyAI+<HandleSpawningMonarch>d__14~MoveNext", "WARNING", "ВНИМАНИЕ");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Enemies.QuestMasterAI+<DoGiveQuest>d__48~MoveNext", "And one more thing for you!", "И ещё кое-что для тебя!");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Items.CRPlanetUnlocker~ItemActivate", " could not be verified, Cancelling.", "» не подтверждены. Отмена.");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Items.CRPlanetUnlocker~ItemActivate", "Coordinates to ", "Координаты пункта «");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Items.CRPlanetUnlocker~ItemActivate", "Error", "Ошибка");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Items.Hoverboard~HandleToolTips", "Dismount Hoverboard : [", "Сойти с ховерборда [");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Items.Hoverboard~HandleToolTips", "Drop Hoverboard : [", "Бросить ховерборд [");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Items.Hoverboard~HandleToolTips", "Move Hoverboard : [", "Движение [");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Items.Hoverboard~HandleToolTips", "Switch Mode (Held) : [", "Сменить режим (в руках) [");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Items.Hoverboard~HandleToolTips", "Switch Mode (Mounted) : [", "Сменить режим (верхом) [");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Items.Hoverboard~HandleToolTips", "Up Boost : [", "Рывок вверх [");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Maps.CompactorToby~StartOrStopCompactingClientRpc", "Site machinery activated, anomaly levels rising.", "Оборудование запущено. Уровень аномальной активности растёт.");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Maps.CompactorToby~StartOrStopCompactingClientRpc", "Warning!", "Внимание!");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Maps.Merchant~SetupGrabbableTooltip", " coins.", " монет.");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Maps.Merchant~SetupGrabbableTooltip", "You can buy this for ", "Цена: ");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Maps.Merchant~SetupGrabbableTooltip", "You don't have enough money to buy this, stealing is not recommended.", "Не хватает денег. Воровать не советую.");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Maps.MerchantTipPad~CloseDonations", "Shop closed", "Магазин закрыт");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Maps.MerchantTipPad~ToggleDonationObjects", "Coins Tipped: {0}", "Чаевые: {0} монет");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Maps.Money~DisplayCoinMessage", "Denomination Analyser not located.\nPlease purchase one from the ship terminal to store currency.", "Анализатор номинала не найден.\nДля хранения денег купите его через терминал корабля.");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Maps.Money~DisplayCoinMessage", "Error - TP Failed", "Ошибка телепортации");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Maps.OxydeCrane~Awake", "Ship needs to be un-attached from the magnet.", "Сначала отсоедините корабль от магнита.");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Maps.SellingSally~SellAndDisplayItemProfitsRpc", "Rampant underground activity detected, evacuation recommended.", "Обнаружена сильная подземная активность. Рекомендуется эвакуация.");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Maps.SellingSally~SellAndDisplayItemProfitsRpc", "Warning!", "Внимание!");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Maps.ShreddingSarah~Start", "Hold item to Shred", "Возьмите предмет в руки");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Maps.ShreddingSarah~Start", "Shred item : [", "Измельчить предмет [");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Maps.TeslaShock~Start", "My PC hated making the visuals for this thing...", "Мой компьютер еле выдержал эти спецэффекты…");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Maps.TeslaShock~Start", "Tesla Shock", "Разряд Теслы");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Unlockables.SCP999GalAI~Update", "\nRevives Left: ", "\nОсталось воскрешений: ");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Unlockables.SCP999GalAI~Update", "Healing Cooldown: ", "До лечения: ");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Unlockables.SCP999GalAI~Update", "Heals Left: ", "Осталось лечений: ");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Unlockables.SCP999GalAI~Update", "Not enough charges!", "Не хватает зарядов!");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Unlockables.SCP999GalAI~Update", "Revives Left: ", "Осталось воскрешений: ");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Unlockables.ShockwaveGalAI~EndAttackAnimEvent", "DELILAH ATTACK CHARGES EXHAUSTED", "У ДАЛИЛЫ ЗАКОНЧИЛИСЬ ЗАРЯДЫ ДЛЯ АТАКИ");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Unlockables.ShockwaveGalAI~EndAttackAnimEvent", "WARNING", "ВНИМАНИЕ");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Unlockables.ShockwaveGalAI~HandleDroppingItem", "Scrap Delivered", "Лом доставлен");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Unlockables.ShockwaveGalAI~HandleDroppingItem", "Shockwave Gal has delivered the items given to her to the ship!", "Шоквейв доставила переданные ей предметы на корабль!");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Unlockables.TerminalGalAI+<RechargePlayerHeldEquipment>d__42~MoveNext", "Error", "Ошибка");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Unlockables.TerminalGalAI+<RechargePlayerHeldEquipment>d__42~MoveNext", "What you're holding cannot be charged", "Предмет в руках нельзя зарядить.");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Content.Weathers.GodRayManager~DoTheThingWithCollider", "Your body is melting.........", "Твоё тело плавится…");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.MiscScripts.InteractSeatable~Reset", "Sit down : [LMB]", "Сесть [ЛКМ]");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.MiscScripts.ShipAnimator+<WaitToReplaceClip>d__3~MoveNext", "All players found dead, rerouting back to company for a rest.", "Весь экипаж погиб. Возвращаемся в Компанию на отдых.");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.MiscScripts.ShipAnimator+<WaitToReplaceClip>d__3~MoveNext", "Warning", "ВНИМАНИЕ");
            Line("CodeRebirth~1.6.9~CodeRebirth.src.Util.CodeRebirthUtils+<SyncScanNodeParentRotationsAndFall>d__36~MoveNext", "Value: ${0}", "Стоимость: ${0}");
            Line("Epicool.InsanityRemastered~1.2.0~InsanityRemastered.General.HallucinationManager~PanicAttackSymptom", "Heartrate is at dangerous levels. Please seek help immediately.", "Пульс опасно высок. Немедленно обратитесь за помощью.");
            Line("Epicool.InsanityRemastered~1.2.0~InsanityRemastered.General.HallucinationManager~PanicAttackSymptom", "WARNING!", "Внимание!");
            Line("Epicool.InsanityRemastered~1.2.0~InsanityRemastered.Patches.HUDPatcher~_Update", "Heartrate is . Please exercise caution.", "Нарушение пульса. Будьте осторожны.");
            Line("Epicool.InsanityRemastered~1.2.0~InsanityRemastered.Patches.HUDPatcher~_Update", "Heartrate level is above normal. Please exercise caution.", "Пульс выше нормы. Будьте осторожны.");
            Line("Epicool.InsanityRemastered~1.2.0~InsanityRemastered.Patches.HUDPatcher~_Update", "WARNING!", "Внимание!");
            Line("Epicool.InsanityRemastered~1.2.0~InsanityRemastered.Patches.ItemPatcher~SetControlTipForPills", "Consume pills: [LMB]", "Принять таблетки: [ЛКМ]");
            Extra(harmony);
            int count=0;
            foreach (var group in map)
            {
                var parts=group.Key.Split('~');
                if (!Chainloader.PluginInfos.TryGetValue(parts[0], out var plugin) || plugin.Instance == null) continue;
                if (plugin.Metadata.Version.ToString()!=parts[1]) continue;
                try
                {
                    var type = plugin.Instance.GetType().Assembly.GetType(parts[2], false);
                    if (type==null) continue;
                    foreach (var method in type.GetMethods(Flags))
                    {
                        if (method.Name != parts[3] || method.ContainsGenericParameters || method.GetMethodBody()==null) continue;
                        Patches[method]=group.Value;
                        var caption = parts[2]=="ParanoiaMod.FakeRadio" && method.Name=="ShowCaption"
                            ? new HarmonyMethod(typeof(Localization), nameof(TranslateCaption)) : null;
                        harmony.Patch(method, prefix: caption, transpiler: new HarmonyMethod(typeof(Localization), nameof(Translate)));
                        count++;
                    }
                }
                catch (Exception e) { Logger.LogWarning(parts[2]+"."+parts[3]+" "+e.Message); }
            }
            Logger.LogInfo("RU UI methods patched "+count);
        }

        // Keep the original English pronunciation for Paranoia's speech synthesis.
        private static void TranslateCaption(ref string __1)
        {
            switch (__1)
            {
                case "Help... I need help... can anyone hear me?": __1="Помогите… Слышит меня кто-нибудь?"; break;
                case "Hello... please help... I can't... no": __1="Алло… помогите… я не могу… нет…"; break;
                case "Help me... they're already here...": __1="Помоги… они уже здесь…"; break;
                case "I'm here... where are you?": __1="Я здесь… а ты где?"; break;
                case "Where is everyone? I can't see anyone...": __1="Где все? Никого не вижу…"; break;
                case "It's me... I'm here... where are you now?": __1="Это я… я здесь… ты сейчас где?"; break;
                case "Don't go there... do you hear me? Don't go in there!": __1="Не ходи туда… слышишь меня? Не заходи туда!"; break;
                case "Don't go there... they're in there... don't...": __1="Не ходи туда… они там… не надо…"; break;
                case "I can see you...": __1="Я тебя вижу…"; break;
                case "You're not alone...": __1="Ты не один…"; break;
                case "Why are you alone...": __1="Почему ты один…"; break;
                case "Don't turn around...": __1="Не оборачивайся…"; break;
                case "sh... kr... there... ts... sh... no... kr": __1="ш… кр… там… ц… ш… нет… кр…"; break;
            }
        }

        // Harmony applies this at patch time, with no callbacks per drawn frame.
        private static IEnumerable<CodeInstruction> Translate(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            if (!Patches.TryGetValue(original, out var lines)) return instructions;
            var result = new List<CodeInstruction>();
            foreach (var instruction in instructions)
            {
                if (instruction.opcode==OpCodes.Ldstr && instruction.operand is string text && lines.TryGetValue(text,out var translated))
                    instruction.operand=translated;
                result.Add(instruction);
            }
            return result;
        }
    }
}

