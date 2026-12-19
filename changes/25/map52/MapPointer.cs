using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CelestiX.StarMap
{
    internal sealed class MapPointer : IDisposable
    {
        private readonly object ui;
        private readonly Terminal terminal;
        private readonly RectTransform root,viewport,arrow,tag;
        private readonly TextMeshProUGUI hint,caption;
        private readonly MapCursor cursor;
        private readonly View view=new View();
        private readonly Gesture gesture=new Gesture();
        private MapTargets targets;
        private Target hovered;
        private Vector2 position;
        private float nextScan;
        private bool suspended,hiddenForKeys,entered;
        private string saved,shown;
        private bool disposed;

        public MapPointer(object ui,Terminal terminal,RectTransform root,RectTransform viewport)
        {
            this.ui=ui; this.terminal=terminal; this.root=root; this.viewport=viewport;
            position=root.InverseTransformPoint(viewport.TransformPoint(viewport.rect.center));
            hint=Api.Get<TextMeshProUGUI>(ui,"_hintText");
            float size=Mathf.Clamp(root.rect.width*.026f,9f,15f);
            arrow=Child("CelestiX.Pointer",root);
            arrow.sizeDelta=Vector2.one*size;
            cursor=arrow.gameObject.AddComponent<MapCursor>();
            cursor.raycastTarget=false;
            cursor.Style(0);
            tag=Child("Hover",arrow);
            var bg=tag.gameObject.AddComponent<Image>();
            bg.raycastTarget=false;
            bg.color=new Color32(4,17,14,244);
            tag.sizeDelta=new Vector2(Mathf.Min(125f,root.rect.width*.32f),size*1.35f);
            var rule=Child("Accent",tag);
            rule.anchorMin=Vector2.zero; rule.anchorMax=Vector2.up;
            rule.offsetMin=Vector2.zero; rule.offsetMax=new Vector2(1.6f,0);
            var mark=rule.gameObject.AddComponent<Image>();
            mark.raycastTarget=false;
            mark.color=Api.Get<Color>(ui,"_accent");
            var text=Child("Moon",tag);
            text.anchorMin=Vector2.zero; text.anchorMax=Vector2.one;
            text.offsetMin=new Vector2(5,0); text.offsetMax=new Vector2(-4,0);
            caption=text.gameObject.AddComponent<TextMeshProUGUI>();
            if (hint && hint.font) caption.font=hint.font;
            caption.color=new Color32(225,255,234,255);
            caption.richText=false;
            caption.alignment=TextAlignmentOptions.MidlineLeft;
            caption.enableAutoSizing=true;
            caption.fontSizeMax=Mathf.Clamp(size*.72f,6.6f,9f);
            caption.fontSizeMin=5;
            caption.enableWordWrapping=false;
            caption.overflowMode=TextOverflowModes.Ellipsis;
            caption.raycastTarget=false;
            tag.gameObject.SetActive(false);
        }

        private static RectTransform Child(string name,RectTransform parent)
        {
            var obj=new GameObject(name,typeof(RectTransform));
            obj.layer=parent.gameObject.layer;
            var rect=(RectTransform)obj.transform;
            rect.SetParent(parent,false);
            return rect;
        }

        public bool Alive => root && viewport && arrow;
        public bool Matches(object other,Terminal term) => ReferenceEquals(other,ui) && term==terminal;
        public void Invalidate()
        {
            targets=null;
            hovered=null;
            nextScan=0;
            view.Release();
            gesture.Cancel();
        }

        private void RestoreHints()
        {
            if (hint && shown!=null && hint.text==shown) hint.text=saved ?? "";
            shown=null; saved=null;
        }

        public void Suspend()
        {
            if (suspended) return;
            suspended=true;
            Invalidate();
            if (arrow) arrow.gameObject.SetActive(false);
            RestoreHints();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed=true;
            Suspend();
            if (arrow) UnityEngine.Object.Destroy(arrow.gameObject);
        }

        public void UpdateCamera(object owner,ref Vector2 center,ref float zoom)
        {
            if (!view.Manual || !ReferenceEquals(owner,ui) || !Alive || suspended || terminal.textAdded>0) return;
            // Keep the native render loop, starfield, orbit scaling and parallax. Only override
            // the target while dragging/zooming, using our cursor-pivoted interpolation.
            view.Advance(Time.unscaledDeltaTime,viewport.rect.width,viewport.rect.height);
            zoom=view.Zoom;
            center=new Vector2(view.X,view.Y);
            Api.Set(ui,"_camZoom",zoom);
            Api.Set(ui,"_camCenter",center);
        }

        private void BeginManual()
        {
            if (view.Manual) return;
            Vector2 center=Api.Get<Vector2>(ui,"_camCenter");
            view.Begin(center.x,center.y,Api.Get<float>(ui,"_camZoom"));
        }

        private Vector2 ToViewport(Vector2 pos)
            => (Vector2)viewport.InverseTransformPoint(root.TransformPoint(pos))-viewport.rect.center;

        public void Tick(Mouse mouse,float sensitivity)
        {
            if (disposed || !Alive || !root.gameObject.activeInHierarchy || !viewport.gameObject.activeInHierarchy ||
                Api.Get<object>(ui,"_layout")==null) { Suspend(); return; }
            Vector2 delta=mouse.delta.ReadValue();
            float wheel=mouse.scroll.ReadValue().y;
            bool left=mouse.leftButton.wasPressedThisFrame,right=mouse.rightButton.wasPressedThisFrame,
                 middle=mouse.middleButton.wasPressedThisFrame;
            bool mouseInput=delta.sqrMagnitude>.001f || wheel!=0 || left || right || middle;
            bool key=entered && Keyboard.current!=null && Keyboard.current.anyKey.wasPressedThisFrame;
            if (terminal.textAdded>0 || key || (hiddenForKeys && !mouseInput))
            {
                hiddenForKeys=entered;
                Suspend();
                return;
            }
            entered=true;
            hiddenForKeys=false;
            if (suspended)
            {
                suspended=false;
                arrow.gameObject.SetActive(true);
                // Ignore raw movement from focus changes; a subsequent delta is relative again.
                delta=Vector2.zero;
            }
            if (targets==null) targets=new MapTargets(ui,viewport);
            float gain=sensitivity*root.rect.width/Mathf.Max(320f,Screen.width*.72f);
            var bounds=root.rect;
            Vector2 previous=position;
            position+=delta*gain;
            position.x=Mathf.Clamp(position.x,bounds.xMin+1,bounds.xMax-1);
            position.y=Mathf.Clamp(position.y,bounds.yMin+1,bounds.yMax-1);
            arrow.localPosition=position;
            Vector3 world=root.TransformPoint(position);
            float now=Time.unscaledTime;
            if (mouseInput || gesture.Pressed!=0 || now>=nextScan)
            {
                hovered=targets.Pick(world,targets.Selected);
                nextScan=now+.06f;
            }
            bool pan=targets.CanPan(world);
            if (wheel!=0 && pan)
            {
                BeginManual();
                Vector2 pivot=ToViewport(position);
                view.Scroll(wheel,pivot.x,pivot.y);
                gesture.Cancel();
            }
            if (left || right || middle)
                gesture.Press(left?1:right?2:3,hovered?.Key ?? -1,position.x,position.y,pan);
            if (gesture.Pressed!=0)
            {
                float threshold=Mathf.Max(1f,2.4f*gain);
                gesture.Move(position.x,position.y,threshold);
                if (gesture.Dragging)
                {
                    BeginManual();
                    Vector2 drag=ToViewport(position)-ToViewport(previous);
                    view.Drag(drag.x,drag.y);
                }
                var button=gesture.Pressed==1?mouse.leftButton:gesture.Pressed==2?mouse.rightButton:mouse.middleButton;
                if (button.wasReleasedThisFrame || !button.isPressed)
                {
                    if (!button.wasReleasedThisFrame) gesture.Cancel();
                    else
                    {
                        var action=gesture.Release(hovered?.Key ?? -1,position.x,position.y,now,targets.Selected,
                            Mathf.Max(3f,7*gain));
                        if (Dispatch(action)) return;
                    }
                }
            }
            if (!disposed) Paint(bounds);
        }

        private bool Dispatch(ActionKind action)
        {
            switch(action)
            {
                case ActionKind.Select:
                    if (hovered!=null && !hovered.Locked)
                    {
                        view.Release();
                        targets.Select(hovered);
                        nextScan=0;
                    }
                    break;
                case ActionKind.Open:
                    if (targets.CanOpen(targets.Selected) && terminal.terminalInUse && terminal.textAdded==0)
                    {
                        view.Release();
                        // Same prefix and confirmation page as keyboard Enter. Never call Confirm,
                        // ChangeLevelServerRpc or a purchase API from the pointer.
                        terminal.OnSubmit();
                        return true;
                    }
                    break;
                case ActionKind.Reset:
                    view.Release();
                    targets.Back(true);
                    break;
                case ActionKind.Back:
                    if (!view.Manual) targets.Back(false);
                    view.Release();
                    break;
            }
            return false;
        }

        private void Paint(Rect bounds)
        {
            bool over=hovered!=null && !gesture.Dragging;
            cursor.Style(gesture.Dragging?2:over?1:0);
            if (tag.gameObject.activeSelf!=over) tag.gameObject.SetActive(over);
            if (over)
            {
                if (caption.text!=hovered.Name) caption.text=hovered.Name;
                Vector2 half=tag.sizeDelta*.5f;
                float px=position.x+2*half.x+12<bounds.xMax?half.x+10:-half.x-10;
                float py=position.y+2*half.y+4<bounds.yMax?half.y+3:-half.y-4;
                tag.localPosition=new Vector2(px,py);
            }
            if (!hint) return;
            string line=gesture.Dragging ? "Перемещение карты   ·   СКМ — общий вид" :
                over && hovered.Locked ? "Маршрут пока закрыт   ·   ПКМ — назад" :
                over && hovered.Level<0 ? "ЛКМ — приблизить систему   ·   ПКМ — назад" :
                over && hovered.Level==targets.Selected ? "ЛКМ или Enter — маршрут   ·   ПКМ — назад" :
                over ? "ЛКМ — выбрать   ·   Двойной клик — маршрут   ·   ПКМ — назад" :
                "ЛКМ — выбор / сдвиг   ·   Колесо — масштаб   ·   ПКМ — назад   ·   СКМ — обзор";
            if (shown!=hint.text) saved=hint.text;
            if (line!=hint.text) hint.text=line;
            shown=line;
        }
    }
}
