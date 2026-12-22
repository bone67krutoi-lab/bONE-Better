using HarmonyLib;
using System.Reflection;
using System.Reflection.Emit;
using TMPro;
using UnityEngine;
namespace Bone22;

// Only guard the delayed repair scheduled 600 frames after a successful
// repair. Manual repair, initial application and invalidated atlases are intact.
internal static class FontRefresh {
    static Func<TMP_FontAsset> main,body;
    static FieldInfo bold;
    static MethodInfo repair;
    static (IntPtr a,IntPtr b,IntPtr c,IntPtr atlas,IntPtr weight) signature;
    internal static void Attach(){
        var type=Plugin.TypeOf("GameFont");
        var fonts=Plugin.TypeOf("Fonts");
        main=AccessTools.PropertyGetter(fonts,"MainAsset").CreateDelegate<Func<TMP_FontAsset>>();
        body=AccessTools.PropertyGetter(fonts,"BodyAsset").CreateDelegate<Func<TMP_FontAsset>>();
        bold=AccessTools.Field(type,"_bold");
        repair=AccessTools.Method(type,"Repair");
        Plugin.Hooks.Patch(repair,postfix:new HarmonyMethod(typeof(FontRefresh),nameof(Record)));
        Plugin.Hooks.Patch(AccessTools.Method(type,"Tick"),transpiler:new HarmonyMethod(typeof(FontRefresh),nameof(Delayed)));
    }
    static (IntPtr,IntPtr,IntPtr,IntPtr,IntPtr) State(){
        var a=main();var b=body();var c=(TMP_FontAsset)bold.GetValue(null);
        if(a==null||b==null||c==null||a.atlasTexture==null||c.atlasTexture==null||
            a.atlasTexture!=b.atlasTexture||a.material==null||b.material==null||a.material.mainTexture!=b.material.mainTexture)return default;
        return (a.Pointer,b.Pointer,c.Pointer,a.atlasTexture.Pointer,c.atlasTexture.Pointer);
    }
    static void Record(){
        try{signature=State();}catch{signature=default;}
    }
    static void Verify(){
        try{
            if(signature!=default&&State()==signature&&main().atlasTexture.width>16&&
                ((TMP_FontAsset)bold.GetValue(null)).atlasTexture.width>16&&main().characterLookupTable.Count>10){
                Plugin.Info("Existing font atlases verified, skipped duplicate redraw");
                return;
            }
        }catch{}
        repair.Invoke(null,null);
    }
    static IEnumerable<CodeInstruction> Delayed(IEnumerable<CodeInstruction> instructions){
        foreach(var i in instructions){
            if(i.Calls(repair))i.operand=AccessTools.Method(typeof(FontRefresh),nameof(Verify));
            yield return i;
        }
    }
}