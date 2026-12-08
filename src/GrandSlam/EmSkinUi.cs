using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IamgriGrandSlam;

internal sealed class EmSkinUi
{
	internal readonly Assembly Core;

	private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

	private sealed record Invocation(Type[] Arguments, MethodInfo Method);
	private readonly Dictionary<(Type Owner, string Name, int Count), List<Invocation>> methods = new();
	private Func<string,Transform,bool,GameObject> newUi;
	private Action<RectTransform,float,float,float,float> place,inset;
	private Func<GameObject,uint,uint,float,Image> dress;
	private Func<GameObject,string,float,bool,TextAlignmentOptions,uint,TMP_Text> addText;
	private Action<TMP_Text> heavy;
	private Action<TMP_Text,string,uint> setText;
	private T Bind<T>(string type,string name) where T:Delegate
		=> HarmonyLib.AccessTools.Method(Type(type),name).CreateDelegate<T>();

	internal uint Accent => (uint)Static("ButtonSkin", "Accent");

	internal EmSkinUi(Assembly core)
	{
		Core = core;
	}

	internal static Assembly? ActiveCore() => IamgriBetter.BetterPlugin.ActiveCore();

    private readonly Dictionary<string,Type> types=new();
    private readonly Dictionary<(string,string),MemberInfo?> members=new();

    internal Type Type(string name)
    {
        if(!types.TryGetValue(name,out var type))types[name]=type=Core.GetType(name,throwOnError:true);
        return type;
    }

    internal object? Static(string type,string name)
    {
        if(!members.TryGetValue((type,name),out var member)){
            var owner=Type(type);
            member=(MemberInfo?)owner.GetField(name,Any)??owner.GetProperty(name,Any);
            members[(type,name)]=member;
        }
        return member switch { FieldInfo field=>field.GetValue(null),PropertyInfo property=>property.GetValue(null),_=>null };
    }

    internal static object? Field(object item, string name)
	{
		return item.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(item);
	}

	internal static T Field<T>(object item, string name)
	{
		return (T)Field(item, name);
	}

