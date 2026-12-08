using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reflection;
using BepInEx.Core.Logging.Interpolation;
using BepInEx.Logging;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IamgriGrandSlam;

public sealed class GrandSlamPanel
{
	private sealed class CalendarRow
	{
		internal string Name = "";

		internal string Slot = "";

		internal string Logo = "";

		internal string Category = "";

		internal string Id = "";

		internal string ResultKey = "";

		internal DateTime? Start;

		internal DateTime End;
	}

	private readonly List<CalendarRow> calendarRows = new List<CalendarRow>();

	private string calendarStamp = "";

	private bool eventsView;

	private float eventsScroll = 1f;

	private ScrollRect? eventScroll;

	internal const string Key = "emgrandslam";

	private EmSkinUi? ui;

	private GameObject? page;

	private GameObject? body;

	private GameObject? content;

	private Windows? window;

	private MainWindows? owner;

	private object? logos;

	private readonly List<IntPtr> clicks = new List<IntPtr>();

	private readonly List<object> raceRows = new List<object>();

	private readonly Dictionary<string, TMP_Text> text = new Dictionary<string, TMP_Text>();

	private readonly HashSet<int> exact = new HashSet<int>();

	private string selected = "";

	private string stamp = "";

	private bool failed;

	private float next;

	private float width;

	private float height;

	private int errors;

	private static GrandSlamPanel? instance;

	private IntPtr navigationRoot;

	private object? tournamentEntry;

	private GameObject? entryParent;

	private TMP_Text? legendTitle;

	private Vector2 legendOriginalSize;

	private readonly List<IntPtr> entryClicks = new List<IntPtr>();

	private bool Russian => string.Equals(ui?.Static("Tr", "Lang")?.ToString(), "RU", StringComparison.OrdinalIgnoreCase);

	private CultureInfo Culture => CultureInfo.GetCultureInfo(Russian ? "ru-RU" : "en-US");

	private bool Active
	{
		get
		{
			if (page != null && page.activeInHierarchy && owner != null)
			{
				return owner._currentWindowName == "emgrandslam";
			}
			return false;
		}
	}

	private void PrepareEvents(Projection projection)
	{
		string text = Plugin.CareerKey + "/" + new DateTime(GlobalValues.CurrentDate.Ticks).Date.Ticks + "/" + Plugin.State.Results.Count;
		if (calendarStamp == text)
		{
			return;
		}
		Stopwatch stopwatch = Stopwatch.StartNew();
		calendarRows.Clear();
		DateTime date = new DateTime(GlobalValues.CurrentDate.Ticks).Date;
		bool isEnabled;
		BepInExInfoLogInterpolatedStringHandler bepInExInfoLogInterpolatedStringHandler;
		if (ui.Call("HomeData", "OfYear", date.Year) is IEnumerable enumerable)
		{
			HashSet<string> hashSet = new HashSet<string>(StringComparer.Ordinal);
			foreach (object item in enumerable)
			{
				if (!(item is DataTournament dataTournament) || string.IsNullOrWhiteSpace(dataTournament.Id) || !hashSet.Add(dataTournament.Id))
				{
					continue;
				}
				DateTime dateTime = new DateTime(dataTournament.DateStart.Ticks);
				DateTime dateTime2 = new DateTime(dataTournament.DateEnd.Ticks);
				if (dateTime.Year != date.Year || dateTime2 <= dateTime)
				{
					continue;
				}
				object obj = ui.Call("Calendar", "EventOf", dataTournament);
				if (Plugin.TryDescribe(dataTournament, obj, out string slot, out string category))
				{
					CalendarRow calendarRow = new CalendarRow
					{
						Slot = slot,
						Logo = dataTournament.Id,
						Category = category,
						Name = dataTournament.Name,
						Id = dataTournament.Id,
						Start = dateTime,
						End = dateTime2.AddDays(-1.0),
						ResultKey = dateTime2.Year + ":" + dataTournament.Id
					};
					calendarRows.Add(calendarRow);
					ManualLogSource log = Plugin.Instance.Log;
					bepInExInfoLogInterpolatedStringHandler = new BepInExInfoLogInterpolatedStringHandler(55, 4, out isEnabled);
					if (isEnabled)
					{
						bepInExInfoLogInterpolatedStringHandler.AppendLiteral("[GrandSlam UI] REAL event id=");
						bepInExInfoLogInterpolatedStringHandler.AppendFormatted(calendarRow.Id);
						bepInExInfoLogInterpolatedStringHandler.AppendLiteral("; start=");
						bepInExInfoLogInterpolatedStringHandler.AppendFormatted(dateTime, "yyyy-MM-dd");
						bepInExInfoLogInterpolatedStringHandler.AppendLiteral("; category=");
						bepInExInfoLogInterpolatedStringHandler.AppendFormatted(calendarRow.Category);
						bepInExInfoLogInterpolatedStringHandler.AppendLiteral("; name=");
						bepInExInfoLogInterpolatedStringHandler.AppendFormatted(calendarRow.Name);
					}
					log.LogInfo(bepInExInfoLogInterpolatedStringHandler);
				}
			}
		}
		calendarRows.Sort((CalendarRow a, CalendarRow b) => (a.Start ?? a.End).CompareTo(b.Start ?? b.End));
		calendarStamp = text;
		ManualLogSource log2 = Plugin.Instance.Log;
		bepInExInfoLogInterpolatedStringHandler = new BepInExInfoLogInterpolatedStringHandler(82, 2, out isEnabled);
		if (isEnabled)
		{
			bepInExInfoLogInterpolatedStringHandler.AppendLiteral("[GrandSlam UI PERF] eligible calendar: ");
			bepInExInfoLogInterpolatedStringHandler.AppendFormatted(calendarRows.Count);
			bepInExInfoLogInterpolatedStringHandler.AppendLiteral(" rows in ");
			bepInExInfoLogInterpolatedStringHandler.AppendFormatted(stopwatch.ElapsedMilliseconds);
			bepInExInfoLogInterpolatedStringHandler.AppendLiteral(" ms; cached by career/date/results");
		}
		log2.LogInfo(bepInExInfoLogInterpolatedStringHandler);
	}

