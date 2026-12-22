using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
namespace Bone22Checks;
public sealed partial class Check {
    // Exercise the same Button.OnPointerClick and UiClicks.Pump as the user.
    static void Press(string caption){
        var node=GameObject.Find("Kit_"+caption+"/Hit");
        if(node==null)throw new Exception("No active control for "+caption);
        var button=node.GetComponent<Button>();
        if(button==null||!button.IsInteractable())throw new Exception("Inactive control "+caption);
        button.OnPointerClick(new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left});
    }
    static void VerifyPreview(string team,string style,int count){
        var view=Find("Bone22.ClubKits");
        var node=(GameObject)Field(view,"modal");
        if(node==null||!node.activeInHierarchy||(string)Field(view,"style")!=style||
            (bool)Field(view,"dirty"))throw new Exception("Missing preview "+team+" "+style);
        int ready=0;
        foreach(var img in node.GetComponentsInChildren<Image>()){
            if(img.name!="Shirt"||!img.enabled||img.sprite==null)continue;
            string name=img.sprite.name;
            Note("Preview "+name);
            if(name.StartsWith("bONE22 ")&&name.Contains("|"+team+"|")&&name.EndsWith("|"+style))ready++;
        }
        if(ready!=count)throw new Exception("Preview count "+ready+" vs "+count);
    }
}