using System.Collections;
using System.Reflection;
using UnityEngine;
namespace Bone.Faceit;

// Projection only. Keep the game's window manager, reporting, contracts and club actions as owners.
internal sealed partial class Career {
    readonly Dictionary<string,FieldInfo> access=new();
    readonly Dictionary<string,MethodInfo> actions=new();
    internal Type Component(string name)=>Sidebar.Assembly.GetType(name)??type.Assembly.GetType("IamgriBetter.History."+name,true);
    internal T ReadUI<T>(string screen,string name){
        var key=screen+"/"+name;
        if(!access.TryGetValue(key,out var f))access[key]=f=Component(screen).GetField(name,S);
        return f?.GetValue(null) is T t?t:default;
    }
    internal static T Value<T>(object source,string key){
        if(source==null)return default;
        var t=source.GetType();
        var value=t.GetField(key,S|BindingFlags.Instance)?.GetValue(source)??t.GetProperty(key,S|BindingFlags.Instance)?.GetValue(source);
        return value is T v?v:default;
    }
    internal object Use(string screen,string name,params object[] args){
        var k=screen+"/"+name;
        if(!actions.TryGetValue(k,out var m))actions[k]=m=Component(screen).GetMethod(name,S,null,args.Select(a=>a.GetType()).ToArray(),null)??throw new MissingMethodException(k);
        return m.Invoke(null,args);
    }
    internal static IEnumerable<object> Items(object value)=>(value as IEnumerable)?.Cast<object>()??Enumerable.Empty<object>();
    internal static object InvokeRow(object o,string method,params object[] args)=>
        o.GetType().GetMethod(method,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Invoke(o,args);
    internal void Navigate(string target,string id)=>Use("Nav",target,id);
}