	private string Dates(CalendarRow e)
	{
		if (!e.Start.HasValue)
		{
			return T("Финал: ", "Final: ") + e.End.ToString("dd MMM yyyy", Culture);
		}
		return e.Start.Value.ToString("dd MMM yyyy", Culture) + " — " + e.End.ToString("dd MMM yyyy", Culture);
	}

	private string EventStatus(CalendarRow e)
	{
		CalendarRow e2 = e;
		string team = ((selected.Length > 0) ? selected : GlobalValues.TeamId);
		Result result = Plugin.State.Results.FirstOrDefault((Result r) => r.Key == e2.ResultKey);
		if (result != null)
		{
			if (result.Winner != team)
			{
				return T("Турнир завершён — без победы", "Completed — not won");
			}
			if (!Plugin.View.Races.Any((Race r) => r.Team == team && r.EventKeys.Contains(result.Key)))
			{
				return T("Победа — в истории Grand Slam", "Victory — recorded in Grand Slam history");
			}
			return T("Победа — в текущем прогрессе", "Victory — counted in current progress");
		}
		DateTime date = new DateTime(GlobalValues.CurrentDate.Ticks).Date;
		if (e2.End.Date < date)
		{
			return T("Турнир завершён", "Completed");
		}
		if (!e2.Start.HasValue || !(e2.Start.Value.Date <= date))
		{
			return T("Предстоящий", "Upcoming");
		}
		return T("Идёт сейчас", "In progress");
	}

	private void Button(GameObject parent, string name, string label, float x, float y, float w, Action action)
	{
		object obj = ui.NewRow(parent.transform, name, action, clicks);
		ui.PlaceRow(obj, x, y, w, 36f);
		Text(EmSkinUi.Field<GameObject>(obj, "Go"), name + "Label", label, 12f, 0f, w - 24f, 36f, 13f, bold: true, ui.Accent);
	}

	private void BuildNext(float w, float y)
	{
		GameObject parent = Card("NextEvent", 0f, y, w, 134f, T("Следующий турнир Grand Slam", "Next Grand Slam Event"));
		DateTime today = new DateTime(GlobalValues.CurrentDate.Ticks).Date;
		CalendarRow calendarRow = calendarRows.FirstOrDefault((CalendarRow e) => e.Start.HasValue && e.Start.Value.Date > today);
		if (calendarRow == null)
		{
			Wrap(parent, "NoNext", T("Следующий турнир Grand Slam пока не объявлен.", "The next Grand Slam event has not been announced yet."), 20f, 54f, w - 300f, 60f);
		}
		else
		{
			EventCard(parent, calendarRow, 16f, 48f, w - 316f, 78f, "Next");
		}
		Button(parent, "AllEvents", T("Все турниры Grand Slam", "Grand Slam Events"), w - 282f, 68f, 262f, delegate
		{
			eventsView = true;
			stamp = "";
		});
	}

	private void EventCard(GameObject parent, CalendarRow e, float x, float y, float w, float h, string key)
	{
		CalendarRow e2 = e;
		object obj = ui.NewRow(parent.transform, key, () => { }, clicks);
		ui.PlaceRow(obj, x, y, w, h);
		GameObject gameObject = EmSkinUi.Field<GameObject>(obj, "Go");
		uint num = ((e2.Category == "Championship") ? ui.Colour("Gold") : ui.Accent);
		ui.MarkRow(obj, chosen: false, EventStatus(e2).StartsWith(T("Победа", "Victory"), StringComparison.Ordinal));
		object obj2 = ui.Call("Look", "NewBadge", gameObject.transform, "EventLogo", logos, ImageLoaderType.TOURNAMENT);
		ui.Call("Look", "PlaceBadge", obj2, 10f, 14f, 42f, 42f);
		ui.Call("Look", "SetBadge", obj2, logos, e2.Logo, num);
		TMP_Text name = Text(gameObject, key + "Name", e2.Name, 64f, 7f, Math.Max(60f, w - 252f), 25f, 15f, bold: true, 4109761535u);
		if (!string.IsNullOrEmpty(e2.Id))
		{
			ui.Call("UiKit", "Link", name, new Action(() => OpenTournament(e2.Id)), clicks);
			ui.Call("Look", "NameLink", name, true, Math.Max(60f, w - 252f));
		}
		Text(gameObject, key + "Category", e2.Category.ToUpperInvariant(), w - 180f, 9f, 166f, 22f, 11f, bold: true, num);
		Text(gameObject, key + "Date", Dates(e2), 64f, 34f, w - 80f, 20f, 12f, bold: false, ui.Colour("DimText"));
		Text(gameObject, key + "Status", EventStatus(e2), 64f, 56f, w - 80f, 20f, 12f, bold: false, num);
	}

	private void OpenTournament(string id)
	{
		if (eventScroll != null)
		{
			eventsScroll = eventScroll.verticalNormalizedPosition;
		}
		ui.Call("Nav", "Tournament", id);
	}

