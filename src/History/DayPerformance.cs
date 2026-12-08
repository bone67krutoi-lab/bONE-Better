using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using IamgriGrandSlam;

namespace IamgriBetter.History;

internal static class DayPerformance
{
    private const string PerfBoost = "local.em2026.perfboost";
    private static ConfigEntry<int> poolDays;
    private static ConfigEntry<bool> fastPool;
    private static Func<string,string> bloc;
    private static Func<DataPlayer,float> calling;
    private static bool failed;

    internal static void Initialize(ConfigFile config)
    {
        fastPool=config.Bind("Performance","FastAiPlayerPool",true,
            "Build EMSkin's daily national transfer pools in roster order with fewer allocations. Restart after changing.");
        poolDays=config.Bind("Performance","SoloAiPoolDays",1,
            new ConfigDescription("Maximum age in game days of a single-player shortlist. 1 reads current attributes every day. Higher values can retain yesterday's player ratings.",
                new AcceptableValueRange<int>(1,3)));
    }

    internal static void Attach(EmSkinUi ui,Harmony patches)
    {
        if(!fastPool.Value || IL2CPPChainloader.Instance.Plugins.ContainsKey(PerfBoost))return;
        var identity=ui.Type("AiIdentity");
        if(identity==null)return;
        var method=AccessTools.Method(identity,"Pool",Type.EmptyTypes);
        var candidate=identity.GetNestedType("Cand",BindingFlags.NonPublic);
        if(candidate==null)return;
        var pool=typeof(Dictionary<,>).MakeGenericType(typeof(string),typeof(List<>).MakeGenericType(candidate));
        if(method?.ReturnType!=pool || AccessTools.Field(identity,"_pool")?.FieldType!=pool)return;
        bloc=AccessTools.Method(identity,"Bloc",new[]{typeof(string)}).CreateDelegate<Func<string,string>>();
        calling=AccessTools.Method(ui.Type("SquadNeeds"),"CallingOf",new[]{typeof(DataPlayer)}).CreateDelegate<Func<DataPlayer,float>>();
        var adapter=typeof(PoolBuilder<>).MakeGenericType(candidate);
        AccessTools.Method(adapter,"Prepare").Invoke(null,null);
        failed=false;
        patches.Patch(method,prefix:new HarmonyMethod(AccessTools.Method(adapter,"Read")));
    }

    // The candidate type belongs to the reloadable EMSkin assembly. Bind its fields once.
    // Each candidate then costs one object, with no reflection or per-property closures.
    private static class PoolBuilder<T> where T:class
    {
        private delegate T Make(string id,string team,string country,float rating,float potential,float calling,int age,int ers);
        private static Make make;
        private readonly record struct World(string Slot,IntPtr Players,IntPtr Teams,int PlayerCount,int TeamCount,long Offers,int Deals,int Listings);
        private sealed record Snapshot(World World,DateTime Day,Dictionary<string,List<T>> Pool);
        private static volatile Snapshot previous;

        internal static void Prepare()
        {
            string[] names={"Id","Team","Country","Rating","Pot","Calling","Age","TeamErs"};
            var args=new ParameterExpression[names.Length];
            var members=new MemberBinding[names.Length];
            for(int i=0;i<names.Length;i++){
                var field=typeof(T).GetField(names[i]);
                args[i]=Expression.Parameter(field.FieldType,names[i]);
                members[i]=Expression.Bind(field,args[i]);
            }
            make=Expression.Lambda<Make>(Expression.MemberInit(Expression.New(typeof(T)),members),args).Compile();
            previous=null;
        }

        internal static bool Read(ref Dictionary<string,List<T>> ____pool,ref Dictionary<string,List<T>> __result)
        {
            if(____pool!=null){__result=____pool;return false;}
            if(failed)return true;
            try{
                var players=DataBase<DataPlayers,DataPlayer>.List?.TryCast<Il2CppSystem.Collections.Generic.List<DataPlayer>>();
                if(players==null || players.Count==0)return true;
                int days=poolDays.Value;
                bool reuse=days>1 && !GlobalValues.IsDefaultDB;
                World world=default;
                DateTime day=default;
                if(reuse){
                    var teams=DataBase<DataTeams,DataTeam>.List?.TryCast<Il2CppSystem.Collections.Generic.List<DataTeam>>();
                    world=new World(SlotController.CurrentSlot,players.Pointer,teams?.Pointer??IntPtr.Zero,players.Count,
                        teams?.Count??0,DataOffers.OfferActivityVersion,DataOffers.ContractTransfers?.Count??0,DataOffers.Pricelist?.Count??0);
                    day=new DateTime(GlobalValues.CurrentDate.Ticks).Date;
                    var cached=previous;
                    if(!string.IsNullOrEmpty(world.Slot) && world.Teams!=IntPtr.Zero && cached!=null && cached.World==world &&
                        CanReuse(cached.Day,day,days)){
                        __result=____pool=cached.Pool;
                        return false;
                    }
                }

                var result=new Dictionary<string,List<T>>(96);
                var teamRanks=new Dictionary<string,int>(StringComparer.Ordinal);
                var regions=new Dictionary<string,string>(StringComparer.Ordinal);
                var roster=players.ToArray(); // Stable native snapshot, including its original traversal order.
                for(int i=0;i<roster.Length;i++){
                    var player=roster[i];
                    if(player==null || player.Retired)continue;
                    string country=player.Country??"";
                    if(!regions.TryGetValue(country,out var group))
                    {
                        group=bloc(country);
                        regions.Add(country,group);
                    }
                    if(string.IsNullOrEmpty(group))continue;
                    string team=player.TeamId??"";
                    int ers=0;
                    if(team.Length!=0 && !teamRanks.TryGetValue(team,out ers)){
                        ers=DataBase<DataTeams,DataTeam>.Get(team)?.ERS??0;
                        teamRanks.Add(team,ers);
                    }
                    if(!result.TryGetValue(group,out var list))result.Add(group,list=new List<T>());
                    list.Add(make(player.Id,team,country,player.Rating,20f*player.Potential,calling(player),player.Age,ers));
                }
                previous=reuse?new Snapshot(world,day,result):null;
                __result=____pool=result;
                return false;
            }catch(Exception e){
                // EMSkin supplies per-field fallbacks for partially initialized data.
                // Hand the entire unpublished build back to it if any read failed.
                failed=true;
                previous=null;
                BetterPlugin.Instance.Log.LogWarning("[Better/Performance] Native AI pool restored: "+e.GetBaseException().Message);
                return true;
            }
        }
    }

    internal static bool CanReuse(DateTime built,DateTime today,int days)
    {
        int age=(today-built).Days;
        return age>0 && age<days && built.Year==today.Year && built.Month==today.Month &&
            ((int)built.DayOfWeek+6)%7+age<7;
    }
}
