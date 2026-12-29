using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class Run2Menu
{
	public static readonly Color Dark = new Color(.08f, .08f, .08f, .96f), Bright = Color.white, Ink = new Color(.05f, .05f, .05f),
		Pale = new Color(.92f, .92f, .92f), Sub = new Color(.7f, .7f, .7f), Grey = new Color(.24f, .24f, .24f), Back = new Color(.04f, .04f, .04f);

	static Font font;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	static void Init()
	{
		SceneManager.sceneLoaded -= OnScene;
		SceneManager.sceneLoaded += OnScene;
	}

	static void OnScene(Scene s, LoadSceneMode mode)
	{
		if (s.name != "LoginScene" && s.name != "MenuScene" && s.name != "GameScene" && s.name != "BuildScene") return;
		var canvases = Resources.FindObjectsOfTypeAll<Canvas>().Where(c => c.gameObject.scene == s).ToArray();
		foreach (var c in canvases) if (c.isRootCanvas || c.transform.parent == null) { Darken(c.transform, s.name == "MenuScene"); if (s.name != "BuildScene") Drain(c.transform); }
		if (s.name == "MenuScene") MainMenu(canvases);
		if (s.name == "GameScene") InMap(canvases);
		foreach (var c in canvases) if (c.GetComponentInChildren<JoinCanvas>(true) != null) c.gameObject.AddComponent<Run2JoinChoice>();
	}

	static readonly HashSet<string> Plain = new HashSet<string> { "", "Background", "UISprite", "InputFieldBackground", "invite_pop_bg", "pattern1_bg", "UIMask", "oval_img1", "box_shadow_bg" };

	static void Darken(Transform root, bool menu)
	{
		foreach (var i in root.GetComponentsInChildren<Image>(true))
		{
			string n = i.name;
			if (n == "Viewport" || n == "PanelViewport" || n == "Knob" || n == "Handle" || n == "Mask") continue;
			if (n.IndexOf("flag", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("levelIm", StringComparison.OrdinalIgnoreCase) >= 0) continue;
			var a = i.color;
			if (n == "Fill" && a.r < .95f) continue;
			bool plain = Plain.Contains(i.sprite == null ? "" : i.sprite.name), button = i.GetComponent<Button>() != null || i.GetComponent<InputField>() != null;
			float max = Mathf.Max(a.r, a.g, a.b), min = Mathf.Min(a.r, a.g, a.b);
			Color? now = null;
			if (max - min < .12f)
			{
				if (!plain) continue;
				if (max > .6f && a.a > .05f) now = new Color(Dark.r, Dark.g, Dark.b, a.a < .9f ? Mathf.Max(a.a, .55f) : .97f);
				else if (max > .15f && max <= .6f) now = new Color(.18f, .18f, .18f, Mathf.Clamp(a.a, .75f, 1f));
				else if (max <= .15f && a.a > .3f) now = new Color(.05f, .05f, .05f, a.a);
				if (button && now != null)
				{
					if (a.a >= .9f) now = Grey;
					else if (max < .3f || a.a < .3f) now = null;
				}
			}
			else if (a.r > .75f && a.g < .35f && a.b < .4f)
			{
				now = menu && plain && n.EndsWith("Button") ? Dark : new Color(.3f, .3f, .3f, a.a);
			}
			else if (a.g > .6f && a.r < .35f && a.b < .5f) now = i.GetComponentInChildren<Text>(true) != null ? new Color(.3f, .3f, .3f, a.a) : new Color(.9f, .9f, .9f, a.a);
			if (now != null) i.color = now.Value;
		}
		foreach (var t in root.GetComponentsInChildren<Text>(true))
		{
			if (font == null) font = t.font;
			var a = t.color;
			float max = Mathf.Max(a.r, a.g, a.b), min = Mathf.Min(a.r, a.g, a.b);
			if (max < .55f && max - min < .25f) t.color = new Color(.94f, .94f, .94f, a.a > .1f ? Mathf.Max(a.a, .85f) : a.a);
			else if (a.r > .8f && a.g < .25f && a.b < .25f) t.color = new Color(1f, 1f, 1f, a.a);
		}
	}

	public static void Tag(Image pc, Image mobile)
	{
		mobile.gameObject.SetActive(false);
		pc.gameObject.SetActive(true);
		var t = pc.GetComponentInChildren<Text>(true);
		if (t != null) t.text = "Run²";
	}

	public static void Drain(Transform root)
	{
		foreach (var i in root.GetComponentsInChildren<Image>(true))
		{
			var a = i.color;
			if (Mathf.Max(a.r, a.g, a.b) - Mathf.Min(a.r, a.g, a.b) < .12f || !Plain.Contains(i.sprite == null ? "" : i.sprite.name)) continue;
			if (i.name.IndexOf("levelIm", StringComparison.OrdinalIgnoreCase) < 0) i.color = new Color(.32f, .32f, .32f, a.a);
		}
		foreach (var t in root.GetComponentsInChildren<Text>(true))
		{
			var a = t.color;
			if (Mathf.Max(a.r, a.g, a.b) - Mathf.Min(a.r, a.g, a.b) > .2f) t.color = new Color(.85f, .85f, .85f, a.a);
		}
	}

	static void MainMenu(Canvas[] canvases)
	{
		foreach (var c in Camera.allCameras) c.backgroundColor = Back;
		foreach (var r in UnityEngine.Object.FindObjectsOfType<MeshRenderer>()) if (r.name == "Plane") r.enabled = false;
		foreach (var w in UnityEngine.Object.FindObjectsOfType<LPWAsset.LowPolyWaterScript>()) w.gameObject.SetActive(false);
		MenuSettings(canvases);
		var main = UnityEngine.Object.FindObjectOfType<CanvasMainMenu>(true);
		var top = canvases.Select(c => c.transform.Find("topMenu")).FirstOrDefault(t => t != null);
		var explore = top == null ? null : top.Find("exploreButton");
		if (main == null || explore == null) { Debug.LogWarning("[RUN2] main menu bar not found"); return; }

		var page = Run2MapPage.Make(main, canvases);
		var tab = CloneButton(explore, "Run2 maps tab", "Bhop Pro", "ui_Runner", page.Show);
		tab.transform.SetSiblingIndex(explore.GetSiblingIndex() + 1);

		var look = canvases.SelectMany(c => c.GetComponentsInChildren<Button>(true)).FirstOrDefault(b => b.name == "searchButton" && b.onClick.GetPersistentEventCount() > 0);
		var lists = UnityEngine.Object.FindObjectOfType<CanvasMapList>(true);
		if (look != null && lists != null) look.onClick.AddListener(() => { lists.inputSearchArea.Select(); lists.inputSearchArea.ActivateInputField(); });

		page.Tab = main.leftNavButtons.Length;
		main.leftNavButtons = main.leftNavButtons.Concat(new[] { tab.GetComponent<Image>() }).ToArray();
	}

	static Button CloneButton(Transform from, string name, string label, string icon, Action click)
	{
		var go = UnityEngine.Object.Instantiate(from.gameObject, from.parent, false);
		go.name = name;
		go.SetActive(true);
		var image = go.transform.GetComponentsInChildren<Image>(true).First(i => i.gameObject != go);
		image.sprite = Art(icon, 0);
		image.preserveAspect = true;
		var text = go.GetComponentInChildren<Text>(true);
		text.name = "Run2 label";
		Run2Words.Label(text, label);
		var b = go.GetComponent<Button>();
		b.onClick = new Button.ButtonClickedEvent();
		Click(b, click);
		return b;
	}

	public static void Click(Button b, Action click)
	{
		b.navigation = new Navigation { mode = Navigation.Mode.None };
		b.onClick.AddListener(() =>
		{
			if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
			click();
		});
	}

	static void InMap(Canvas[] canvases)
	{
		var settings = canvases.FirstOrDefault(c => c.GetComponent<SettingsCanvas>() != null);
		var bar = settings == null ? null : settings.transform.Find("bottomPanel");
		var join = bar == null ? null : bar.Find("joinRoomButton");
		if (join != null)
		{
			var b = CloneButton(join, "Run2 mod button", "MOD MENU", "ui_Sliders", Run2Settings.Show);
			b.GetComponent<Image>().color = new Color(.3f, .3f, .3f, .9f);
			var close = bar.Find("closeButton");
			if (close != null) b.transform.SetSiblingIndex(close.GetSiblingIndex());
		}
		else Debug.LogWarning("[RUN2] pause menu bar not found");

		Run2BhopHud.Make(canvases);
		if (settings != null) BlurSwitch(settings.transform.Find("PanelInputGui"), new Vector2(818f, -505f));
	}

	static void BlurSwitch(Transform like, Vector2 at)
	{
		if (like == null) { Debug.LogWarning("[RUN2] settings switch not found"); return; }
		var go = UnityEngine.Object.Instantiate(like.gameObject, like.parent, false);
		go.name = "Run2 motion blur";
		((RectTransform)go.transform).anchoredPosition = at;
		var text = go.GetComponentInChildren<Text>(true);
		text.name = "Run2 label";
		Run2Words.Label(text, "Motion blur");
		GameObject on = go.transform.Find("onImg").gameObject, off = go.transform.Find("offImg").gameObject;
		Action show = () => { on.SetActive(Run2Look.MotionBlur); off.SetActive(!Run2Look.MotionBlur); };
		var b = go.GetComponent<Button>();
		b.onClick = new Button.ButtonClickedEvent();
		Click(b, () => { Run2Look.MotionBlur = !Run2Look.MotionBlur; Run2Look.Save(); PlayerPrefs.Save(); show(); });
		show();
	}

	static void MenuSettings(Canvas[] canvases)
	{
		var settings = canvases.FirstOrDefault(c => c.GetComponent<SettingsCanvas>() != null);
		if (settings == null) return;
		BlurSwitch(settings.transform.Find("inputguiButton"), new Vector2(1033f, -411f));
		var like = settings.transform.Find("controlsButton");
		if (like == null) return;
		var go = UnityEngine.Object.Instantiate(like.gameObject, like.parent, false);
		go.name = "Run2 mod button";
		((RectTransform)go.transform).anchoredPosition = new Vector2(740f, -801f);
		var text = go.GetComponentInChildren<Text>(true);
		text.name = "Run2 label";
		Run2Words.Label(text, "Mod Menu");
		var b = go.GetComponent<Button>();
		b.onClick = new Button.ButtonClickedEvent();
		Click(b, Run2Settings.Show);
	}

	public static Transform NewCanvas(string name, int order)
	{
		var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)) { layer = 5 };
		var c = go.GetComponent<Canvas>();
		c.renderMode = RenderMode.ScreenSpaceOverlay;
		c.sortingOrder = order;
		var s = go.GetComponent<CanvasScaler>();
		s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		s.referenceResolution = new Vector2(1920f, 1300f);
		s.matchWidthOrHeight = .5f;
		return go.transform;
	}

	public static RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max, Vector2 at, Vector2 size, Vector2 pivot)
	{
		var r = (RectTransform)new GameObject(name, typeof(RectTransform)) { layer = 5 }.transform;
		r.SetParent(parent, false);
		r.anchorMin = min;
		r.anchorMax = max;
		r.pivot = pivot;
		r.anchoredPosition = at;
		r.sizeDelta = size;
		return r;
	}

	public static RectTransform Box(string name, Transform parent, Vector2 min, Vector2 max, Vector2 at, Vector2 size, Vector2 pivot, Color c)
	{
		var r = Rect(name, parent, min, max, at, size, pivot);
		r.gameObject.AddComponent<Image>().color = c;
		return r;
	}

	public static RectTransform Round(string name, Transform parent, Vector2 min, Vector2 max, Vector2 at, Vector2 size, Vector2 pivot, Color c)
	{
		var r = Box(name, parent, min, max, at, size, pivot, c);
		var i = r.GetComponent<Image>();
		i.sprite = Art("ui_Surface", 28f);
		i.type = Image.Type.Sliced;
		return r;
	}

	public static Text Words(Transform parent, string text, int size, TextAnchor side, Color c)
	{
		var t = Rect("text", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(.5f, .5f)).gameObject.AddComponent<Run2Text>();
		t.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
		t.text = text;
		t.fontSize = size;
		t.alignment = side;
		t.color = c;
		t.raycastTarget = false;
		t.horizontalOverflow = HorizontalWrapMode.Overflow;
		t.verticalOverflow = VerticalWrapMode.Overflow;
		return t;
	}

	public static void Edge(Transform on, Color c)
	{
		var i = Rect("edge", on, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(.5f, .5f)).gameObject.AddComponent<Image>();
		i.sprite = Art("ui_Outline", 28f);
		i.type = Image.Type.Sliced;
		i.fillCenter = false;
		i.color = c;
		i.raycastTarget = false;
	}

	static readonly Dictionary<string, Sprite> art = new Dictionary<string, Sprite>();

	public static Sprite Art(string file, float border)
	{
		Sprite s;
		if (art.TryGetValue(file, out s) && s != null) return s;
		var t = Resources.Load<Texture2D>("Run2/tex/" + file);
		if (t == null) { Debug.LogWarning("[RUN2] missing picture " + file); return null; }
		s = Sprite.Create(t, new Rect(0f, 0f, t.width, t.height), new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect, Vector4.one * border);
		return art[file] = s;
	}
}

