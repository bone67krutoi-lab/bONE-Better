using System;
using System.IO;
using System.IO.Compression;
using BepInEx;
namespace IamgriBetter.History;

internal static class CalendarFiles
{
    internal static void Report(IamgriGrandSlam.EmSkinUi ui)
    {
        try
        {
            object tier1=ui.Static("Calendar","Enabled"),lower=ui.Static("Calendar","Lower");
            BetterPlugin.Instance.Log.LogInfo("[Better/Calendar] Realism pack="+ui.Static("Edition","Gameplay")+
                ", tier1="+tier1?.GetType().GetProperty("Value")?.GetValue(tier1)+
                ", lower tiers="+lower?.GetType().GetProperty("Value")?.GetValue(lower)+". Existing settings and season preserved.");
        }
        catch(Exception e) { BetterPlugin.Instance.Log.LogWarning("[Better/Calendar] Configuration diagnostics: "+e.Message); }
    }
    internal static void Ensure()
    {
        try
        {
            string root=Path.GetFullPath(Path.Combine(Paths.BepInExRootPath,"emskin","calendar"))+Path.DirectorySeparatorChar;
            using var stream=typeof(CalendarFiles).Assembly.GetManifestResourceStream("IamgriBetter.calendar-defaults.zip");
            using var zip=new ZipArchive(stream,ZipArchiveMode.Read);
            int added=0;
            foreach(var entry in zip.Entries)
            {
                if(!entry.FullName.EndsWith(".csv",StringComparison.OrdinalIgnoreCase) || entry.Length>2_000_000) continue;
                string target=Path.GetFullPath(Path.Combine(root,entry.FullName.Replace('/',Path.DirectorySeparatorChar)));
                if(!target.StartsWith(root,StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Invalid calendar resource path.");
                if(File.Exists(target)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                using var input=entry.Open(); using var output=new FileStream(target,FileMode.CreateNew,FileAccess.Write);
                input.CopyTo(output); added++;
            }
            if(added>0) BetterPlugin.Instance.Log.LogInfo("[Better/Calendar] Restored "+added+" missing calendar data files; existing files preserved. Restart the game if the skin was already loaded.");
        }
        catch(Exception e) { BetterPlugin.Instance.Log.LogWarning("[Better/Calendar] Could not restore missing data: "+e.Message); }
    }
}
