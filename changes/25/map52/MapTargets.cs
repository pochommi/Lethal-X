using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CelestiX.StarMap
{
    internal sealed class Target
    {
        public int Key, Level=-1, Body=-1, System=-1, NavBody=-1, Child=-1;
        public bool Locked;
        public string Name;
        public RectTransform Root, Label;
        public CanvasGroup Group, LabelGroup;
        public bool Secondary;
    }

    internal sealed class MapTargets
    {
        private readonly object ui;
        private readonly RectTransform viewport;
        private readonly Dictionary<int,Target> byLevel=new Dictionary<int,Target>();
        private readonly List<Target> moons=new List<Target>();
        private readonly List<Target> bodies=new List<Target>();
        private readonly List<(Image Pin,int Moon)> sites=new List<(Image,int)>();
        private RectTransform dock,secondDock,corner,card;
        private Target company,secondary;
        private bool hasSystems;

        public MapTargets(object ui,RectTransform viewport)
        {
            this.ui=ui; this.viewport=viewport;
            var layout=Api.Get<object>(ui,"_layout");
            var list=Api.Get<IList>(ui,"_moons");
            var widgets=Api.Get<IList>(ui,"_widgets");
            for (int i=0;i<list.Count;i++)
            {
                Target target=Moon(list[i]);
                moons.Add(target);
                if (i>=widgets.Count) continue;
                var w=widgets[i];
                target.Root=Api.Get<RectTransform>(w,"Root");
                target.Label=Api.Get<RectTransform>(w,"LabelRect");
                target.Group=Api.Get<CanvasGroup>(w,"Group");
                target.LabelGroup=Api.Get<CanvasGroup>(w,"LabelGroup");
                target.Secondary=Api.Get<bool>(w,"IsSecondarySite");
                var pins=Api.Get<List<Image>>(w,"SitePinImages");
                var indexes=Api.Get<List<int>>(w,"SitePinMoonIndices");
                if (pins!=null && indexes!=null)
                    for (int n=0;n<Math.Min(pins.Count,indexes.Count);n++)
                        if ((uint)indexes[n]<(uint)list.Count) sites.Add((pins[n],indexes[n]));
            }
            foreach (object w in Api.Get<IList>(ui,"_bodyWidgets"))
            {
                int index=Api.Get<int>(w,"Index");
                var body=Api.Get<object>(w,"Body");
                if (body==null) continue;
                var name=Api.Get<string>(body,"Label");
                bodies.Add(new Target { Key=-2-index, Body=index,
                    Root=Api.Get<RectTransform>(w,"Root"),Group=Api.Get<CanvasGroup>(w,"Group"),
                    Name=Clean(string.IsNullOrWhiteSpace(name)?Api.Get<string>(body,"Name"):name) });
            }
            var systems=Api.Get<IList>(layout,"Systems");
            hasSystems=systems!=null && systems.Count>0;
            if (hasSystems)
            {
                for (int i=0;i<systems.Count;i++)
                {
                    var system=systems[i];
                    int star=Api.Get<int>(system,"StarBodyIdx");
                    var entries=Api.Get<IList>(system,"Bodies");
                    foreach (var target in bodies) if (star>=0 && target.Body==star) target.System=i;
                    for (int j=0;j<entries.Count;j++)
                    {
                        var entry=entries[j];
                        int idx=Api.Get<int>(entry,"BodyIdx");
                        foreach (var target in bodies)
                            if (idx>=0 && target.Body==idx) { target.System=i; target.NavBody=j; }
                        int primary=Api.Get<int>(entry,"MoonIdx");
                        if (idx<0) Bind(primary,i,j,-1);
                        var child=Api.Get<List<int>>(entry,"ChildMoons");
                        for (int n=0;child!=null && n<child.Count;n++)
                            if (child[n]!=primary || idx>=0) Bind(child[n],i,j,n);
                    }
                }
            }
            var selling=(IList)Api.Call(ui,"GetDockedSellingMoons");
            if (selling.Count>0) company=Moon(selling[0]);
            if (selling.Count>1) secondary=Moon(selling[1]);
            dock=Rect("_gordionDockObj"); secondDock=Rect("_sell2RowObj");
            corner=Rect("_gordionCornerObj"); card=Rect("_closeupBox");
        }

        private RectTransform Rect(string field)
        {
            var obj=Api.Get<GameObject>(ui,field);
            return obj ? obj.transform as RectTransform : null;
        }
        private void Bind(int idx,int system,int body,int child)
        {
            if ((uint)idx>=(uint)moons.Count) return;
            Target target=moons[idx];
            target.System=system;
            target.NavBody=body;
            target.Child=child;
        }
        private static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("<","").Replace(">","").Replace("\n"," ").Replace("\r"," ");
        }
        private Target Moon(object moon)
        {
            int id=Api.Get<int>(moon,"LevelId");
            if (byLevel.TryGetValue(id,out var target)) return target;
            bool locked=Api.Get<bool>(moon,"IsLocked");
            target=new Target {Level=id,Key=id,Locked=locked,
                Name=locked?"Закрытая луна":Clean(Api.Get<string>(moon,"FullName"))};
            byLevel[id]=target;
            return target;
        }

        internal static bool Inside(RectTransform r,Vector3 world)
            => r && r.gameObject.activeInHierarchy && r.rect.Contains(r.InverseTransformPoint(world));

        private static float Distance(RectTransform r,Vector3 world)
        {
            if (!r || !r.gameObject.activeInHierarchy) return float.MaxValue;
            var rect=r.rect;
            float radius=Mathf.Max(.5f,Mathf.Min(rect.width,rect.height)*.5f);
            var d=(Vector2)r.InverseTransformPoint(world)-rect.center;
            return d.sqrMagnitude/(radius*radius);
        }

        internal bool CanPan(Vector3 world) =>
            Inside(viewport,world) && !Inside(card,world) && !Inside(corner,world);

        internal Target Pick(Vector3 world,int selected)
        {
            if (Inside(secondDock,world)) return secondary;
            if (Inside(dock,world) || Inside(corner,world)) return company;
            if (Inside(card,world))
                return byLevel.TryGetValue(selected,out var focused) ? focused : null;
            if (!Inside(viewport,world))
            {
                foreach (var row in Plugin.Rows)
                    if (Inside(row.Key,world)) return Moon(row.Value);
                return null;
            }
            float nearest=1.6f;
            Target best=null;
            foreach (var site in sites)
            {
                if (!site.Pin || !site.Pin.isActiveAndEnabled || site.Pin.color.a<.15f) continue;
                float r=Distance(site.Pin.rectTransform,world);
                if (r<nearest) {nearest=r;best=moons[site.Moon];}
            }
            if (best!=null) return best;
            Target label=null;
            float labelDistance=float.MaxValue;
            foreach (var target in moons)
            {
                if (target.Group && target.Group.alpha<.12f) continue;
                if (!target.Secondary)
                {
                    float d=Distance(target.Root,world);
                    if (d<nearest) { nearest=d;best=target; }
                }
                if (target.LabelGroup && target.LabelGroup.alpha>.45f && Inside(target.Label,world))
                {
                    float d=Distance(target.Label,world);
                    if (d<labelDistance) { labelDistance=d;label=target; }
                }
            }
            if (best!=null || label!=null) return best ?? label;
            foreach (var target in bodies)
            {
                if (target.System<0 || (target.Group && target.Group.alpha<.14f)) continue;
                float d=Distance(target.Root,world);
                if (d<nearest) { nearest=d;best=target; }
            }
            return best;
        }

        internal int Selected => Api.Get<int>(ui,"_arrowFocusLevelId");

        internal void Select(Target target)
        {
            if (target==null || target.Locked) return;
            if (hasSystems)
            {
                int level=target.System<0 ? 0 : target.NavBody<0 ? 1 : target.Child<0 ? 2 : 3;
                Api.Set(ui,"_navLevel",level);
                Api.Set(ui,"_navSystemIdx",target.System);
                Api.Set(ui,"_navBodyIdx",target.NavBody);
                Api.Set(ui,"_navChildIdx",target.Child);
                Api.Call(ui,"SyncNavSelection",true);
            }
            // Native arrow selection also supports selling moons not in the primary layout.
            if (target.Level>=0 && (!hasSystems || Selected!=target.Level))
            {
                Api.Set(ui,"_arrowFocusLevelId",target.Level);
                Api.Call(ui,"UpdateHintBar");
                Api.Call(ui,"RefreshSideList");
                Api.Call(ui,"RefreshGordionDock");
            }
        }

        internal void Back(bool reset)
        {
            if (hasSystems && (reset || Selected<0 || Convert.ToInt32(Api.Get<object>(ui,"_navLevel"))>0))
                Api.Call(ui,reset?"ResetNavToAll":"NavUp");
            else
            {
                Api.Set(ui,"_arrowFocusLevelId",-1);
                Api.Set(ui,"_typedFocusIdx",-1);
                if (reset) Api.Call(ui,"SwitchToPage",0);
                else Api.Call(ui,"RefreshHeaderAndTabs");
            }
        }

        internal bool CanOpen(int selected) => selected>=0 && byLevel.TryGetValue(selected,out var target)
                                               && !target.Locked;
    }
}
