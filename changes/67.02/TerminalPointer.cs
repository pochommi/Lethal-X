using UnityEngine;
using UnityEngine.UI;

namespace CelestiX {
// Parent the pointer to the stationary terminal viewport. Its tip and TMP
// glyphs share the same Canvas, even on a world-space render texture.
public sealed class TerminalPointer : MaskableGraphic {
    bool active;
    public void Hover(bool value) {
        if(value==active)return;
        active=value;SetVerticesDirty();
    }
    protected override void OnPopulateMesh(VertexHelper mesh) {
        mesh.Clear();
        var size=rectTransform.rect.width;
        Tri(mesh,size,-.08f,.1f,.04f,-.99f,.74f,-.62f,new Color32(2,15,12,255));
        Tri(mesh,size,0,0,.1f,-.82f,.59f,-.58f,active?new Color32(255,222,102,255):new Color32(211,255,225,255));
    }
    static void Tri(VertexHelper m,float s,float x1,float y1,float x2,float y2,float x3,float y3,Color32 ink){
        int n=m.currentVertCount;
        m.AddVert(new Vector3(x1*s,y1*s),ink,Vector2.zero);
        m.AddVert(new Vector3(x2*s,y2*s),ink,Vector2.zero);
        m.AddVert(new Vector3(x3*s,y3*s),ink,Vector2.zero);
        m.AddTriangle(n,n+1,n+2);
    }
}
}
