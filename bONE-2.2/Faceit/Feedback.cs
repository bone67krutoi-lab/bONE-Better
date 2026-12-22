using UnityEngine;
using UnityEngine.UIElements;
using TMPro;
using static Bone.Faceit.Career;
namespace Bone.Faceit;

internal sealed partial class Page {
    // Lives on the document, independent of the tree that a click may replace.
    // It never owns a hit target or repeats the command.
    VisualElement pressGlow;
    float pressLife;
    void Acknowledge(UnityEngine.UIElements.Button target){
        var host=shared??this;
        if(target.panel==null||host.root==null)return;
        var r=target.worldBound;
        if(r.width<2||r.height<2||r.height>180)return;
        if(host.pressGlow==null){
            host.pressGlow=Box(host.root,"bone-feedback",0,0,r.width,r.height,"f5d37822",4);
            Outline(host.pressGlow,"f2d47b99");
        }
        var e=host.pressGlow;
        Place(e,r.x,r.y,r.width,r.height);
        Visible(e,true);e.style.opacity=1;
        host.pressLife=.17f;
    }
    void TickGlow(){
        if(pressLife<=0||pressGlow==null)return;
        pressLife-=Math.Min(.04f,Time.unscaledDeltaTime);
        if(pressLife<=0)Visible(pressGlow,false);
        else if(Plugin.Motion)pressGlow.style.opacity=Math.Min(1,pressLife/.115f);
    }

}