using System;

namespace CelestiX.StarMap
{
    // Coordinates are local units on BaconTerminal's viewport, relative to its centre.
    internal sealed class View
    {
        public const float MinimumZoom=.65f, MaximumZoom=8f;
        public float X, Y, Zoom, Target;
        public bool Manual;
        private float pivotX, pivotY;
        private static float Limit(float v,float min,float max) => Math.Max(min,Math.Min(max,v));
        public void Release() { Manual=false; }
        public void Begin(float centerX,float centerY,float zoom)
        {
            if (Manual) return;
            X=centerX; Y=centerY;
            Target=Zoom=Limit(zoom,MinimumZoom,MaximumZoom);
            Manual=true;
        }
        public void Scroll(float raw,float cursorX,float cursorY)
        {
            // Different Input System releases deliver 120, 1 or fractional units per notch.
            float notches=Math.Abs(raw)>8 ? raw/120f : raw;
            notches=Limit(notches,-4f,4f);
            Target=Limit(Target*(float)Math.Pow(1.23f,notches),MinimumZoom,MaximumZoom);
            pivotX=cursorX; pivotY=cursorY;
        }
        public void Drag(float dx,float dy)
        {
            X-=dx/Zoom; Y-=dy/Zoom;
            pivotX+=dx; pivotY+=dy;
        }
        public void Advance(float seconds,float width,float height)
        {
            if (!Manual) return;
            float k=1f-(float)Math.Exp(-20f*Limit(seconds,0,.2f));
            float z=Zoom+(Target-Zoom)*k;
            if (Math.Abs(z-Target)<.001f) z=Target;
            float d=1f/Zoom-1f/z;
            X+=pivotX*d; Y+=pivotY*d;
            Zoom=z;
            // Keep at least a strip of the galaxy reachable at every scale.
            float span=.50f+.28f/z;
            X=Limit(X,-width*span,width*span);
            Y=Limit(Y,-height*span,height*span);
        }
    }

    internal enum ActionKind { None, Select, Open, Back, Reset }

    internal sealed class Gesture
    {
        public const int None=-1;
        public int Pressed { get; private set; }
        public bool Dragging { get; private set; }
        private bool canDrag;
        private float startX,startY;
        private int downKey= None;
        private int clickKey= None;
        private float clickTime,clickX,clickY;

        public void Cancel()
        {
            Pressed=0;
            Dragging=canDrag=false;
            clickKey=downKey=None;
        }

        public void Press(int button,int key,float x,float y,bool onMap)
        {
            Pressed=button; downKey=key; startX=x; startY=y; canDrag=onMap; Dragging=false;
        }

        public void Move(float x,float y,float threshold)
        {
            if (Pressed==0 || Dragging) return;
            float dx=x-startX,dy=y-startY;
            if (dx*dx+dy*dy<=threshold*threshold) return;
            if (!canDrag) { Cancel(); return; }
            Dragging=true;
            clickKey=None;
        }

        public ActionKind Release(int key,float x,float y,float now,int selected,float radius)
        {
            int button=Pressed;
            Pressed=0;
            if (Dragging || button==0) { Cancel(); return ActionKind.None; }
            if (button==2) { Cancel(); return ActionKind.Back; }
            if (button==3) { Cancel(); return ActionKind.Reset; }
            float dx=x-clickX,dy=y-clickY;
            // A first click animates the map. A rapid second click stays attached to the
            // original moon and cannot accidentally route to a body that slid under the pointer.
            bool repeat=clickKey>=0 && clickKey==selected && now-clickTime<=.4f &&
                        dx*dx+dy*dy<=radius*radius;
            if (repeat) { Cancel(); return ActionKind.Open; }
            if (key==None || key!=downKey) { Cancel(); return ActionKind.None; }
            clickKey=key; clickTime=now; clickX=x; clickY=y;
            return key>=0 && key==selected ? ActionKind.Open : ActionKind.Select;
        }
    }
}
