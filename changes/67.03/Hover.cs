using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;
using System.Collections;
using System.Collections.Generic;
namespace CelestiX {
public sealed partial class ShipBridge {
 static TerminalPointer mapArrow;
 static TMP_Text highlighted;
 static string normalRow,weatherRow;
 static readonly Dictionary<string,string> forecasts=new Dictionary<string,string>();
 static void ResetRow(){
    if(highlighted && highlighted.text==weatherRow)highlighted.text=normalRow;
    highlighted=null;
 }
 static void EndForecast(){
    ResetRow(); forecasts.Clear();
    if(mapArrow)Destroy(mapArrow.gameObject);
    mapArrow=null;
 }
 static void HoverForecast(object ui){
    var mouse=Mouse.current;
    if(mouse==null || !Application.isFocused)return;
    var area=Read(ui,"_sideRowsRect") as RectTransform;
    if(!area || !area.gameObject.activeInHierarchy){
        if(mapArrow)mapArrow.gameObject.SetActive(false);
        ResetRow();return;
    }
    var delta=mouse.delta.ReadValue();
    if(!mapArrow && delta.sqrMagnitude<.001f)return;
    var panel=(RectTransform)area.parent;
    if(!mapArrow){
        var go=new GameObject("CelestiX.MapCursor",typeof(RectTransform));
        go.layer=area.gameObject.layer;
        go.transform.SetParent(panel,false);
        go.AddComponent<UnityEngine.UI.LayoutElement>().ignoreLayout=true;
        mapArrow=go.AddComponent<TerminalPointer>();
        mapArrow.raycastTarget=false;
        mapArrow.rectTransform.localPosition=panel.rect.center;
    }
    if(!mapArrow.gameObject.activeSelf)mapArrow.gameObject.SetActive(true);
    var cursor=mapArrow.rectTransform;
    var rect=panel.rect;
    var pos=(Vector2)cursor.localPosition+delta*(rect.height/Mathf.Max(240,Screen.height*.72f));
    cursor.localPosition=new Vector2(Mathf.Clamp(pos.x,rect.xMin,rect.xMax),Mathf.Clamp(pos.y,rect.yMin,rect.yMax));
    cursor.sizeDelta=Vector2.one*rect.height*.035f;
    TMP_Text hit=null;
    if(Read(ui,"_sideRows") is IList rows)
        for(int i=0;i<rows.Count;i++){
            var label=Read(rows[i],"LabelText") as TMP_Text;
            if(label && label.isActiveAndEnabled && label.rectTransform.rect.Contains(label.rectTransform.InverseTransformPoint(cursor.position))){
                hit=label;break;
            }
        }
    if(hit==highlighted && (!hit || hit.text==weatherRow))return;
    ResetRow();
    if(hit && forecasts.TryGetValue(hit.text,out string forecast)){
        highlighted=hit;normalRow=hit.text;
        hit.text=weatherRow=normalRow+"  <color=#FFD859>Погода — "+forecast+"</color>";
    }
    mapArrow.Hover(highlighted!=null);
 }
}
}
