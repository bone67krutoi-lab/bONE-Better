using System;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace IamgriThirdPlace
{
    public class ThirdPlacePlugin : IamgriBetter.Module
    {
        public static ThirdPlacePlugin Instance { get; private set; }
        public static ManualLogSource Logger => Instance?.Log;

        private Harmony _harmony;
        private bool _coreAttached = false;
        private Assembly _coreAssembly;

        public override void Load()
        {
            Instance = this;

            TournamentFilter.InitConfig(Config);
            ThirdPlaceManager.LoadDeciderMatches();

            

            _harmony = new Harmony("com.iamgri.thirdplace");
            // A bronze match settles positions 3/4; both teams are already
            // eliminated. Never feed it through playoff advancement again.
            _harmony.Patch(AccessTools.Method(typeof(Stage),"RecordMatch"),prefix:new HarmonyMethod(typeof(EnginePatch),nameof(EnginePatch.RecordMatch_Prefix)));
            // RecordResults looks up eliminated participants before Stage.RecordMatch.
            // A bronze match must never enter that championship progression path.
            _harmony.Patch(AccessTools.Method(typeof(DataTournament),"RecordResults"),prefix:new HarmonyMethod(typeof(EnginePatch),nameof(EnginePatch.RecordMatch_Prefix)));
            _harmony.Patch(AccessTools.Method(typeof(MatchesEngine),"ProcessAIMatches"),
                prefix:new HarmonyMethod(typeof(EnginePatch),nameof(EnginePatch.EnterAiSimulation)),
                finalizer:new HarmonyMethod(typeof(EnginePatch),nameof(EnginePatch.LeaveAiSimulation)));

            try
            {
                // 1. Patch MatchesEngine.EndMatch (both overloads)
                var endMatch1 = AccessTools.Method(typeof(MatchesEngine), "EndMatch", new Type[] { typeof(DataMatch) });
                if (endMatch1 != null)
                {
                    _harmony.Patch(endMatch1, postfix: new HarmonyMethod(typeof(EnginePatch), nameof(EnginePatch.EndMatch_Postfix)));
                    Log.LogInfo("[IamgriThirdPlace] Patched MatchesEngine.EndMatch(DataMatch)");
                }

                var endMatch2 = AccessTools.Method(typeof(MatchesEngine), "EndMatch", new Type[] { typeof(DataMatch), typeof(SeriesResult) });
                if (endMatch2 != null)
                {
                    _harmony.Patch(endMatch2, postfix: new HarmonyMethod(typeof(EnginePatch), nameof(EnginePatch.EndMatchSeries_Postfix)));
                    Log.LogInfo("[IamgriThirdPlace] Patched MatchesEngine.EndMatch(DataMatch, SeriesResult)");
                }

                // 2. Patch MatchesEngine.GetMatchName
                var getMatchName = AccessTools.Method(typeof(MatchesEngine), nameof(MatchesEngine.GetMatchName), new Type[] { typeof(TypeMatch) });
                if (getMatchName != null)
                {
                    _harmony.Patch(getMatchName, prefix: new HarmonyMethod(typeof(EnginePatch), nameof(EnginePatch.GetMatchName_Prefix)));
                    Log.LogInfo("[IamgriThirdPlace] Patched MatchesEngine.GetMatchName");
                }

                // 3. Patch MatchesEngine.BeforeNextDay
                var beforeNextDay = AccessTools.Method(typeof(MatchesEngine), "BeforeNextDay");
                if (beforeNextDay != null)
                {
                    _harmony.Patch(beforeNextDay, prefix: new HarmonyMethod(typeof(EnginePatch), nameof(EnginePatch.BeforeNextDay_Prefix)));
                    Log.LogInfo("[IamgriThirdPlace] Patched MatchesEngine.BeforeNextDay");
                }

                // 4. Patch GlobalValues.TryGetTodayMatch
                var tryGetToday = AccessTools.Method(typeof(GlobalValues), nameof(GlobalValues.TryGetTodayMatch));
                if (tryGetToday != null)
                {
                    _harmony.Patch(tryGetToday, postfix: new HarmonyMethod(typeof(EnginePatch), nameof(EnginePatch.TryGetTodayMatch_Postfix)));
                    Log.LogInfo("[IamgriThirdPlace] Patched GlobalValues.TryGetTodayMatch");
                }

                // 5. Patch CalendarController.UpdateBtnText and CheckForEvents
                var updateBtn = AccessTools.Method(typeof(CalendarController), nameof(CalendarController.UpdateBtnText));
                if (updateBtn != null)
                {
                    _harmony.Patch(updateBtn, prefix: new HarmonyMethod(typeof(EnginePatch), nameof(EnginePatch.UpdateBtnText_Prefix)));
                    Log.LogInfo("[IamgriThirdPlace] Patched CalendarController.UpdateBtnText");
                }

                var checkEvents = AccessTools.Method(typeof(CalendarController), nameof(CalendarController.CheckForEvents));
                if (checkEvents != null)
                {
                    _harmony.Patch(checkEvents, prefix: new HarmonyMethod(typeof(EnginePatch), nameof(EnginePatch.CheckForEvents_Prefix)));
                    Log.LogInfo("[IamgriThirdPlace] Patched CalendarController.CheckForEvents");
                }

                // 6. Patch PopupStartDebugMatch.GetStageLine
                var popStageLine = AccessTools.Method(typeof(PopupStartDebugMatch), "GetStageLine", new Type[] { typeof(DataMatch) });
                if (popStageLine != null)
                {
                    _harmony.Patch(popStageLine, prefix: new HarmonyMethod(typeof(EnginePatch), nameof(EnginePatch.PopupGetStageLine_Prefix)));
                    Log.LogInfo("[IamgriThirdPlace] Patched PopupStartDebugMatch.GetStageLine");
                }
            }
            catch (Exception ex)
            {
                Log.LogError($"[IamgriThirdPlace] Failed to apply game engine patches: {ex}");
            }

            Log.LogInfo("[IamgriThirdPlace] Plugin initialized successfully.");
        }

        private static Assembly OnAssemblyResolve(object sender, ResolveEventArgs args)
        {
            string shortName = args.Name.Split(',')[0];
            if (shortName.Equals("EMSkinCore", StringComparison.OrdinalIgnoreCase))
            {
                string emskinPath = Path.Combine(Paths.BepInExRootPath, "emskin", "EMSkinCore.dll");
                if (File.Exists(emskinPath))
                {
                    try
                    {
                        return Assembly.LoadFrom(emskinPath);
                    }
                    catch { }
                }
            }
            return null;
        }

        public static void OnHostTick()
        {
            Instance?.PollCore();
            if(Instance!=null) EnginePatch.DrainCompleted();
        }

        private bool attachFailed;
        private Assembly _attachedCore;
        private void PollCore()
        {
            var core = IamgriBetter.BetterPlugin.ActiveCore();
            if(core==null || core==_attachedCore) return;
            try
            {
                foreach(var method in Harmony.GetAllPatchedMethods().ToArray())
                    if(method.DeclaringType?.Assembly==_attachedCore || method.DeclaringType?.Assembly==core)
                        _harmony.Unpatch(method,HarmonyPatchType.All,_harmony.Id);
                attachFailed=false;
                AttachToCore(core);
                if(!attachFailed) _attachedCore=core;
            }
            catch(Exception ex) { Log.LogError("[Better/ThirdPlace] Attach will retry: "+ex.Message); }
        }        private void AttachToCore(Assembly core)
        {
            Log.LogInfo($"[IamgriThirdPlace] Attaching to EMSkinCore ({core.FullName})...");

            // 1. BracketView patches
            try
            {
                var bvType = core.GetType("BracketView");
                if (bvType != null)
                {
                    var renderMethod = AccessTools.Method(bvType, "Render", new Type[] {
                        typeof(UnityEngine.Transform),
                        typeof(DataTournament),
                        typeof(System.Collections.Generic.Dictionary<string, string>),
                        typeof(DateTime),
                        typeof(float),
                        typeof(float),
                        typeof(float),
                        typeof(bool),
                        typeof(float)
                    });

                    if (renderMethod != null)
                    {
                        _harmony.Patch(renderMethod, prefix: new HarmonyMethod(typeof(BracketViewPatch), nameof(BracketViewPatch.Render_Prefix)), postfix: new HarmonyMethod(typeof(BracketViewPatch), nameof(BracketViewPatch.Render_Postfix)));
                        Log.LogInfo("[IamgriThirdPlace] Patched BracketView.Render");
                    }

                    var endMethod = AccessTools.Method(bvType, "End", new Type[] {
                        typeof(float),
                        typeof(float),
                        typeof(float),
                        typeof(float)
                    });

                    if (endMethod != null)
                    {
                        _harmony.Patch(endMethod, prefix: new HarmonyMethod(typeof(BracketViewPatch), nameof(BracketViewPatch.End_Prefix)));
                        Log.LogInfo("[IamgriThirdPlace] Patched BracketView.End");
                    }
                }
            }
            catch (Exception ex)
            {
                Log.LogError($"[IamgriThirdPlace] Failed to patch BracketView: {ex}");
            }

            // 2. TournamentBracketPage lifecycle & Standings
            try
            {
                StandingsPatch.Init(core);
                var tbpType = core.GetType("TournamentBracketPage");
                if (tbpType != null)
                {
                    var finalMethod = AccessTools.Method(tbpType, "Final", new Type[] { typeof(DataTournament) });
                    if (finalMethod != null)
                    {
                        _harmony.Patch(finalMethod,
                            prefix: new HarmonyMethod(typeof(StandingsPatch), nameof(StandingsPatch.Final_Prefix)),
                            postfix: new HarmonyMethod(typeof(StandingsPatch), nameof(StandingsPatch.Final_Postfix)));
                        Log.LogInfo("[IamgriThirdPlace] Patched TournamentBracketPage.Final");
                    }

                    var standingsMethod = AccessTools.Method(tbpType, "Standings");
                    if (standingsMethod != null)
                    {
                        _harmony.Patch(standingsMethod, prefix: new HarmonyMethod(typeof(StandingsPatch), nameof(StandingsPatch.Standings_Prefix)));
                        Log.LogInfo("[IamgriThirdPlace] Patched TournamentBracketPage.Standings");
                    }

                    var entriesMethod = AccessTools.Method(tbpType, "Entries");
                    if (entriesMethod != null)
                    {
                        _harmony.Patch(entriesMethod, postfix: new HarmonyMethod(typeof(StandingsPatch), nameof(StandingsPatch.Entries_Postfix)));
                        Log.LogInfo("[IamgriThirdPlace] Patched TournamentBracketPage.Entries");
                    }
                }
            }
            catch (Exception ex)
            {
                Log.LogError($"[IamgriThirdPlace] Failed to patch TournamentBracketPage: {ex}");
            }

            // 3. Prizes patches (split 3-4 prize pool: 60% 3rd place, 40% 4th place)
            try
            {
                var prizesType = core.GetType("Prizes");
                if (prizesType != null)
                {
                    var amountsOfMethod = AccessTools.Method(prizesType, "AmountsOf", new Type[] { typeof(DataTournament) });
                    if (amountsOfMethod != null)
                    {
                        _harmony.Patch(amountsOfMethod, postfix: new HarmonyMethod(typeof(StandingsPatch), nameof(StandingsPatch.AmountsOf_Postfix)));
                        Log.LogInfo("[IamgriThirdPlace] Patched Prizes.AmountsOf(DataTournament)");
                    }

                    var preMethod = AccessTools.Method(prizesType, "Pre", new Type[] { typeof(DataTournament) });
                    if (preMethod != null)
                    {
                        _harmony.Patch(preMethod, postfix: new HarmonyMethod(typeof(StandingsPatch), nameof(StandingsPatch.Prizes_Pre_Postfix)));
                        Log.LogInfo("[IamgriThirdPlace] Patched Prizes.Pre(DataTournament)");
                    }
                }
            }
            catch (Exception ex)
            {
                Log.LogError($"[IamgriThirdPlace] Failed to patch Prizes: {ex}");
            }

            // 4. PreMatch patches
            try
            {
                var pmType = core.GetType("PreMatch");
                if (pmType != null)
                {
                    var stageLineMethod = AccessTools.Method(pmType, "StageLine", new Type[] { typeof(DataMatch) });
                    if (stageLineMethod != null)
                    {
                        _harmony.Patch(stageLineMethod, prefix: new HarmonyMethod(typeof(StageLinePatch), nameof(StageLinePatch.StageLine_Prefix)));
                        Log.LogInfo("[IamgriThirdPlace] Patched PreMatch.StageLine");
                    }

                    var stageNameMethod = AccessTools.Method(pmType, "StageName", new Type[] { typeof(TypeMatch) });
                    if (stageNameMethod != null)
                    {
                        _harmony.Patch(stageNameMethod, prefix: new HarmonyMethod(typeof(StageLinePatch), nameof(StageLinePatch.PreMatchStageName_Prefix)));
                        Log.LogInfo("[IamgriThirdPlace] Patched PreMatch.StageName");
                    }
                }
            }
            catch (Exception ex)
            {
                Log.LogError($"[IamgriThirdPlace] Failed to patch PreMatch: {ex}");
            }

            // 5. BroadcastHud patches
            try
            {
                var bhType = core.GetType("BroadcastHud");
                if (bhType != null)
                {
                    var bhStageName = AccessTools.Method(bhType, "StageName");
                    if (bhStageName != null)
                    {
                        _harmony.Patch(bhStageName, prefix: new HarmonyMethod(typeof(StageLinePatch), nameof(StageLinePatch.BroadcastHud_StageName_Prefix)));
                        Log.LogInfo("[IamgriThirdPlace] Patched BroadcastHud.StageName");
                    }
                }
            }
            catch (Exception ex)
            {
                Log.LogError($"[IamgriThirdPlace] Failed to patch BroadcastHud: {ex}");
            }

            // 6. PostMatch patches (Trophy suppression + Stage title)
            try
            {
                var postMatchType = core.GetType("PostMatch");
                if (postMatchType != null)
                {
                    PostMatchPatch.Init(postMatchType);

                    var placeCupMethod = AccessTools.Method(postMatchType, "PlaceCup");
                    if (placeCupMethod != null)
                    {
                        _harmony.Patch(placeCupMethod, prefix: new HarmonyMethod(typeof(PostMatchPatch), nameof(PostMatchPatch.PlaceCup_Prefix)));
                        Log.LogInfo("[IamgriThirdPlace] Patched PostMatch.PlaceCup");
                    }

                    var stageNameMethod = AccessTools.Method(postMatchType, "StageName", new Type[] { typeof(TypeMatch) });
                    if (stageNameMethod != null)
                    {
                        _harmony.Patch(stageNameMethod, prefix: new HarmonyMethod(typeof(PostMatchPatch), nameof(PostMatchPatch.StageName_Prefix)));
                        Log.LogInfo("[IamgriThirdPlace] Patched PostMatch.StageName");
                    }
                }
            }
            catch (Exception ex)
            {
                Log.LogError($"[IamgriThirdPlace] Failed to patch PostMatch: {ex}");
            }

            // 7. TopBar.Opponent
            try
            {
                var topBarType = core.GetType("TopBar");
                if (topBarType != null)
                {
                    var oppMethod = AccessTools.Method(topBarType, "Opponent");
                    if (oppMethod != null)
                    {
                        _harmony.Patch(oppMethod, prefix: new HarmonyMethod(typeof(StageLinePatch), nameof(StageLinePatch.TopBarOpponent_Prefix)));
                        Log.LogInfo("[IamgriThirdPlace] Patched TopBar.Opponent");
                    }
                }
            }
            catch (Exception ex)
            {
                Log.LogError($"[IamgriThirdPlace] Failed to patch TopBar: {ex}");
            }

            Log.LogInfo("[IamgriThirdPlace] Finished attaching to EMSkinCore!");
        }
    }
}

