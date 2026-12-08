using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using Microsoft.VisualBasic.FileIO;
namespace IamgriBetter.History;

internal static class StartingPeople
{
    internal static void Read(string csv,Func<string[],Action<string[]>> bind)
    {
        // Stock iamgri exports contain plain delimited rows. Databases with
        // quoted fields (including embedded line breaks) use the full CSV reader.
        if(csv.IndexOf('"')<0){
            using var lines=new StringReader(csv);
            string line;
            do{line=lines.ReadLine();}while(line!=null && string.IsNullOrWhiteSpace(line));
            if(line==null)return;
            var columns=line.TrimStart('\uFEFF').Split(';',StringSplitOptions.TrimEntries);
            var consume=bind(columns);
            while((line=lines.ReadLine())!=null){
                if(string.IsNullOrWhiteSpace(line))continue;
                var values=line.Split(';',StringSplitOptions.TrimEntries);
                if(values.Length==columns.Length)consume(values);
            }
            return;
        }
        using var parser=new TextFieldParser(new StringReader(csv));
        parser.SetDelimiters(";");parser.HasFieldsEnclosedInQuotes=true;
        if(parser.EndOfData)return;
        var header=parser.ReadFields();
        header[0]=header[0].TrimStart('\uFEFF');
        var accept=bind(header);
        while(!parser.EndOfData){
            var fields=parser.ReadFields();
            if(fields?.Length==header.Length)accept(fields);
        }
    }
    private static int Column(string[] header,string name)=>Array.FindIndex(header,s=>s.Equals(name,StringComparison.OrdinalIgnoreCase));
    private static string Value(string[] row,int index)=>index<0?"":row[index];

    internal static (HashSet<string> Supporters,HashSet<string> Real) People(string csv,bool includeReal)
    {
        var supporters=new HashSet<string>(StringComparer.Ordinal);
        var real=new HashSet<string>(StringComparer.Ordinal);
        Read(csv,header=>{
            int id=Column(header,"Id"),author=Column(header,"CreatedBy"),face=Column(header,"FromFaceIt");
            var links=new[]{"HLTV","Liquipedia","Faceit","Bio"}.Select(k=>Column(header,k)).Where(i=>i>=0).ToArray();
            return row=>{
                string key=Value(row,id);
                if(key.Length==0)return;
                if(Value(row,author).Contains("supporter",StringComparison.OrdinalIgnoreCase))supporters.Add(key);
                if(!includeReal)return;
                if(Value(row,face)=="1"){real.Add(key);return;}
                foreach(int i in links)if(row[i].Length!=0){real.Add(key);break;}
            };
        });
        return (supporters,real);
    }
    internal static bool ArtificialPortrait(string key)=>key?.Contains("Jaguaro_official_photo",StringComparison.OrdinalIgnoreCase)==true;
    internal static void Apply(CareerChoice options)
    {
        if(options.Supporters && options.Fictional)return;
        if(!EmdbCsvOverride.TryGet("Players.csv",out string csv))throw new InvalidDataException("The selected database's Players.csv is not ready.");
        var (supporters,real)=People(csv,!options.Fictional);
        var players=DataBase<DataPlayers,DataPlayer>.List?.TryCast<Il2CppSystem.Collections.Generic.List<DataPlayer>>();
        if(players==null)throw new InvalidOperationException("Career player pool is not ready.");
        int removed=0,held=0;
        foreach(var p in players.ToArray())
        {
            if(p==null)continue;
            bool supporter=supporters.Contains(p.Id);
            bool exclude=supporter ? !options.Supporters : !options.Fictional && !real.Contains(p.Id) && ArtificialPortrait(p.PhotoKey);
            if(!exclude)continue;
            // Do not tear an existing squad or contract apart. The option controls
            // the starting free-agent pool, before anyone has signed these people.
            if(!string.IsNullOrEmpty(p.TeamId)){held++;continue;}
            DataBase<DataPlayers,DataPlayer>.Remove(p.Id);removed++;
        }
        if(!options.Fictional && EmdbCsvOverride.TryGet("Staff.csv",out string staffCsv))
        {
            Read(staffCsv,header=>{
                int generated=Column(header,"Generated"),id=Column(header,"Id");
                return row=>{
                    string key=Value(row,id);
                    if(Value(row,generated)!="1" || key.Length==0)return;
                    var staff=DataBase<DataStaffs,DataStaff>.Get(key);
                    if(staff==null)return;
                    if(!string.IsNullOrEmpty(staff.TeamId)){held++;return;}
                    DataBase<DataStaffs,DataStaff>.Remove(key);removed++;
                };
            });
        }
        BetterPlugin.Instance.Log.LogInfo("[Better/Career] Starting person filters: "+removed+" free agents excluded; "+held+" contracted people retained to preserve squads.");
    }
}