public class Run2MapPage : MonoBehaviour
{
	static readonly string[] Titles = { "SPEEDRUN", "KZ", "SURF", "PARKOUR", "DEATHRUN", "CASUAL", "FIGHT" };
	static int group;

	public int Tab;

	CanvasMainMenu main;
	RectTransform tileOf;
	GameObject[] others;
	readonly Image[] tabs = new Image[Titles.Length];
	readonly Text[] tabWords = new Text[Titles.Length];
	readonly RectTransform[] lists = new RectTransform[Titles.Length];
	readonly Dictionary<string, Texture2D> pictures = new Dictionary<string, Texture2D>();
	static Run2MapPage me;
	CanvasMapList mapList;
	RectTransform all;
	Text nothing;
	readonly Dictionary<string, string[]> info = new Dictionary<string, string[]>();
	ScrollRect scroll;

	static readonly Dictionary<string, int> online = new Dictionary<string, int>();
	static readonly Dictionary<string, float> nextAsk = new Dictionary<string, float>();
	readonly List<string> asking = new List<string>();
	readonly List<KeyValuePair<string, RectTransform>> counts = new List<KeyValuePair<string, RectTransform>>();

	void OnEnable() { if (me == this) StartCoroutine(Ask()); }

	void OnDisable()
	{
		foreach (var r in asking) nextAsk.Remove(r);
		asking.Clear();
	}

