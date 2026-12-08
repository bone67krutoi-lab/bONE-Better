namespace IamgriBetter.History;
internal static class ArtworkRules
{
    internal static string FixedMajorFile(string id,string name,int tier)
    {
        if(tier!=2) return null;
        string k=HistoryRules.Normalize(name);
        if(id=="better-history-major:stockholm-2021" || (k.Contains("stockholm")&&k.Contains("2021"))) return "better history stockholm-2021 major";
        if(id=="better-history-major:copenhagen-2024" || (k.Contains("copenhagen")&&k.Contains("2024"))) return "better history copenhagen-2024 major";
        if(id=="better-history-major:cologne-2026" || (k.Contains("cologne")&&k.Contains("2026")&&k.Contains("major"))) return "iem major";
        if(id=="better-history-major:paris-2023" || (k.Contains("blast")&&k.Contains("paris")&&k.Contains("2023"))) return "better history paris-2023 major";
        if(id=="better-history-major:budapest-2025" || (k.Contains("starladder")&&k.Contains("2025")&&k.Contains("major"))) return "starladder major";
        return null;
    }
    internal static string PackFile(string name,int tier)
    {
        if(tier==2) return null;
        string k=HistoryRules.Normalize(name).Replace("intelextrememasters","iem");
        if(k.Contains("elisamastersespoo")) return "elisa-espoo";
        if(k.Contains("blastpremierworld")||k.Contains("blastpremierglobal")) return "blastpremierworldfinal";
        if(k.Contains("blastpremierfall")) return "blastpremierfall";
        if(k.Contains("blastpremierspring")) return "blastpremierspring";
        if(k.Contains("blastproseries")) return "blastproseries";
        if(k.Contains("dreamhackmasters")) return "dreamhackmasters";
        if(k.Contains("dreamhack")&&(k.Contains("summer")||k.Contains("open"))) return "dreamhackopensummer";
        if(k.Contains("eleague")) return "ELEAGUE";
        if(k.StartsWith("ecs")) return "ecs";
        if(k.Contains("epicenter")) return "epicenter";
        if(k.Contains("starseries")) return "starladderseries";
        if(k.Contains("cssummit")) return "cssummit";
        if(k.Contains("flashpoint")) return "flashpoint";
        if(k.Contains("betboomdacha")) return "betboomdacha";
        if(k.Contains("gamers8")) return "gamers8";
        if(k.Contains("asiachampionship")) return "csasiachampionship";
        if(k.Contains("funspark")) return "funspark";
        if(k.Contains("v4futuresports")) return "v4futuresportsfinal";
        if(k.Contains("eslonenewyork")) return "eslonenewyork";
        if(k.Contains("copenhagengames")) return "copenhagengames";
        if(k.StartsWith("eswc")) return "eswc";
        if(k.Contains("iemchengdu")) return "iemchengdu";
        if(k.Contains("iemoakland")) return "iemokland";
        if(k.Contains("iemchicago")) return "iemchicago";
        if(k.Contains("iemsydney")) return "iemsydney";
        if(k.Contains("iemsummer")) return "iemsummer";
        if(k.Contains("iemwinter")) return "iemwinter";
        if(k.Contains("iemglobalchallenge")) return "iemglobalchallenge";
        if(k.Contains("iemmelbourne")) return "iemmelbourne";
        return null;
    }
}