	private void BuildEvents(float w, float h)
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		Text(content, "EventsTitle", T("Турниры Grand Slam", "Grand Slam Events"), 4f, 208f, w - 250f, 30f, 22f, bold: true);
		Button(content, "BackToRace", T("К гонке Grand Slam", "Back to Grand Slam"), w - 240f, 208f, 236f, delegate
		{
			eventsView = false;
			stamp = "";
		});
		DateTime date = new DateTime(GlobalValues.CurrentDate.Ticks).Date;
		List<CalendarRow> list = calendarRows;
		Text(content, "CycleLabel", T($"Турниры Grand Slam · {date.Year} · окно гонки: {Plugin.State.Rules.Window} турниров", $"Grand Slam Events · {date.Year} · race window: {Plugin.State.Rules.Window} events"), 4f, 246f, w - 20f, 27f, 13f, bold: false, ui.Colour("DimText"));
		GameObject gameObject = Scroll(content, "EventsViewport", 0f, 284f, w, Math.Max(160f, h - 284f), (float)list.Count * 112f + 60f);
		eventScroll = gameObject.transform.parent.GetComponent<ScrollRect>();
		float num = 0f;
		int num2 = 0;
		for (int i = 0; i < list.Count; i++)
		{
			int year = (list[i].Start ?? list[i].End).Year;
			if (year != num2)
			{
				Text(gameObject, "Year" + year, year.ToString(), 14f, num, w - 40f, 28f, 18f, bold: true, ui.Accent);
				num += 34f;
				num2 = year;
			}
			EventCard(gameObject, list[i], 4f, num, w - 28f, 84f, "Event" + i);
			num += 96f;
		}
		ui.Place(gameObject, 0f, 0f, w - 12f, Math.Max(h - 284f, num));
		if (list.Count == 0)
		{
			Wrap(gameObject, "EmptyEvents", T("Турниры Grand Slam пока не запланированы.", "Grand Slam events have not been scheduled yet."), 20f, 16f, w - 50f, 60f);
		}
		eventScroll.verticalNormalizedPosition = eventsScroll;
		ManualLogSource log = Plugin.Instance.Log;
		bool isEnabled;
		BepInExInfoLogInterpolatedStringHandler bepInExInfoLogInterpolatedStringHandler = new BepInExInfoLogInterpolatedStringHandler(46, 1, out isEnabled);
		if (isEnabled)
		{
			bepInExInfoLogInterpolatedStringHandler.AppendLiteral("[GrandSlam UI PERF] Events list rendering: ");
			bepInExInfoLogInterpolatedStringHandler.AppendFormatted(stopwatch.ElapsedMilliseconds);
			bepInExInfoLogInterpolatedStringHandler.AppendLiteral(" ms");
		}
		log.LogInfo(bepInExInfoLogInterpolatedStringHandler);
	}

	private void BuildJourney(GameObject parent, Projection projection, float w, float y, float h)
	{
		if (h < 100f)
		{
			return;
		}
		Text(parent, "JourneyTitle", T("Путь команды", "Team journey"), 20f, y, w - 40f, 26f, 17f, bold: true);
		if (selected.Length <= 0)
		{
			_ = GlobalValues.TeamId;
		}
		else
		{
			_ = selected;
		}
		List<Result> active = projection.Active;
		GameObject parent2 = Scroll(parent, "JourneyViewport", 20f, y + 34f, w - 40f, h - 34f, (float)active.Count * 92f);
		for (int i = 0; i < active.Count; i++)
		{
			Result result = active[i];
			CalendarRow e = calendarRows.FirstOrDefault((CalendarRow r) => r.ResultKey == result.Key) ?? new CalendarRow
			{
				Name = result.Name,
				Category = result.Category,
				End = new DateTime(result.Date),
				ResultKey = result.Key
			};
			EventCard(parent2, e, 0f, i * 92, w - 64f, 84f, "Journey" + i);
		}
		if (active.Count == 0)
		{
			Wrap(parent2, "EmptyJourney", T("Путь начнётся после первого зачётного турнира.", "The journey starts after the first eligible event."), 0f, 6f, w - 64f, 60f);
		}
	}

	private string T(string ru, string en)
	{
		if (!Russian)
		{
			return en;
		}
		return ru;
	}

	public GrandSlamPanel()
	{
		instance = this;
	}

	private void Initialize(Assembly core)
	{
		if (ui != null)
		{
			CleanupEntry();
			Cleanup();
		}
		new Harmony("local.iamgri.grandslam.ui").UnpatchSelf();
		ui = new EmSkinUi(core);
		navigationRoot = IntPtr.Zero;
		ui.AddSidebarDefinition();
		Harmony harmony = new Harmony("local.iamgri.grandslam.ui");
		harmony.Patch(AccessTools.Method(ui.Type("Sidebar"), "Build"), new HarmonyMethod(typeof(GrandSlamPanel), "BeforeMenuBuild"), new HarmonyMethod(typeof(GrandSlamPanel), "AfterMenuBuild"));
		NavigationDiagnostics.Install(ui, harmony);
		harmony.Patch(AccessTools.Method(typeof(HomeWindow), "Renew"), new HarmonyMethod(typeof(GrandSlamPanel), "CarrierRenew"));
		harmony.Patch(AccessTools.Method(typeof(HomeWindow), "GetFirstTitle"), new HarmonyMethod(typeof(GrandSlamPanel), "CarrierFirstTitle"));
		harmony.Patch(AccessTools.Method(typeof(HomeWindow), "GetSecondTitle"), new HarmonyMethod(typeof(GrandSlamPanel), "CarrierSecondTitle"));
		harmony.Patch(AccessTools.Method(ui.Type("Sidebar"), "Pick"), new HarmonyMethod(typeof(GrandSlamPanel), "BeforePick")
		{
			priority = 800
		});
		harmony.Patch(AccessTools.Method(typeof(MainWindows), "Show"), null, new HarmonyMethod(typeof(GrandSlamPanel), "Shown"));
		harmony.Patch(AccessTools.Method(typeof(MainWindows), "RenewCurrentWindow"), null, new HarmonyMethod(typeof(GrandSlamPanel), "Renewed"));
		harmony.Patch(AccessTools.Method(typeof(MainWindows), "GoBack"), new HarmonyMethod(typeof(GrandSlamPanel), "Back"));
		harmony.Patch(AccessTools.Method(ui.Type("TournamentsPage"), "Layout"), null, new HarmonyMethod(typeof(GrandSlamPanel), "TournamentsLayout"));
		Plugin.Instance.Log.LogInfo("Grand Slam native UI: entry on existing TournamentsPage; native MainWindows history.");
	}

	private static void BeforeMenuBuild()
	{
		instance.ui.AddSidebarDefinition();
	}

	private static void AfterMenuBuild()
	{
		Plugin.Instance.Log.LogInfo("[GrandSlam] Sidebar rebuilt without a separate Grand Slam entry");
	}

	private static bool IsPage(Windows w)
	{
		if (instance?.window != null && w != null)
		{
			return w.Pointer == instance.window.Pointer;
		}
		return false;
	}

	private static bool CarrierRenew(HomeWindow __instance)
	{
		if (!IsPage(__instance))
		{
			return true;
		}
		NavigationDiagnostics.Log("Concrete page Renew reached through native navigation.");
		instance.Refresh(force: true);
		return false;
	}

	private static bool CarrierFirstTitle(HomeWindow __instance, ref string __result)
	{
		if (!IsPage(__instance))
		{
			return true;
		}
		__result = "ESL GRAND SLAM";
		return false;
	}

	private static bool CarrierSecondTitle(HomeWindow __instance, ref string __result)
	{
		if (!IsPage(__instance))
		{
			return true;
		}
		__result = "";
		return false;
	}

	private static void BeforePick(object __0)
	{
		if (!(EmSkinUi.Field<string>(__0, "Key") != "emgrandslam"))
		{
			instance.Register();
			NavigationDiagnostics.Log("Navigation page prepared lazily before Sidebar.Pick.");
		}
	}

	private static void Shown(Windows __0)
	{
		if (IsPage(__0))
		{
			instance.Refresh(force: true);
		}
	}

	private static void Renewed()
	{
		GrandSlamPanel? grandSlamPanel = instance;
		if (grandSlamPanel != null && grandSlamPanel.Active)
		{
			instance.Refresh(force: true);
		}
	}

	internal static void RefreshCurrent()
	{
		GrandSlamPanel? grandSlamPanel = instance;
		if (grandSlamPanel != null && grandSlamPanel.Active)
		{
			instance.Refresh(force: true);
		}
	}

	private void Register()
	{
		MainWindows mainWindows = MainWindows.Instance;
		if (mainWindows == null || mainWindows._windows == null)
		{
			return;
		}
		if (owner != null && owner.Pointer == mainWindows.Pointer && page != null && window != null)
		{
			if (!mainWindows._windows.TryGetValue("emgrandslam", out var value) || value == null || value.Pointer != window.Pointer)
			{
				mainWindows._windows["emgrandslam"] = window;
				NavigationDiagnostics.Log("Restored page registry entry: emgrandslam -> " + window.Pointer);
			}
			return;
		}
		Transform transform = mainWindows.transform.Find("Windows");
		if (!(transform == null))
		{
			Cleanup();
			owner = mainWindows;
			page = ui.New("EMGrandSlamPage", transform, active: false);
			ui.Inset(page, 0f, 0f, 0f, 0f);
			window = page.AddComponent<HomeWindow>();
			if (window == null)
			{
				throw new InvalidOperationException("Unity did not create the concrete native page component");
			}
			mainWindows._windows["emgrandslam"] = window;
			body = ui.New("EMGrandSlam", page.transform);
			ui.Inset(body, 10f, 10f, 8f, 8f);
			Plugin.Instance.Log.LogInfo("Grand Slam registered as native Windows page in Canvas/MainWindows/Windows.");
		}
	}

	private void Cleanup()
	{
		if (ui != null)
		{
			if (eventScroll != null && eventsView) eventsScroll = eventScroll.verticalNormalizedPosition;
		ui.Forget(clicks);
		}
		if (logos != null)
		{
			ui.CallOn(logos, "Clear");
		}
		if (page != null)
		{
			UnityEngine.Object.Destroy(page);
		}
		text.Clear();
		raceRows.Clear();
		exact.Clear();
		page = (body = (content = null));
		window = null;
		logos = null;
		calendarRows.Clear();
		calendarStamp = "";
		eventsScroll = 1f;
		eventScroll = null;
		selected = "";
		stamp = "";
		width = (height = 0f);
	}

	private GameObject Card(string name, float x, float y, float w, float h, string title)
	{
		GameObject gameObject = ui.New(name, content.transform);
		ui.Place(gameObject, x, y, w, h);
		ui.Dress(gameObject, ui.Colour("PanelBg")).raycastTarget = false;
		if (title.Length > 0)
		{
			TMP_Text t = ui.Title(gameObject, title);
			ui.Place(t, 20f, 14f, w - 40f, 28f);
		}
		return gameObject;
	}

	private TMP_Text Text(GameObject parent, string name, string value, float x, float y, float w, float h, float size = 14f, bool bold = false, uint? colour = null, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
	{
		TMP_Text tMP_Text = ui.Text(parent, name, value, size, bold, colour ?? ui.Colour("SoftText"), align);
		ui.Place(tMP_Text, x, y, w, h);
		text[name] = tMP_Text;
		return tMP_Text;
	}

	private void Wrap(GameObject parent, string name, string value, float x, float y, float w, float h, float size = 14f, uint? colour = null)
	{
		TMP_Text tMP_Text = ui.Wrapped(parent, name, value, size, colour ?? ui.Colour("SoftText"));
		ui.Place(tMP_Text, x, y, w, h);
		text[name] = tMP_Text;
	}

	private GameObject Scroll(GameObject parent, string name, float x, float y, float w, float h, float contentHeight)
	{
		GameObject gameObject = ui.New(name, parent.transform);
		ui.Place(gameObject, x, y, w, h);
		ui.Call("UiKit", "AddImage", gameObject, null, 0u);
		gameObject.AddComponent<RectMask2D>();
		GameObject gameObject2 = ui.New("Content", gameObject.transform);
		ui.Place(gameObject2, 0f, 0f, w - 12f, Math.Max(h, contentHeight));
		ScrollRect scrollRect = gameObject.AddComponent<ScrollRect>();
		scrollRect.viewport = gameObject.GetComponent<RectTransform>();
		scrollRect.content = gameObject2.GetComponent<RectTransform>();
		scrollRect.horizontal = false;
		scrollRect.vertical = true;
		scrollRect.movementType = ScrollRect.MovementType.Clamped;
		scrollRect.inertia = false;
		scrollRect.scrollSensitivity = 40f;
		ui.Call("Look", "ScrollBar", gameObject, scrollRect, false);
		return gameObject2;
	}

	private void Build(Projection projection, Rules rules)
	{
		if (eventScroll != null && eventsView) eventsScroll = eventScroll.verticalNormalizedPosition;
		eventScroll = null;
		ui.Forget(clicks);
		if (logos != null)
		{
			ui.CallOn(logos, "Clear");
		}
		logos = Activator.CreateInstance(ui.Type("LogoKit"), nonPublic: true);
		if (content != null)
		{
			content.SetActive(value: false);
			UnityEngine.Object.Destroy(content);
		}
		text.Clear();
		raceRows.Clear();
		exact.Clear();
		content = ui.New("PageContent", body.transform);
		ui.Inset(content, 0f, 0f, 0f, 0f);
		float num = width;
		float num2 = height;
		if (!eventsView && num2 < 1010f)
		{
			GameObject parent = content;
			content = Scroll(parent, "PageViewport", 0f, 0f, num, num2, 1010f);
			num -= 16f;
			num2 = 1010f;
		}
		Text(content, "Title", "ESL GRAND SLAM", 4f, 0f, num - 300f, 36f, 24f, bold: true, 4109761535u);
		Text(content, "Subtitle", T("На пути к $1 000 000", "Road to $1,000,000"), 4f, 38f, num - 300f, 25f, 14f, bold: false, ui.Colour("DimText"));
		Text(content, "SeasonStatus", T($"СЕЗОН {projection.Season} · ГОНКА ОТКРЫТА", $"SEASON {projection.Season} · RACE OPEN"), num - 330f, 12f, 326f, 28f, 11f, bold: true, ui.Accent, TextAlignmentOptions.MidlineRight);
		float num3 = (num - 42f) / 4f;
		string[] array = ((!Russian) ? new string[4] { "PRIZE POOL", "WINS REQUIRED", "TOURNAMENT WINDOW", "GRAND SLAM SEASON" } : new string[4] { "ПРИЗОВОЙ ФОНД", "ТРЕБУЕТСЯ ПОБЕД", "ОКНО ТУРНИРОВ", "СЕЗОН GRAND SLAM" });
		string[] array2 = new string[4]
		{
			"$" + rules.GrandPrize.ToString("N0", Culture),
			"4",
			rules.Window.ToString(),
			projection.Season.ToString()
		};
		string[] array3 = ((!Russian) ? new string[4] { "Awarded to eligible players", "Including at least 1 Championship", "All eligible events", "Results in this career" } : new string[4] { "Награда игрокам", "В том числе хотя бы 1 Championship", "Все зачётные турниры", "Результаты текущей карьеры" });
		for (int i = 0; i < 4; i++)
		{
			GameObject parent2 = Card("Summary" + i, (float)i * (num3 + 14f), 78f, num3, 112f, "");
			TMP_Text t = ui.Label(parent2, "MetricLabel", array[i]);
			ui.Place(t, 20f, 14f, num3 - 40f, 18f);
			Text(parent2, "MetricValue" + i, array2[i], 20f, 38f, num3 - 40f, 34f, 27f, bold: true, (i == 0) ? ui.Colour("Good") : 4109761535u);
			Text(parent2, "MetricNote" + i, array3[i], 20f, 78f, num3 - 40f, 22f, 12f, bold: false, ui.Colour("DimText"));
		}
		PrepareEvents(projection);
		if (eventsView)
		{
			BuildEvents(num, num2);
			return;
		}
		BuildNext(num, 208f);
		float num4 = Math.Clamp(num * 0.29f, 340f, 440f);
		float num5 = num - num4 - 16f;
		float num6 = 358f;
		float num7 = Math.Max(500f, num2 - num6);
		GameObject gameObject = Card("Race", 0f, num6, num5, num7, T("Гонка за Grand Slam", "Grand Slam race"));
		Text(gameObject, "RaceCount", T($"{projection.Races.Count} команд", $"{projection.Races.Count} teams"), num5 - 190f, 16f, 170f, 24f, 12f, bold: false, ui.Colour("DimText"), TextAlignmentOptions.MidlineRight);
		float num8 = num5 - 40f;
		GameObject head = ui.Head(gameObject.transform, "Columns", 20f, 56f, num8, 36f);
		string[] array4 = ((!Russian) ? new string[4] { "TEAM", "WINS", "CHAMPIONSHIP", "REMAINING" } : new string[4] { "КОМАНДА", "ПОБЕДЫ", "CHAMPIONSHIP", "ОСТАЛОСЬ" });
		float[] array5 = new float[4]
		{
			16f,
			num8 * 0.43f,
			num8 * 0.59f,
			num8 * 0.81f
		};
		float[] array6 = new float[4]
		{
			num8 * 0.41f - 16f,
			num8 * 0.15f,
			num8 * 0.22f,
			num8 * 0.18f
		};
		for (int j = 0; j < array4.Length; j++)
		{
			TMP_Text t2 = ui.Column(head, "Column" + j, array4[j], (j == 0) ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Center);
			ui.Place(t2, array5[j], 0f, array6[j], 36f);
		}
		GameObject gameObject2 = Scroll(gameObject, "RaceViewport", 20f, 100f, num8, Math.Max(150f, num7 * 0.48f - 100f), (float)projection.Races.Count * 82f);
		float num9 = num8 - 12f;
		for (int k = 0; k < projection.Races.Count; k++)
		{
			Race race = projection.Races[k];
			string team = race.Team;
			object obj = ui.NewRow(gameObject2.transform, "Team" + k, delegate
			{
				selected = team;
				stamp = "";
			}, clicks);
			raceRows.Add(obj);
			ui.PlaceRow(obj, 0f, (float)k * 82f, num9, 76f);
			ui.MarkRow(obj, selected == team, team == GlobalValues.TeamId);
			GameObject gameObject3 = EmSkinUi.Field<GameObject>(obj, "Go");
			object obj2 = ui.Call("Look", "NewBadge", gameObject3.transform, "Logo", logos, ImageLoaderType.TEAM);
			ui.Call("Look", "PlaceBadge", obj2, 10f, 14f, 38f, 38f);
			uint num10 = ui.Accent;
			DataTeam dataTeam = DataBase<DataTeams, DataTeam>.Get(team);
			if (dataTeam != null && ui.Call("Theme", "TableColour", dataTeam.Name) is uint num11 && num11 != 0)
			{
				num10 = num11;
			}
			ui.Call("Look", "SetBadge", obj2, logos, team, num10);
			Text(gameObject3, "TeamName" + k, race.Name, 60f, 6f, num8 * 0.43f - 70f, 28f, 15f, bold: true, 4109761535u);
			Text(gameObject3, "TeamStatus" + k, T("ЗАЧЁТНЫЕ ПОБЕДЫ", "ELIGIBLE WINS"), 60f, 32f, num8 * 0.43f - 70f, 19f, 10.5f, bold: false, (race.Wins >= 3) ? ui.Colour("Gold") : ui.Colour("DimText"));
			GameObject gameObject4 = ui.New("ProgressTrack", gameObject3.transform);
			ui.Place(gameObject4, 60f, 59f, Math.Max(50f, num8 * 0.43f - 84f), 3f);
			ui.Dress(gameObject4, ui.Colour("Well"), 0u, 1.5f).raycastTarget = false;
			GameObject go = ui.New("Progress", gameObject4.transform);
			ui.Place(go, 0f, 0f, Math.Max(1f, (num8 * 0.43f - 84f) * Math.Clamp((float)race.Wins / 4f, 0f, 1f)), 3f);
			ui.Dress(go, num10, 0u, 1.5f).raycastTarget = false;
			Text(gameObject3, "Wins" + k, race.Wins + " / 4", array5[1], 15f, array6[1], 34f, 20f, bold: true, 4109761535u, TextAlignmentOptions.Center);
			Text(gameObject3, "Championship" + k, (race.Championships > 0) ? T("Да", "Yes") : T("Нужен", "Required"), array5[2], 15f, array6[2], 34f, 13f, bold: false, (race.Championships > 0) ? ui.Colour("Good") : ui.Colour("DimText"), TextAlignmentOptions.Center);
			Text(gameObject3, "Remaining" + k, race.Remaining.ToString(), array5[3], 15f, array6[3] - 12f, 34f, 20f, bold: true, 4109761535u, TextAlignmentOptions.Center);
			ui.Call("UiKit", "Underline", gameObject3, ui.Colour("Line"));
		}
		if (projection.Races.Count == 0)
		{
			Text(gameObject2, "EmptyTitle", T("Новая гонка начинается здесь", "A new race starts here"), 20f, 24f, num9 - 40f, 34f, 20f, bold: true, 4109761535u);
			Wrap(gameObject2, "EmptyBody", T("Пока ни одна команда не выиграла подходящий турнир. После первого финала здесь появятся участники гонки, их победы и оставшиеся турниры.", "No team has won a qualifying event yet. After the first final, this table will show the contenders, their victories and remaining events."), 20f, 72f, num9 - 40f, 75f, 15f);
		}
		BuildJourney(gameObject, projection, num5, num7 * 0.5f, num7 * 0.5f - 18f);
		float x = num5 + 16f;
		GameObject parent3 = Card("Rules", x, num6, num4, 206f, T("Как выиграть Grand Slam", "How to win the Grand Slam"));
		Wrap(parent3, "RulesBody", T($"Выиграйте 4 из {rules.Window} зачётных турниров.\nХотя бы одна победа — Championship.\nВсе Championship входят в 4 победы.\nОбщее ядро — минимум 3 игрока.\nПропуск турнира расходует окно.", $"Win 4 of {rules.Window} eligible events.\nAt least one win must be a Championship.\nEvery Championship counts toward 4 wins.\nAt least 3 players shared across all wins.\nMissed events also consume the window."), 20f, 56f, num4 - 40f, 136f, 13.5f);
		GameObject parent4 = Card("TeamDetails", x, num6 + 222f, num4, 206f, T("Засчитанные турниры", "Qualifying victories"));
		Race race2 = projection.Races.FirstOrDefault((Race r) => r.Team == selected);
		if (race2 == null)
		{
			Wrap(parent4, "Details", T("Выберите команду в таблице, чтобы посмотреть её победные турниры и состояние гонки.", "Select a team in the table to view its qualifying wins and race progress."), 20f, 60f, num4 - 40f, 120f);
		}
		else
		{
			Text(parent4, "SelectedTeam", race2.Name, 20f, 52f, num4 - 40f, 28f, 17f, bold: true, 4109761535u);
			Wrap(parent4, "SelectedEvents", T($"Зачётные победы: {race2.Wins} / 4\nChampionship: {((race2.Championships > 0) ? "выполнено" : "нужна победа")}\n", $"Eligible wins: {race2.Wins} / 4\nChampionship: {((race2.Championships > 0) ? "completed" : "required")}\n") + string.Join("\n", race2.Events), 20f, 88f, num4 - 40f, 104f, 12.5f);
		}
		float num12 = Math.Max(160f, num7 - 444f);
		GameObject parent5 = Card("History", x, num6 + 444f, num4, num12, T("История победителей", "Winners history"));
		List<GrandSlamAchievement> list = (Plugin.State?.Achievements ?? new List<GrandSlamAchievement>()).AsEnumerable().Reverse().ToList();
		if (list.Count == 0)
		{
			Wrap(parent5, "NoWinners", T("Первый Grand Slam этой карьеры ещё впереди.", "The first Grand Slam in this career is still to come."), 20f, 60f, num4 - 40f, 70f);
		}
		else
		{
			GameObject parent6 = Scroll(parent5, "WinnersViewport", 16f, 52f, num4 - 32f, num12 - 64f, (float)list.Count * 64f);
			for (int l = 0; l < list.Count; l++)
			{
				GrandSlamAchievement grandSlamAchievement = list[l];
				Text(parent6, "Winner" + l, grandSlamAchievement.WinnerName, 4f, (float)l * 64f, num4 - 64f, 27f, 15f, bold: true, 4109761535u);
				Text(parent6, "WinnerSeason" + l, $"ESL Grand Slam · {new DateTime(grandSlamAchievement.Date).Year} · ${grandSlamAchievement.PrizeMoney.ToString("N0", Culture)}", 4f, (float)l * 64f + 28f, num4 - 64f, 23f, 12f, bold: false, ui.Colour("Good"));
			}
		}
		ui.Call("Look", "ExactSizes", content, exact);
		ManualLogSource log = Plugin.Instance.Log;
		bool isEnabled;
		BepInExInfoLogInterpolatedStringHandler bepInExInfoLogInterpolatedStringHandler = new BepInExInfoLogInterpolatedStringHandler(50, 4, out isEnabled);
		if (isEnabled)
		{
			bepInExInfoLogInterpolatedStringHandler.AppendLiteral("Grand Slam native page rendered: ");
			bepInExInfoLogInterpolatedStringHandler.AppendFormatted(num, "0");
			bepInExInfoLogInterpolatedStringHandler.AppendLiteral("x");
			bepInExInfoLogInterpolatedStringHandler.AppendFormatted(num2, "0");
			bepInExInfoLogInterpolatedStringHandler.AppendLiteral(", font=");
			bepInExInfoLogInterpolatedStringHandler.AppendFormatted(((TMP_FontAsset)ui.Static("Fonts", "BodyAsset")).name);
			bepInExInfoLogInterpolatedStringHandler.AppendLiteral(", teams=");
			bepInExInfoLogInterpolatedStringHandler.AppendFormatted(projection.Races.Count);
			bepInExInfoLogInterpolatedStringHandler.AppendLiteral(".");
		}
		log.LogInfo(bepInExInfoLogInterpolatedStringHandler);
	}

	private GameObject Cardless(GameObject parent, string name, float x, float y, float w, float h)
	{
		GameObject gameObject = ui.New(name, parent.transform);
		ui.Place(gameObject, x, y, w, h);
		ui.Dress(gameObject, ui.Colour("Well"), 0u, 10f).raycastTarget = false;
		return gameObject;
	}

	private void Refresh(bool force = false)
	{
		if (body == null || ui == null || !Active)
		{
			return;
		}
		lock (Plugin.Gate)
		{
			if (!Plugin.Ensure())
			{
				return;
			}
			Rect rect = body.GetComponent<RectTransform>().rect;
			if (!(rect.width < 200f) && !(rect.height < 200f))
			{
				Rules rules = Plugin.State?.Rules ?? new Rules();
				string text = $"{rect.width:0}/{rect.height:0}/{Plugin.CareerKey}/{new DateTime(GlobalValues.CurrentDate.Ticks).Date.Ticks}/{Plugin.State?.Results.Count}/{selected}/{eventsView}/{ui.Colour("PanelBg")}/{ui.Accent}/{ui.Static("Fonts", "BodyAsset")}/{ui.Static("Tr", "Lang")}";
				if (stamp != text)
				{
					stamp = text;
					width = rect.width;
					height = rect.height;
					Build(Plugin.View, rules);
				}
			}
		}
	}

	public void Update()
	{
		try
		{
			Assembly assembly = EmSkinUi.ActiveCore();
			if (assembly == null)
			{
				return;
			}
			if (ui == null || ui.Core != assembly)
			{
				failed = false;
				errors = 0;
				Initialize(assembly);
			}
			if (failed)
			{
				return;
			}
			MainWindows mainWindows = MainWindows.Instance;
			if (mainWindows != null && mainWindows.Pointer != navigationRoot)
			{
				navigationRoot = mainWindows.Pointer;
				Plugin.Instance.Log.LogInfo("[GrandSlam] Navigation root changed: " + navigationRoot);
				ui.AddSidebarDefinition();
			}
			if (window != null && Time.unscaledTime>=next)
			{
				Register();
			}
			if (Plugin.Verbose.Value) NavigationDiagnostics.Tick();
			if (page != null && !Plugin.Panel.Value && Active)
			{
				owner.SwitchWindows("home");
			}
			if (!(Time.unscaledTime < next))
			{
				next = Time.unscaledTime + 0.35f;
				if (ui.Static("Sidebar", "_items") is IList { Count: >0 } list)
				{
					bool hasLegacy = false;
					for (int idx = 0; idx < list.Count; idx++)
					{
						if ((string)EmSkinUi.Field(list[idx], "Key") == "emgrandslam") { hasLegacy = true; break; }
					}
					if (hasLegacy)
					{
						ui.AddSidebarDefinition();
						ui.Call("Sidebar", "Teardown");
						Plugin.Instance.Log.LogInfo("[GrandSlam] Removing legacy sidebar entry through native rebuild.");
					}
				}
				InjectEntry();
				if (Active)
				{
					Refresh();
				}
				if (logos != null)
				{
					ui.CallOn(logos, "Tick", Active);
				}
			}
		}
		catch (Exception e)
		{
			if (errors++ < 5)
			{
				Plugin.Fail("Native EMSkin Grand Slam page", e);
			}
			if (errors >= 5)
			{
				failed = true;
			}
		}
	}

	internal static void Open()
	{
		GrandSlamPanel grandSlamPanel = instance;
		if (grandSlamPanel?.ui != null && Plugin.Panel.Value)
		{
			grandSlamPanel.Register();
			if (!(grandSlamPanel.window == null))
			{
				grandSlamPanel.eventsView = false;
				grandSlamPanel.stamp = "";
				grandSlamPanel.calendarStamp = "";
				MainWindows.Instance.SwitchWindows("emgrandslam");
			}
		}
	}

	private static bool Back()
	{
		GrandSlamPanel grandSlamPanel = instance;
		if (grandSlamPanel == null || !grandSlamPanel.Active || !grandSlamPanel.eventsView)
		{
			return true;
		}
		if (grandSlamPanel.eventScroll != null)
		{
			grandSlamPanel.eventsScroll = grandSlamPanel.eventScroll.verticalNormalizedPosition;
		}
		grandSlamPanel.eventsView = false;
		grandSlamPanel.stamp = "";
		grandSlamPanel.Refresh();
		return false;
	}

	private static void TournamentsLayout()
	{
		instance?.InjectEntry();
	}

	private void InjectEntry()
	{
		if (ui == null || !Plugin.Panel.Value || !(ui.Static("TournamentsPage", "_cal") is GameObject gameObject) || gameObject == null || !gameObject.activeInHierarchy)
		{
			return;
		}
		if (entryParent == null || entryParent.Pointer != gameObject.Pointer || tournamentEntry == null)
		{
			CleanupEntry();
			entryParent = gameObject;
			legendTitle = ui.Static("TournamentsPage", "_legendTitle") as TMP_Text;
			if (legendTitle == null)
			{
				return;
			}
			legendOriginalSize = legendTitle.rectTransform.sizeDelta;
			tournamentEntry = ui.Call("GearKit", "Button", gameObject.transform, "GrandSlamAction", "Grand Slam", 13f, false, new Action(Open), entryClicks);
			ui.Call("GearKit", "Outline", tournamentEntry, 8f);
		}
		if (legendTitle != null)
		{
			Vector2 sizeDelta = legendTitle.rectTransform.sizeDelta;
			legendTitle.rectTransform.sizeDelta = new Vector2(Math.Min(310f, legendOriginalSize.x), sizeDelta.y);
		}
		ui.Call("GearKit", "PlaceButton", tournamentEntry, 350f, 586f, 150f, 36f);
	}

	private void CleanupEntry()
	{
		if (ui != null)
		{
			ui.Forget(entryClicks);
		}
		if (legendTitle != null)
		{
			legendTitle.rectTransform.sizeDelta = legendOriginalSize;
		}
		if (tournamentEntry != null && EmSkinUi.Field(tournamentEntry, "Go") is GameObject gameObject && gameObject != null)
		{
			UnityEngine.Object.Destroy(gameObject);
		}
		tournamentEntry = null;
		entryParent = null;
		legendTitle = null;
	}
}