	System.Collections.IEnumerator Ask()
	{
		while (true)
		{
			foreach (var c in counts)
			{
				if (asking.Count >= 3) break;
				float next;
				if (nextAsk.TryGetValue(c.Key, out next) && Time.unscaledTime < next || asking.Contains(c.Key) || !Seen(c.Value.parent)) continue;
				asking.Add(c.Key);
				StartCoroutine(Count(c.Key));
			}
			yield return new WaitForSecondsRealtime(.05f);
		}
	}

	bool Seen(Transform tile)
	{
		if (!tile.gameObject.activeInHierarchy) return false;
		float y = scroll.viewport.InverseTransformPoint(tile.position).y;
		return y > scroll.viewport.rect.yMin - 200f && y < scroll.viewport.rect.yMax + 200f;
	}

	System.Collections.IEnumerator Count(string room)
	{
		using (var q = UnityEngine.Networking.UnityWebRequest.Get(Run2Online.Info + "/map/" + UnityEngine.Networking.UnityWebRequest.EscapeURL(room)))
		{
			q.timeout = 10;
			yield return q.SendWebRequest();
			var all = q.result == UnityEngine.Networking.UnityWebRequest.Result.Success ? new JSONObject(q.downloadHandler.text)["mapinfos"] : null;
			bool good = all != null && all.list != null;
			nextAsk[room] = Time.unscaledTime + (good ? 45f : 15f);
			asking.Remove(room);
			if (!good) yield break;
			int n = 0;
			foreach (var one in all.list) if (one["user"] != null) n += Mathf.Clamp((int)one["user"].n, 0, 1000);
			online[room] = n;
			foreach (var c in counts) if (c.Key == room) Tell(c);
		}
	}

