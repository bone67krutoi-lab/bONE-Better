using System.Runtime.CompilerServices;
using UnityEngine;
namespace Bone.Faceit;

// A projected immutable snapshot of the managed ladder. Never read a Unity object from the worker.
internal sealed class GameLine{
    public readonly object Source;
    public Dictionary<string,int> Changes;
    public readonly DateTime Date;
    public readonly string Map;
    public readonly bool Won;
    public readonly int Own;
    public readonly int Opp;
    public readonly int K;
    public readonly int D;
    public readonly int A;
    public readonly int Hs;
    public readonly int Damage;
    public readonly int Rounds;
    public readonly float Rating;
    public readonly int Delta;
    public readonly bool Details;
    public GameLine(object Source,DateTime Date,string Map,bool Won,int Own,int Opp,int K,int D,int A,int Hs,int Damage,int Rounds,float Rating,int Delta,bool Details){
        this.Source=Source;this.Date=Date;this.Map=Map;this.Won=Won;this.Own=Own;this.Opp=Opp;this.K=K;this.D=D;this.A=A;this.Hs=Hs;this.Damage=Damage;this.Rounds=Rounds;this.Rating=Rating;this.Delta=Delta;this.Details=Details;
    }
    internal static GameLine Read(object entry){
        T Value<T>(string property)=>(T)entry.GetType().GetProperty(property).GetValue(entry);
        return new(entry,Value<DateTime>("Date"),Value<string>("Map"),Value<bool>("Won"),Value<int>("OwnScore"),
            Value<int>("OppScore"),Value<int>("Kills"),Value<int>("Deaths"),Value<int>("Assists"),Value<int>("Hs"),
            Value<int>("Damage"),Value<int>("Rounds"),Value<float>("Rating"),Value<int>("EloChange"),Value<object>("Detail")!=null);
    }
    internal string Key=>Map.ToLowerInvariant() switch {"dust" or "dust ii" or "dust 2"=>"dust2",var k=>k.Replace("de_","")};
    internal string Title=>Key=="dust2"?"Dust II":Map;
    internal string Score=>$"{Own} : {Opp}";
    internal string Stamp=>Date.ToString("d MMM",System.Globalization.CultureInfo.GetCultureInfo("ru-RU"));
}
internal sealed partial class Page {
    CancellationTokenSource stop;
    Task<GameLine[]> request;
    GameLine[] log=Array.Empty<GameLine>();
    string logId,error="";
    int logSeason;
    object logView;
    float startAt;
    Row detail;
    bool pending;
    int section,matchPage,mapPage;
    string mapFilter="";
    // Only the newest 30 games are displayed. Never reconstruct the rest of the
    // season merely to discard Totals. Keep one managed index per ladder snapshot.
    sealed class RecentIndex {
        readonly object view;
        readonly System.Reflection.MethodInfo dayReader,replay,seasonOf;
        readonly object gate=new();
        readonly Dictionary<long,List<object>> days=new();
        readonly List<(string id,long season,GameLine[] data)> recent=new();
        System.Collections.IDictionary roster;
        System.Reflection.PropertyInfo ids;
        public RecentIndex(Career game,object view){
            this.view=view;dayReader=game.DataMethod("ReadArchiveDay");
            replay=game.DataMethod("PlayerGame");seasonOf=game.DataMethod("SeasonOf");
        }
        public bool Supports(object source)=>view==source&&dayReader!=null&&replay!=null&&seasonOf!=null;
        void Build(CancellationToken token){
            var games=Career.Value<Array>(view,"Games");
            var type=games.GetType().GetElementType();
            ids=type.GetProperty("Ids");
            var day=type.GetProperty("Day");
            days.Clear();
            foreach(var entry in games){
                token.ThrowIfCancellationRequested();
                long key=(long)day.GetValue(entry);
                if(!days.TryGetValue(key,out var list))days[key]=list=new();
                list.Add(entry);
            }
            var players=Career.Value<Array>(view,"Players");
            var id=players.GetType().GetElementType().GetProperty("Id");
            var table=(System.Collections.IDictionary)Activator.CreateInstance(replay.GetParameters()[2].ParameterType);
            foreach(var p in players){token.ThrowIfCancellationRequested();table.Add(id.GetValue(p),p);}
            roster=table;
        }
        public GameLine[] Read(string id,long start,long season,CancellationToken token){
            lock(gate){
                token.ThrowIfCancellationRequested();
                foreach(var entry in recent)if(entry.id==id&&entry.season==season)return entry.data;
                if(roster==null)Build(token);
                var path=Career.Value<string>(view,"ArchivePath");
                var result=new List<GameLine>(30);
                for(long d=Career.Value<long>(view,"Day");d>=start&&result.Count<30;--d){
                    token.ThrowIfCancellationRequested();
                    long s=(long)seasonOf.Invoke(null,new object[]{d});
                    if(s<season)break;
                    if(s!=season)continue;
                    var games=days.TryGetValue(d,out var list)?(System.Collections.IList)list:
                        (Array)dayReader.Invoke(null,new object[]{path,d});
                    for(int i=(games?.Count??0)-1;i>=0&&result.Count<30;--i){
                        token.ThrowIfCancellationRequested();
                        var match=games[i];
                        if(Array.IndexOf((string[])ids.GetValue(match),id)<0)continue;
                        var line=GameLine.Read(replay.Invoke(null,new[]{match,id,roster}));
                        var names=(string[])ids.GetValue(match);
                        var changes=Career.Value<int[]>(match,"EloChanges");
                        if(changes?.Length==names.Length){
                            line.Changes=new();
                            for(int k=0;k<names.Length;k++)line.Changes[names[k]]=changes[k];
                        }
                        result.Add(line);
                    }
                }
                var data=result.ToArray();
                if(recent.Count>=4)recent.RemoveAt(0);
                recent.Add((id,season,data));return data;
            }
        }
    }
    RecentIndex recentIndex;
    void StopHistory(){
        stop?.Cancel();stop?.Dispose();stop=null;
        if(request!=null&&request.IsFaulted)_=request.Exception;
        request=null;pending=false;
    }
    void History(Row row){
        if(Fixture||row==null)return;
        var view=game.Read<object>("liveLadder");
        if(logId==row.Id&&logSeason==season&&logView==view)return;
        StopHistory();
        logId=row.Id;logView=view;logSeason=season;log=Array.Empty<GameLine>();error="";
        if(view==null||game.Read<string>("ladderSlot")!=slot){
            error="Ожидаем данные рейтинга";return;
        }
        pending=true;startAt=Time.unscaledTime+(detail==null?.18f:0);
    }
    static void Observe(Task task){_=task.Exception;}
    void PollHistory(){
        var player=detail??selected;
        if(player==null||!pending)return;
        if(request==null){
            if(Time.unscaledTime<startAt)return;
            var view=logView;
            var source=player.Source;
            long Field(string name)=>(long)view.GetType().GetProperty(name).GetValue(view);
            var from=Math.Max(Field("CareerFrom"),Field("ArchiveFrom"));
            var seasonId=(long)game.Call("SeasonOf",date)-logSeason;
            var token=(stop=new CancellationTokenSource()).Token;
            var period=game.PeriodMethod;
            if(recentIndex==null||!recentIndex.Supports(view))recentIndex=new RecentIndex(game,view);
            var index=recentIndex;var playerId=player.Id;
            request=Task.Run(()=>{
                token.ThrowIfCancellationRequested();
                if(index.Supports(view))return index.Read(playerId,from,seasonId,token);
                var result=(ITuple)period.Invoke(null,new object[]{view,source,from,seasonId,false,token});
                return ((Array)result[0]).Cast<object>().Select(GameLine.Read).ToArray();
            },token);
            _=((Task)request).ContinueWith(Observe,TaskContinuationOptions.OnlyOnFaulted);
            return;
        }
        if(!request.IsCompleted||confirm||editing||drop!=-1||deferred!=null)return;
        pending=false;
        if(logId!=player.Id||logSeason!=season||!game.Visible||game.Read<object>("liveLadder")!=logView){
            StopHistory();logId=null;History(player);return;
        }
        if(request.IsCompletedSuccessfully){
            log=request.Result;
            if(!log.Any(g=>g.Key==mapFilter))mapFilter="";
            mapPage=Math.Min(mapPage,Math.Max(0,(log.Select(g=>g.Key).Distinct().Count()-1)/4));
        }
        else {error="История матчей недоступна";Plugin.Info("History error "+request.Exception?.GetBaseException().Message);}
        StopHistory();
        if(detail!=null)Render();else if(detailView!=null){
            RemoveScope(20,detailView);scope=20;Dossier(mainView,false);scope=0;
            waiting.RemoveAll(pair=>pair.Item1.panel==null);
            animations.RemoveAll(pair=>pair.node.panel==null);
        }
    }
    void Report(GameLine match){
        if(!match.Details||!game.Visible)return;
        scoreSheet=match;Render(true);
    }
}