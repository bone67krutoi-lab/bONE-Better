using System;
using System.Collections.Generic;
using System.Linq;
namespace IamgriBetter.History;
internal static class MajorArtRules
{
    private static readonly string[] Pgl={"pgl major","better major variant pglmajor","better major variant pglmajor2","better major variant pglmajor3"};
    private static readonly string[] Esl={"iem major","better major variant eslmajor","better major variant eslmajor2","better major variant iemmajor"};
    private static readonly string[] Star={"starladder major","better major variant starladder2"};
    internal static string[] Pool(string name,string logo)
    {
        string key=HistoryRules.Normalize(name)+HistoryRules.Normalize(logo);
        if(key.Contains("pgl")) return Pgl;
        if(key.Contains("starladder")) return Star;
        if(key.Contains("esl")||key.Contains("iem")||key.Contains("intelextrememasters")) return Esl;
        return Array.Empty<string>();
    }
    internal static bool AllowedFile(string file) => Pgl.Contains(file)||Esl.Contains(file)||Star.Contains(file);
    internal static string Choose(string existing,string name,string logo,Func<int,int> random)
    {
        if(AllowedFile(existing)) return existing;
        var pool=Pool(name,logo); return pool.Length==0?null:pool[random(pool.Length)];
    }
}