	static void Tell(KeyValuePair<string, RectTransform> c)
	{
		int n;
		c.Value.gameObject.SetActive(online.TryGetValue(c.Key, out n));
		var t = c.Value.GetComponentInChildren<Text>(true);
		t.text = n + " " + Run2Words.T("online");
		t.color = n > 0 ? Color.white : Run2Menu.Sub;
	}

	public static Run2MapPage Make(CanvasMainMenu main, Canvas[] canvases)
	{
		var root = Run2Menu.NewCanvas("Run2 maps", 1);
		var p = root.gameObject.AddComponent<Run2MapPage>();
		p.main = main;
		var list = UnityEngine.Object.FindObjectOfType<CanvasMapList>(true);
		p.mapList = list;
		me = p;
		p.tileOf = list != null ? list.panelElement : null;
		p.others = canvases.Where(c => c.name == "CanvasMainMenu" || c.name == "CanvasMapList" || c.name == "CanvasSettings" || c.name == "CanvasSeasonList").Select(c => c.gameObject).ToArray();
		p.Build(root);
		root.gameObject.SetActive(false);
		return p;
	}

	void Build(Transform root)
	{
		string file = Path.Combine(Application.streamingAssetsPath, "bhop", "goals.txt");
		if (File.Exists(file)) foreach (var l in File.ReadAllLines(file).Select(l => l.Split('\t')).Where(l => l.Length == 3)) info[l[0]] = l;

		Vector2 top = new Vector2(.5f, 1f), mid = new Vector2(.5f, .5f);
		var used = Enumerable.Range(0, Titles.Length).Where(i => Run2Maps.List(i).Length > 0).ToArray();
		for (int n = 0; n < used.Length; n++)
		{
			int k = used[n];
			var t = Run2Menu.Box("tab " + Titles[k], root, top, top, new Vector2((n - used.Length / 2f) * 232f, -166f), new Vector2(224f, 66f), top, Run2Menu.Dark);
			tabs[k] = t.GetComponent<Image>();
			tabWords[k] = Run2Menu.Words(t, Titles[k] + (k == 6 ? "" : "  " + Run2Maps.List(k).Length), 25, TextAnchor.MiddleCenter, Color.white);
			t.gameObject.AddComponent<Button>().onClick.AddListener(() => { group = k; if (mapList != null) mapList.StopSearch(); Pick(k); });
		}
		var race = Run2Menu.Box("tab RACE", root, top, top, new Vector2(used.Length / 2f * 232f, -166f), new Vector2(224f, 66f), top, Run2Menu.Grey);
		Run2Menu.Words(race, "RACE", 25, TextAnchor.MiddleCenter, Color.white).fontStyle = FontStyle.Bold;
		Run2Menu.Click(race.gameObject.AddComponent<Button>(), Run2Race.Menu);
		var view = Run2Menu.Box("maps", root, Vector2.zero, Vector2.one, new Vector2(0f, -120f), new Vector2(-60f, -270f), mid, Color.clear);
		view.gameObject.AddComponent<RectMask2D>();
		scroll = view.gameObject.AddComponent<ScrollRect>();
		scroll.horizontal = false;
		scroll.scrollSensitivity = 60f;
		scroll.movementType = ScrollRect.MovementType.Clamped;
		scroll.viewport = view;
	}