	internal static void Set(object item, string name, object? value)
	{
		item.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).SetValue(item, value);
	}

	internal object? Call(string type, string method, params object?[] args)
	{
		return Invoke(Type(type), null, method, args);
	}

	internal object? CallOn(object instance, string method, params object?[] args)
	{
		return Invoke(instance.GetType(), instance, method, args);
	}

	private object? Invoke(Type type, object? instance, string name, object?[] args)
	{
		string name2 = name;
		object?[] args2 = args;
		var key = (type, name2, args2.Length);
		MethodInfo value = null;
		if (methods.TryGetValue(key, out var overloads))
			foreach (var entry in overloads)
			{
				bool same = true;
				for (int i = 0; i < args2.Length; i++)
					if (entry.Arguments[i] != args2[i]?.GetType()) { same = false; break; }
				if (same) { value = entry.Method; break; }
			}
		if (value == null)
		{
			value = type.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Single((MethodInfo m) => m.Name == name2 && !m.IsGenericMethod && m.GetParameters().Length == args2.Length && m.GetParameters().Select((ParameterInfo p, int i) => args2[i] == null || p.ParameterType.IsInstanceOfType(args2[i])).All((bool x) => x));
			if (overloads == null) methods[key] = overloads = new();
			var argumentTypes = new Type[args2.Length];
			for (int i = 0; i < args2.Length; i++) argumentTypes[i] = args2[i]?.GetType();
			overloads.Add(new Invocation(argumentTypes, value));
		}
		try
		{
			return value.Invoke(instance, args2);
		}
		catch (TargetInvocationException ex)
		{
			throw new InvalidOperationException(type.Name + "." + name2 + ": " + ex.InnerException?.Message, ex.InnerException ?? ex);
		}
	}

	internal uint Colour(string name)
	{
		return (uint)Static("Theme", name);
	}

	internal GameObject New(string name, Transform parent, bool active = true)
	{
		return (newUi??=Bind<Func<string,Transform,bool,GameObject>>("UiKit","NewUI"))(name,parent,active);
	}

	internal void Place(GameObject go, float x, float y, float w, float h)
	{
		(place??=Bind<Action<RectTransform,float,float,float,float>>("UiKit","Place"))(go.GetComponent<RectTransform>(),x,y,w,h);
	}

	internal void Place(TMP_Text t, float x, float y, float w, float h)
	{
		(place??=Bind<Action<RectTransform,float,float,float,float>>("UiKit","Place"))(t.rectTransform,x,y,w,h);
	}

	internal void Inset(GameObject go, float l, float r, float t, float b)
	{
		(inset??=Bind<Action<RectTransform,float,float,float,float>>("UiKit","Inset"))(go.GetComponent<RectTransform>(),l,r,t,b);
	}

	internal Image Dress(GameObject go, uint fill, uint line = 1u, float radius = 14f)
	{
		return (dress??=Bind<Func<GameObject,uint,uint,float,Image>>("Cards","Dress"))(go,fill,line,radius);
	}

	internal TMP_Text Text(GameObject parent, string name, string text, float size, bool bold, uint colour, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
	{
		TMP_Text tMP_Text = (addText??=Bind<Func<GameObject,string,float,bool,TextAlignmentOptions,uint,TMP_Text>>("UiKit","AddText"))
			(New(name,parent.transform),text,size,bold,align,colour);
		if (bold)
		{
			(heavy??=Bind<Action<TMP_Text>>("Look","Heavy"))(tMP_Text);
		}
		return tMP_Text;
	}

	internal TMP_Text Label(GameObject parent, string name, string text)
	{
		return (TMP_Text)Call("Look", "Label", parent, name, text, 10.5f, Colour("DimText"));
	}

	internal TMP_Text Title(GameObject card, string title)
	{
		return (TMP_Text)Call("Look", "Title", card, title);
	}

	internal void SetText(TMP_Text text, string value, uint colour = 0u)
	{
		(setText??=Bind<Action<TMP_Text,string,uint>>("PlayerMain","SetText"))(text,value,colour);
	}

	internal void Tint(Graphic g, uint col)
	{
		Call("UiKit", "Tint", g, col);
	}

	internal void Forget(List<IntPtr> clicks)
	{
		foreach (IntPtr click in clicks)
		{
			Call("UiClicks", "Forget", click);
		}
		clicks.Clear();
	}

	internal object NewRow(Transform parent, string name, Action click, List<IntPtr> clicks)
	{
		return Call("Look", "NewRow", parent, name, click, clicks);
	}

	internal void PlaceRow(object row, float x, float y, float w, float h)
	{
		Call("Look", "PlaceRow", row, x, y, w, h);
	}

	internal void MarkRow(object row, bool chosen, bool mine)
	{
		Call("Look", "MarkRow", row, chosen, mine);
	}

	internal GameObject Head(Transform parent, string name, float x, float y, float w, float h)
	{
		return (GameObject)Call("Look", "HeadBand", parent, name, x, y, w, h);
	}

	internal TMP_Text Column(GameObject head, string name, string value, TextAlignmentOptions align)
	{
		return (TMP_Text)Call("Look", "ColHead", head, name, value, align);
	}

	internal TMP_Text Wrapped(GameObject parent, string name, string text, float size, uint colour)
	{
		TMP_Text tMP_Text = Text(parent, name, text, size, bold: false, colour, TextAlignmentOptions.TopLeft);
		tMP_Text.enableWordWrapping = true;
		return tMP_Text;
	}

	internal void AddSidebarDefinition()
	{
		(string, string[])[] array = ((string, string[])[])Static("Sidebar", "Groups");
		for (int i = 0; i < array.Length; i++)
		{
			(string, string[]) tuple = array[i];
			List<string> list = tuple.Item2.Where((string k) => k != "emgrandslam").ToList();
			array[i] = (tuple.Item1, list.ToArray());
		}
		((IDictionary)Static("Sidebar", "Fallback"))["emgrandslam"] = "Grand Slam";
		IDictionary dictionary = (IDictionary)Static("Sidebar", "_icons");
		dictionary["nav-emgrandslam"] = Call("Sidebar", "Icon", "menu-trophy");
		dictionary["nav-emgrandslam-glow"] = Call("Sidebar", "Icon", "menu-trophy-glow");
	}
}