	public static bool Return;

	public static void Returning()
	{
		if (!Return || me == null || SceneManager.GetActiveScene().name != "MenuScene") return;
		Return = false;
		if (Run2Maps.Kind >= 0 && Run2Maps.Kind < Titles.Length) group = Run2Maps.Kind;
		me.Show();
	}

	static string Plain(string s) { return new string(s.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray()); }

	public static bool Open()
	{
		if (me == null) return false;
		me.Show();
		return true;
	}

	public static bool Search(string text)
	{
		if (me == null || !me.gameObject.activeSelf) return false;
		me.Find(Plain(text));
		return true;
	}

	void Find(string text)
	{
		if (text == "") { Pick(group); return; }
		if (all == null)
		{
			all = Grid("list search");
			Fill(all, Enumerable.Range(0, Titles.Length).SelectMany(i => Run2Maps.List(i)).Distinct());
			nothing = Run2Menu.Words(scroll.transform, "No Bhop Pro map with that name", 40, TextAnchor.UpperCenter, Run2Menu.Sub);
		}
		int found = 0;
		foreach (Transform t in all)
		{
			string[] about;
			bool yes = Plain(t.name).Contains(text) || info.TryGetValue(t.name, out about) && Plain(about[2]).Contains(text);
			t.gameObject.SetActive(yes);
			if (yes) found++;
		}
		for (int i = 0; i < Titles.Length; i++)
		{
			if (lists[i] != null) lists[i].gameObject.SetActive(false);
			Lit(i, false);
		}
		all.gameObject.SetActive(true);
		nothing.gameObject.SetActive(found == 0);
		scroll.content = all;
		scroll.verticalNormalizedPosition = 1f;
	}

	public void Show()
	{
		if (mapList != null) mapList.StopSearch();
		foreach (var o in others) o.SetActive(false);
		gameObject.SetActive(true);
		main.On_ChangeColorButton(Tab);
		Pick(group);
	}

	void LateUpdate()
	{
		if (!others.Any(o => o.activeSelf)) return;
		gameObject.SetActive(false);
		var t = main.leftNavButtons[Tab];
		t.color = Run2Menu.Dark;
		foreach (var g in t.GetComponentsInChildren<Graphic>()) if (g != t) g.color = Color.white;
	}

	void OnDestroy() { foreach (var t in pictures.Values) Destroy(t); }

	void Pick(int k)
	{
		group = k;
		if (lists[k] == null) Fill(lists[k] = Grid("list " + Titles[k]), Run2Maps.List(k));
		for (int i = 0; i < Titles.Length; i++)
		{
			Lit(i, i == k);
			if (lists[i] != null) lists[i].gameObject.SetActive(i == k);
		}
		if (all != null) { all.gameObject.SetActive(false); nothing.gameObject.SetActive(false); }
		scroll.content = lists[k];
		scroll.verticalNormalizedPosition = 1f;
	}

	void Lit(int i, bool on)
	{
		if (tabs[i] == null) return;
		tabs[i].color = on ? Run2Menu.Bright : Run2Menu.Dark;
		tabWords[i].color = on ? Run2Menu.Ink : Run2Menu.Pale;
		tabWords[i].fontStyle = on ? FontStyle.Bold : FontStyle.Normal;
	}

	RectTransform Grid(string name)
	{
		Vector2 tl = new Vector2(0f, 1f), top = new Vector2(.5f, 1f), tr = Vector2.one;
		var list = Run2Menu.Rect(name, scroll.transform, tl, tr, Vector2.zero, Vector2.zero, top);
		var grid = list.gameObject.AddComponent<GridLayoutGroup>();
		grid.padding = new RectOffset(0, 0, 0, 30);
		grid.childAlignment = TextAnchor.UpperLeft;
		grid.cellSize = new Vector2(350f, 400f);
		grid.spacing = new Vector2(30f, 30f);
		list.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
		return list;
	}

	void Fill(RectTransform list, IEnumerable<string> maps)
	{
		foreach (var m in maps)
		{
			string map = m, best = Run2Maps.Best(m);
			string[] about;
			info.TryGetValue(m, out about);
			if (tileOf == null) { Debug.LogWarning("[RUN2] the game's map tile was not found"); return; }
			var tile = CanvasMapList.AddNewElement(tileOf, list, about != null ? Run2Words.T("Goal " + about[1] + " s") : "", Run2Settings.Nice(about != null ? about[2] : m).Replace('-', ' '), Run2Words.T(Run2Fight.Is(m) ? "Fight friends or bots" : Run2Far.Is(m) ? "No speed limit" : best == "" ? "Not finished yet" : "Best " + best));
			tile.name = m;
			if (!Run2Fight.Is(m) && !Run2Far.Is(m)) Run2Stars.Row(tile, Vector2.zero, new Vector2(72f, 106f), 34f, Run2Stars.Count(m, PlayerPrefs.GetInt("run2_best_" + m, 0)));
			foreach (var b in tile.GetComponentsInChildren<Button>(true))
			{
				b.onClick = new Button.ButtonClickedEvent();
				b.navigation = new Navigation { mode = Navigation.Mode.None };
				b.onClick.AddListener(() => Run2Maps.Play(map));
			}
			Texture2D pic;
			var frame = tile.Find("pnlMap/Image").GetComponent<RawImage>();
			if (!Run2Fight.Is(m) && !Run2Far.Is(m) && !Run2Maps.Retired(m))
			{
				var box = Run2Menu.Round("online", frame.transform, Vector2.one, Vector2.one, new Vector2(-10f, -10f), new Vector2(136f, 40f), Vector2.one, new Color(.05f, .05f, .05f, .82f));
				box.GetComponent<Image>().raycastTarget = false;
				var say = Run2Menu.Words(box, "", 22, TextAnchor.MiddleCenter, Color.white);
				say.raycastTarget = false;
				var c = new KeyValuePair<string, RectTransform>(Run2Online.RoomName(m), box);
				counts.Add(c);
				Tell(c);
			}
			if (pictures.TryGetValue(m, out pic)) { frame.texture = pic; continue; }
			string file = Path.Combine(Application.streamingAssetsPath, "bhop", "thumbs", m + ".jpg");
			if (!File.Exists(file)) continue;
			pic = new Texture2D(2, 2, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp };
			pic.LoadImage(File.ReadAllBytes(file), true);
			pictures[m] = pic;
			frame.texture = pic;
		}
	}
}

public class Run2JoinChoice : MonoBehaviour
{
	public static bool Bhop { get; private set; }

	GameObject ask;
	JoinCanvas join;

	void OnEnable()
	{
		Bhop = false;
		if (ask == null) Build();
		ask.SetActive(true);
		ask.transform.SetAsLastSibling();
	}

	void OnDisable() { Bhop = false; }

	void Build()
	{
		join = GetComponentInChildren<JoinCanvas>(true);
		Vector2 mid = new Vector2(.5f, .5f);
		var back = Run2Menu.Box("Run2 join choice", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, mid, Run2Menu.Back);
		ask = back.gameObject;
		Run2Menu.Words(Run2Menu.Rect("title", back, mid, mid, new Vector2(0f, 230f), new Vector2(1000f, 90f), mid), "WHICH GAME IS THE CODE FOR?", 48, TextAnchor.MiddleCenter, Color.white);
		Option(back, "PRIVATE ROOM", new Vector2(430f, 40f), new Vector2(400f, 200f), Run2Menu.Grey, () => { CloseWindow(); Run2RoomPage.Show(); });
		Option(back, "BHOP PRO", new Vector2(-430f, 40f), new Vector2(400f, 200f), Run2Menu.Grey, () => Choose(true));
		Option(back, "RUN PRO", new Vector2(0f, 40f), new Vector2(400f, 200f), Run2Menu.Grey, () => Choose(false));
		Option(back, "CLOSE", new Vector2(0f, -170f), new Vector2(300f, 100f), new Color(1f, 1f, 1f, .08f), CloseWindow);
	}

	void CloseWindow()
	{
		var close = transform.Find("btnClose");
		var own = close != null ? close.GetComponent<Button>() : null;
		if (own != null) own.onClick.Invoke();
		gameObject.SetActive(false);
	}

	static void Option(Transform on, string words, Vector2 at, Vector2 size, Color c, UnityEngine.Events.UnityAction click)
	{
		Vector2 mid = new Vector2(.5f, .5f);
		var b = Run2Menu.Box("choose " + words, on, mid, mid, at, size, mid, c);
		Run2Menu.Words(b, words, 44, TextAnchor.MiddleCenter, Color.white);
		var press = b.gameObject.AddComponent<Button>();
		press.navigation = new Navigation { mode = Navigation.Mode.None };
		press.onClick.AddListener(click);
	}

	void Choose(bool bhop)
	{
		Bhop = bhop;
		join.ClearRoomId();
		join.titleText.text = Run2Words.T(bhop ? "ENTER BHOP PRO ROOM ID" : "ENTER RUN PRO ROOM ID");
		ask.SetActive(false);
	}
}
