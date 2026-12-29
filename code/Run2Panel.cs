using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class Run2Panel : MonoBehaviour
{
	static readonly string[] Tabs = { "COSMETICS", "LEVEL", "LOOKS", "SCREEN", "KEYS", "MUSIC", "HUD" };
	const int HudTab = 6;
	const float Tall = 76f, Gap = 10f;
	static readonly Vector2 Mid = new Vector2(.5f, .5f), Top = new Vector2(.5f, 1f), TopLeft = new Vector2(0f, 1f);
	static Run2Panel me;
	static int tab, kind, wear;

	Transform root;
	RectTransform page, box;
	RectTransform list;
	float wide;
	Action close;
	readonly List<Action> refresh = new List<Action>();

	public static bool Alive { get { return me != null; } }

	public static void Set(bool open, Action close)
	{
		if (me != null) Destroy(me.gameObject);
		me = null;
		Run2Hud.Editing = false;
		if (!open) return;
		var r = Run2Menu.NewCanvas("Run2 menu", 70);
		me = r.gameObject.AddComponent<Run2Panel>();
		me.root = r;
		me.close = close;
		me.Page(tab);
	}

	bool levelChanged;

	void OnDestroy()
	{
		Run2Keys.Stop();
		if (levelChanged) Run2Online.MarkChanged();
		Uncover();
		if (me == this) me = null;
	}

	readonly List<Canvas> covering = new List<Canvas>();

	void Uncover()
	{
		foreach (var c in covering) if (c != null) c.enabled = true;
		covering.Clear();
	}

	public static bool Covers(Vector2 at)
	{
		return me != null && me.box != null && RectTransformUtility.RectangleContainsScreenPoint(me.box, new Vector2(at.x, Screen.height - at.y), null);
	}

	public static void Redraw() { if (me != null) me.Page(tab); }

	void Page(int n)
	{
		tab = n;
		Run2Keys.Stop();
		refresh.Clear();
		if (page != null) Destroy(page.gameObject);
		bool hud = n == HudTab;
		Run2Hud.Editing = hud;
		Uncover();
		if (hud) foreach (var c in new Component[] { FindObjectOfType<SettingsCanvas>(), FindObjectOfType<ScoreBoardCanvas>() })
			{
				var own = c != null ? c.GetComponentInParent<Canvas>() : null;
				if (own == null || !own.enabled) continue;
				own.enabled = false;
				covering.Add(own);
			}
		page = Run2Menu.Box("page", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Mid, hud ? Color.clear : new Color(.03f, .03f, .03f, .94f));

		RectTransform view;
		if (hud)
		{
			wide = 980f;
			box = Run2Menu.Round("box", page, Mid, Mid, Vector2.zero, new Vector2(1040f, 640f), Mid, new Color(.07f, .07f, .07f, .97f));
			view = Run2Menu.Box("view", box, Vector2.zero, Vector2.one, new Vector2(0f, 38f), new Vector2(-60f, -136f), Mid, Color.clear);
			Bottom(box, new Vector2(0f, 20f), 300f, "BACK", () => Page(0));
		}
		else
		{
			wide = 1560f;
			box = page;
			var bar = Run2Menu.Box("tabs", page, TopLeft, Vector2.one, Vector2.zero, new Vector2(0f, 96f), Top, new Color(.08f, .08f, .08f, 1f));
			view = Run2Menu.Box("view", page, new Vector2(.5f, 0f), Top, new Vector2(0f, 8f), new Vector2(wide, -260f), Mid, Color.clear);
			Bottom(page, new Vector2(0f, 26f), 420f, "BACK", close);
			for (int i = 0; i < Tabs.Length; i++)
			{
				int k = i;
				var t = Run2Menu.Box("tab " + Tabs[i], bar, Top, Top, new Vector2((i - (Tabs.Length - 1) / 2f) * 250f, 0f), new Vector2(248f, 96f), Top, i == n ? Run2Menu.Bright : new Color(.08f, .08f, .08f, 1f));
				Run2Menu.Words(t, Tabs[i], 32, TextAnchor.MiddleCenter, i == n ? Run2Menu.Ink : Color.white).fontStyle = FontStyle.Bold;
				Run2Menu.Click(t.gameObject.AddComponent<Button>(), () => Page(k));
			}
		}
		view.gameObject.AddComponent<RectMask2D>();
		var scroll = view.gameObject.AddComponent<ScrollRect>();
		scroll.horizontal = false;
		scroll.scrollSensitivity = 60f;
		scroll.movementType = ScrollRect.MovementType.Clamped;
		scroll.viewport = view;
		list = scroll.content = Run2Menu.Rect("list", view, TopLeft, Vector2.one, Vector2.zero, Vector2.zero, Top);
		var v = list.gameObject.AddComponent<VerticalLayoutGroup>();
		v.spacing = Gap;
		v.childControlHeight = v.childControlWidth = true;
		v.childForceExpandHeight = false;
		list.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

		if (n == 0) Cosmetics();
		else if (n == 1) Levels();
		else if (n == 2) Looks();
		else if (n == 3) Display();
		else if (n == 4) Keys();
		else if (n == 5) Music();
		else Hud();
		foreach (var r in refresh) r();
	}

	void Did() { foreach (var r in refresh) r(); }

	static void Bottom(Transform on, Vector2 at, float w, string words, Action click)
	{
		var b = Run2Menu.Round("press " + words, on, new Vector2(.5f, 0f), new Vector2(.5f, 0f), at, new Vector2(w, 78f), new Vector2(.5f, 0f), Color.white);
		Run2Menu.Words(b, words, 34, TextAnchor.MiddleCenter, Run2Menu.Ink).fontStyle = FontStyle.Bold;
		Run2Menu.Click(b.gameObject.AddComponent<Button>(), click);
	}

	RectTransform Row(string label, float tall)
	{
		var r = Run2Menu.Box("row " + label, list, TopLeft, TopLeft, Vector2.zero, Vector2.zero, TopLeft, new Color(.11f, .11f, .11f, 1f));
		var size = r.gameObject.AddComponent<LayoutElement>();
		size.minHeight = size.preferredHeight = tall;
		if (label != "")
		{
			var t = Run2Menu.Words(Run2Menu.Rect("label", r, TopLeft, TopLeft, new Vector2(26f, 0f), new Vector2(wide * .5f, Tall), TopLeft), label, 30, TextAnchor.MiddleLeft, Color.white);
			t.raycastTarget = false;
		}
		return r;
	}

	RectTransform Key(Transform on, float x, float y, float w, float h, string words, Func<bool> lit, Action click)
	{
		var b = Run2Menu.Round("press " + words, on, TopLeft, TopLeft, new Vector2(x, y), new Vector2(w, h), TopLeft, Run2Menu.Grey);
		var t = Run2Menu.Words(b, words, 26, TextAnchor.MiddleCenter, Color.white);
		var i = b.GetComponent<Image>();
		Run2Menu.Click(b.gameObject.AddComponent<Button>(), () => { click(); Did(); });
		if (lit != null) refresh.Add(() => { bool on1 = lit(); i.color = on1 ? Color.white : Run2Menu.Grey; t.color = on1 ? Run2Menu.Ink : Color.white; });
		return b;
	}

	void Tick(string label, Func<bool> get, Action<bool> set)
	{
		var r = Row(label, Tall);
		Text words = null;
		var b = Key(r, wide - 170f, -10f, 150f, Tall - 20f, "OFF", get, () => set(!get()));
		words = b.GetComponentInChildren<Text>();
		refresh.Add(() => words.text = get() ? "ON" : "OFF");
	}

	void Pick(string label, string[] names, int columns, Func<int> get, Action<int> set)
	{
		float left = wide * (columns > 5 ? .2f : .32f), space = wide - left - 20f, w = (space - (columns - 1) * 8f) / columns, h = Tall - 20f;
		int lines = (names.Length + columns - 1) / columns;
		var r = Row(label, 20f + lines * h + (lines - 1) * 8f);
		for (int i = 0; i < names.Length; i++)
		{
			int k = i;
			Key(r, left + i % columns * (w + 8f), -10f - i / columns * (h + 8f), w, h, names[i], () => get() == k, () => set(k));
		}
	}

	void Colours(string label, string first, string last, Func<int> get, Action<int> set)
	{
		var r = Row(label, Tall);
		float x = wide * .32f;
		if (first != null) { Key(r, x, -10f, 140f, Tall - 20f, first, () => get() == 0, () => set(0)); x += 150f; }
		int from = first != null ? 1 : 0;
		for (int i = 0; i < 8; i++)
		{
			int k = i + from;
			var ring = Run2Menu.Round("colour " + i, r, TopLeft, TopLeft, new Vector2(x, -12f), new Vector2(52f, 52f), TopLeft, Color.white);
			Run2Menu.Round("inside", ring, Mid, Mid, Vector2.zero, new Vector2(40f, 40f), Mid, Run2Players.Palette[i]).GetComponent<Image>().raycastTarget = false;
			Run2Menu.Click(ring.gameObject.AddComponent<Button>(), () => { set(k); Did(); });
			var edge = ring.GetComponent<Image>();
			refresh.Add(() => edge.color = get() == k ? Color.white : new Color(.11f, .11f, .11f, 1f));
			x += 60f;
		}
		if (last != null) Key(r, x + 8f, -10f, 140f, Tall - 20f, last, () => get() == 8, () => set(8));
	}

	void Note(string words, float tall)
	{
		var r = Run2Menu.Rect("note", list, TopLeft, TopLeft, Vector2.zero, Vector2.zero, TopLeft);
		var size = r.gameObject.AddComponent<LayoutElement>();
		size.minHeight = size.preferredHeight = tall;
		Run2Menu.Words(r, words, 28, TextAnchor.MiddleLeft, Run2Menu.Sub).horizontalOverflow = HorizontalWrapMode.Wrap;
	}

	void Slide(string label, Func<float> get, Action<float> set)
	{
		var r = Row(label, Tall);
		var bar = Run2Menu.Rect("slider", r, TopLeft, TopLeft, new Vector2(wide * .32f, -18f), new Vector2(wide * .68f - 160f, 40f), TopLeft);
		var back = Run2Menu.Box("back", bar, new Vector2(0f, .5f), new Vector2(1f, .5f), Vector2.zero, new Vector2(0f, 10f), Mid, new Color(.3f, .3f, .3f, 1f));
		var area = Run2Menu.Rect("area", bar, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-30f, 0f), Mid);
		var fill = Run2Menu.Box("fill", bar, new Vector2(0f, .35f), new Vector2(0f, .65f), Vector2.zero, Vector2.zero, Mid, Color.white);
		var knob = Run2Menu.Round("knob", area, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(30f, 0f), Mid, Color.white);
		back.GetComponent<Image>().raycastTarget = true;
		var s = bar.gameObject.AddComponent<Slider>();
		s.navigation = new Navigation { mode = Navigation.Mode.None };
		s.fillRect = fill;
		s.handleRect = knob;
		s.targetGraphic = knob.GetComponent<Image>();
		s.value = get();
		var number = Run2Menu.Words(Run2Menu.Rect("number", r, Vector2.one, Vector2.one, new Vector2(-20f, 0f), new Vector2(110f, Tall), Vector2.one), "", 28, TextAnchor.MiddleRight, Color.white);
		s.onValueChanged.AddListener(x => { set(Mathf.Round(x * 20f) / 20f); number.text = Mathf.RoundToInt(get() * 100f) + "%"; });
		refresh.Add(() => number.text = Mathf.RoundToInt(get() * 100f) + "%");
	}

	static readonly string[] Kinds = { "ALL", "M9 BAYONET", "KARAMBIT", "BUTTERFLY", "SPINNER", "SWORD", "GUN" };

	static readonly string[] Wears = { "KNIVES", "GLOVES", "CAPES", "EFFECTS", "PROFILE" };

	void Cosmetics()
	{
		Choices("wear ", Wears, wear, 30, k => wear = k);
		if (wear == 0) Knives();
		else if (wear == 1) Gloves();
		else if (wear == 2) Capes();
		else if (wear == 3) Sparkles();
		else Profile();
	}

	void Own(string title, bool isCape, Func<bool> get, Action<bool> set)
	{
		const float High = 130f;
		var pic = isCape ? Run2Custom.CapePicture : Run2Custom.FacePicture;
		var r = Row(title, High);
		var p = Run2Menu.Rect("own picture", r, TopLeft, TopLeft, new Vector2(wide * .34f, -10f), new Vector2(isCape ? 55f : 110f, 110f), TopLeft).gameObject.AddComponent<RawImage>();
		p.raycastTarget = false;
		p.texture = pic;
		p.color = pic != null ? Color.white : new Color(1f, 1f, 1f, .08f);
		if (isCape) p.uvRect = Run2Custom.Shown;
		float x = wide * .34f + 130f;
		Key(r, x, -30f, 300f, High - 60f, pic != null ? "Change picture" : "Upload your own", null, () => Run2Custom.Choose(isCape, () => { if (Run2Settings.Open) Page(0); }));
		if (pic == null) return;
		Key(r, x + 314f, -30f, 170f, High - 60f, "Use it", get, () => { set(!get()); Did(); });
		Key(r, x + 498f, -30f, 170f, High - 60f, "Remove", null, () => { Run2Custom.Remove(isCape); set(false); Did(); Page(0); });
	}

	void Profile()
	{
		Own("Your own picture", false, () => Run2Look.OwnFace, v => Run2Look.OwnFace = v);
		Pick("Podium dance", Enumerable.Range(1, Run2Emotes.Dances).Select(i => "" + i).ToArray(), 8, () => Run2Look.WinDance, v => Run2Look.WinDance = v);
		Tick("Hide other players' own capes and pictures", () => Run2Look.HideCustom, v => Run2Look.HideCustom = v);
		Note("Friends in a private room see your own picture. Everyone else sees the one you pick here.", 44f);
		var sheet = Resources.Load<Texture2D>("Run2/avatars");
		var some = new List<Texture2D>();
		for (int i = 0; i < 35; i++) some.Add(sheet);
		Tiles("avatar ", some, i => "Picture " + (i + 1), i => new Rect(i % 7 / 7f, 1f - (i / 7 + 1) / 5f, 1f / 7f, .2f), 150f, () => Run2Look.Avatar, v => Run2Look.Avatar = v);
	}

	void Choices(string what, string[] names, int now, int size, Action<int> set)
	{
		var head = Row("", Tall);
		float w = (wide - 20f - (names.Length - 1) * 8f) / names.Length;
		for (int i = 0; i < names.Length; i++)
		{
			int k = i;
			var b = Run2Menu.Round(what + i, head, TopLeft, TopLeft, new Vector2(10f + i * (w + 8f), -10f), new Vector2(w, Tall - 20f), TopLeft, now == i ? Color.white : Run2Menu.Grey);
			Run2Menu.Words(b, names[i], size, TextAnchor.MiddleCenter, now == i ? Run2Menu.Ink : Color.white);
			Run2Menu.Click(b.gameObject.AddComponent<Button>(), () => { set(k); Page(0); });
		}
	}

	void Gloves()
	{
		var some = new List<Texture2D>();
		for (int i = 0; i < Run2Arms.Gloves.Length; i++) some.Add(Resources.Load<Texture2D>("Run2/gloves/thumb" + i));
		Tiles("glove ", some, i => Run2Arms.Gloves[i], i => new Rect(0f, 0f, 1f, 1f), 230f, () => Run2Look.Glove, v => Run2Look.Glove = v, 5);
	}

	static int slot;

	void Knives()
	{
		Tick("Carry two weapons", () => Run2Look.Two, v => { Run2Look.Two = v; Run2Look.Swapped = false; slot = 0; Page(0); });
		if (Run2Look.Two) Choices("slot ", new[] { "FIRST WEAPON", "SECOND WEAPON" }, slot, 26, k => slot = k);
		bool second = Run2Look.Two && slot == 1;
		Choices("kind ", Kinds, kind, 26, k => kind = k);
		var some = Run2Knives.All.Where(k => kind == 0 || k.kind == kind - 1).OrderBy(k => k.kind).ThenBy(k => k.id).ToArray();
		const int Columns = 5;
		const float Pic = 176f, Name = 48f;
		float tile = (wide - (Columns - 1) * 14f) / Columns, high = Pic + Name;
		int lines = (some.Length + Columns - 1) / Columns;
		var area = Run2Menu.Rect("tiles", list, TopLeft, TopLeft, Vector2.zero, Vector2.zero, TopLeft);
		var size = area.gameObject.AddComponent<LayoutElement>();
		size.minHeight = size.preferredHeight = lines * (high + 14f);
		var sheet = Resources.Load<Texture2D>("Run2/knives/sheet");
		for (int i = 0; i < some.Length; i++)
		{
			var k = some[i];
			var b = Run2Menu.Box("knife " + k.id, area, TopLeft, TopLeft, new Vector2(i % Columns * (tile + 14f), -(i / Columns) * (high + 14f)), new Vector2(tile, high), TopLeft, Color.white);
			var inside = Run2Menu.Box("inside", b, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-8f, -8f), Mid, new Color(.13f, .13f, .13f, 1f));
			inside.GetComponent<Image>().raycastTarget = false;
			var pic = Run2Menu.Rect("picture", inside, TopLeft, Vector2.one, Vector2.zero, new Vector2(0f, Pic - 8f), Top).gameObject.AddComponent<RawImage>();
			pic.texture = sheet;
			pic.uvRect = Run2Knives.Picture(k.id);
			pic.raycastTarget = false;
			pic.color = sheet != null ? Color.white : Color.clear;
			var name = Run2Menu.Words(Run2Menu.Rect("name", inside, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, Name), new Vector2(.5f, 0f)), k.name, 24, TextAnchor.MiddleCenter, Color.white);
			var edge = b.GetComponent<Image>();
			Run2Menu.Click(b.gameObject.AddComponent<Button>(), () => { if (second) Run2Look.Second = k.id; else Run2Look.Knife = k.id; Run2Look.Swapped = second; Did(); });
			refresh.Add(() => { bool on = (second ? Run2Look.Second : Run2Look.Knife) == k.id; edge.color = on ? Color.white : new Color(.13f, .13f, .13f, 1f); name.fontStyle = on ? FontStyle.Bold : FontStyle.Normal; });
		}
	}

	static readonly string[] Effects = { "Leaves", "Feathers", "Hearts", "Stars", "Bubbles", "Lightning" };

	void Capes()
	{
		Own("Your own cape", true, () => Run2Look.OwnCape, v => Run2Look.OwnCape = v);
		Note("Friends in a private room see your own cape. Everyone else sees the one you pick here.", 44f);
		var some = new List<Texture2D> { null };
		for (int i = 1; i < 18; i++) some.Add(Resources.Load<Texture2D>("Run2/capes/" + i));
		Tiles("cape ", some, i => i == 0 ? "None" : "Cape " + i, i => new Rect(0f, 0f, 1f, 1f), 150f, () => Run2Look.Cape, v => Run2Look.Cape = v);
	}

	void Sparkles()
	{
		var some = new List<Texture2D> { null };
		foreach (var f in Run2Players.Pictures) some.Add(Resources.Load<Texture2D>("Run2/fx/" + f));
		Tiles("effect ", some, i => i == 0 ? "None" : Effects[i - 1], i => { float k = i == 0 ? 1f : 1f / Run2Players.Tiles[i - 1]; return new Rect(0f, 1f - k, k, k); }, 150f, () => Run2Look.Effect, v => Run2Look.Effect = v);
	}

	void Levels()
	{
		Note("Friends on Run\u00b2 see the level you pick. Everyone else sees your real one.", 44f);
		var r = Row("Run Pro level", Tall);
		var level = Run2Menu.Words(Run2Menu.Rect("level", r, TopLeft, TopLeft, new Vector2(wide * .2f, 0f), new Vector2(200f, Tall), TopLeft), "", 34, TextAnchor.MiddleCenter, Color.white);
		level.fontStyle = FontStyle.Bold;
		var ranks = Resources.FindObjectsOfTypeAll<runpro.SO.PlayerRanksSO>().FirstOrDefault();
		int real = ranks != null ? Mathf.Max(1, ranks.Level) : 1;
		refresh.Add(() => level.text = Run2Look.ProLevel > 0 ? "" + Run2Look.ProLevel : real + "  (real)");
		float x = wide * .2f + 210f;
		foreach (int step in new[] { -100, -10, -1, 1, 10, 100 })
		{
			int by = step;
			Key(r, x, -10f, 118f, Tall - 20f, by > 0 ? "+" + by : "" + by, null, () => SetLevel(Mathf.Clamp((Run2Look.ProLevel > 0 ? Run2Look.ProLevel : real) + by, 1, 999)));
			x += 126f;
		}
		Key(r, x, -10f, 118f, Tall - 20f, "Real", () => Run2Look.ProLevel == 0, () => SetLevel(0));

		string id = Run2Online.PublicId;
		var me1 = Row("Bhop Pro user ID", Tall);
		Run2Menu.Words(Run2Menu.Rect("id", me1, TopLeft, TopLeft, new Vector2(wide * .32f, 0f), new Vector2(wide * .5f, Tall), TopLeft), id != "" ? id : "You get one the first time you join a Bhop Pro room", 28, TextAnchor.MiddleLeft, id != "" ? Color.white : Run2Menu.Sub);
		if (id != "") Key(me1, wide - 170f, -10f, 150f, Tall - 20f, "Copy", null, () => { GUIUtility.systemCopyBuffer = id; Run2Settings.Say("User ID copied"); });

		Note("Bhop Pro rank", 44f);
		var sheet = Resources.Load<Texture2D>("Run2/ranks");
		var some = new List<Texture2D> { null };
		for (int i = 0; i < 19; i++) some.Add(sheet);
		Tiles("rank ", some, i => i == 0 ? "Real" : Run2Level.Name(i - 1), i => new Rect((i - 1) % 4 / 4f, 1f - ((i - 1) / 4 + 1) / 5f, .25f, .2f), 96f, () => Run2Look.BhopRank, v => Run2Look.BhopRank = v);
	}

	void SetLevel(int n)
	{
		Run2Look.ProLevel = n;
		levelChanged = true;
		var bar = FindObjectOfType<PlayerRank>();
		if (bar != null) bar.Run2Refresh();
		var menu = FindObjectOfType<CanvasMainMenu>();
		if (menu != null) menu.On_LoadPlayerInfo();
	}

	void Tiles(string what, List<Texture2D> pics, Func<int, string> title, Func<int, Rect> part, float pic, Func<int> get, Action<int> set, int Columns = 7)
	{
		const float Name = 40f;
		float tile = (wide - (Columns - 1) * 14f) / Columns, high = pic + Name;
		var area = Run2Menu.Rect("tiles", list, TopLeft, TopLeft, Vector2.zero, Vector2.zero, TopLeft);
		var size = area.gameObject.AddComponent<LayoutElement>();
		size.minHeight = size.preferredHeight = (pics.Count + Columns - 1) / Columns * (high + 14f);
		for (int i = 0; i < pics.Count; i++)
		{
			int k = i;
			var b = Run2Menu.Box(what + i, area, TopLeft, TopLeft, new Vector2(i % Columns * (tile + 14f), -(i / Columns) * (high + 14f)), new Vector2(tile, high), TopLeft, Color.white);
			var inside = Run2Menu.Box("inside", b, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-8f, -8f), Mid, new Color(.13f, .13f, .13f, 1f));
			inside.GetComponent<Image>().raycastTarget = false;
			if (pics[i] != null)
			{
				var r = part(i);
				float shape = pics[i].width * r.width / (pics[i].height * r.height), tall = pic - 24f;
				var p = Run2Menu.Rect("picture", inside, Top, Top, new Vector2(0f, -8f), new Vector2(Mathf.Min(tall * shape, tile - 24f), tall), Top).gameObject.AddComponent<RawImage>();
				p.texture = pics[i];
				p.uvRect = r;
				p.raycastTarget = false;
			}
			var name = Run2Menu.Words(Run2Menu.Rect("name", inside, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, Name), new Vector2(.5f, 0f)), title(i), title(i).Length > 16 ? 17 : 24, TextAnchor.MiddleCenter, Color.white);
			var edge = b.GetComponent<Image>();
			Run2Menu.Click(b.gameObject.AddComponent<Button>(), () => { set(k); Did(); });
			refresh.Add(() => { bool on = get() == k; edge.color = on ? Color.white : new Color(.13f, .13f, .13f, 1f); name.fontStyle = on ? FontStyle.Bold : FontStyle.Normal; });
		}
	}

	void Looks()
	{
		Pick("Language", new[] { "English", "\u0420\u0443\u0441\u0441\u043a\u0438\u0439" }, 2, () => Run2Words.On ? 1 : 0, v => Run2Words.Pick(v == 1));
		Tick("Show hands", () => Run2Look.ShowHands, v => Run2Look.ShowHands = v);
		Tick("Hands sway as you move", () => Run2Look.Sway, v => Run2Look.Sway = v);
		Tick("Inspect the knife now and then", () => Run2Look.Inspect, v => Run2Look.Inspect = v);
		Tick("Show legs", () => Run2Look.Legs, v => Run2Look.Legs = v);
		Tick("Show other Run\u00b2 players I use it", () => Run2Look.ShareRun2, v => { Run2Look.ShareRun2 = v; Run2Online.MarkChanged(); });
		Tick("Solo mode  (hide other players)", () => Run2Look.Solo, v => Run2Look.Solo = v);
		Tick("Show my replay ghost", () => Run2Look.RaceGhost, v => Run2Look.RaceGhost = v);
		Pick("Coloured names", new[] { "Off", "Solid", "Fade", "Rainbow" }, 4, () => Run2Look.Names, v => Run2Look.Names = v);
		Colours("Name colour", null, "Mixed", () => Run2Look.NameColour, v => Run2Look.NameColour = v);
		var skies = Run2World.SkyNames();
		if (skies.Length > 0) Pick("Sky", new[] { "Map's own" }.Concat(skies).ToArray(), 4, () => Mathf.Min(Run2Look.Sky, skies.Length - 1) + 1, v => Run2Look.Sky = v - 1);
	}

	void Display()
	{
		if (SceneManager.GetActiveScene().name == "GameScene") Key(Row("Freecam  (" + Run2Keys.Name(Run2Bind.Freecam) + ")", Tall), wide - 170f, -10f, 150f, Tall - 20f, "Start", null, Run2Spectate.StartFree);
		Tick("Third person  (" + Run2Keys.Name(Run2Bind.Third) + ")", () => Run2Look.Third, v => Run2Look.Third = v);
		Pick("Frame limit", new[] { "Screen", "60", "90", "120", "144", "165", "240", "Unlimited" }, 4, () => Run2Look.Fps, v => Run2Look.Fps = v);
		Pick("Field of view", new[] { "Normal", "90", "100", "110", "Bhop 60" }, 5, () => Run2Look.Fov, v => Run2Look.Fov = v);
		Tick("Bhop Pro camera on Run Pro maps  (direct mouse)", () => Run2Look.BhopCamera, v => Run2Look.BhopCamera = v);
		Tick("Bhop Pro movement on Run Pro maps", () => Run2Look.BhopOnPro, v => Run2Look.BhopOnPro = v);
		Tick("Run Pro movement on Bhop Pro maps", () => Run2Look.ProOnBhop, v => Run2Look.ProOnBhop = v);
		Note("Times with swapped movement are not saved or sent.", 44f);
		Tick("Smooth view on Run Pro maps", () => Run2Look.Smooth, v => Run2Look.Smooth = v);
		Tick("Auto jump and auto walk buttons  (Speedrun, Parkour, Deathrun, Surf)", () => Run2Look.AutoButtons, v => Run2Look.AutoButtons = v);
		Tick("Respawn instantly when you die", () => Run2Look.QuickRespawn, v => Run2Look.QuickRespawn = v);
		Tick("Show who died on Bhop Pro maps", () => Run2Look.Deaths, v => Run2Look.Deaths = v);
		Tick("Crosshair", () => Run2Look.Crosshair, v => Run2Look.Crosshair = v);
		Tick("Show FPS", () => Run2Look.FpsCounter, v => Run2Look.FpsCounter = v);
		Tick("Show ping", () => Run2Look.Ping, v => Run2Look.Ping = v);
		Tick("Show speed", () => Run2Settings.ShowSpeed, v => Run2Settings.ShowSpeed = v);
		Tick("Show keys", () => Run2Look.Keystrokes, v => Run2Look.Keystrokes = v);
	}

	void Keys()
	{
		Note("Click a key, then press the new one. Esc cancels. If another action has that key, the two swap.", 44f);
		for (int i = 0; i < Run2Keys.Labels.Length; i++)
		{
			int k = i;
			var b = Key(Row(Run2Keys.Labels[i], Tall), wide - 340f, -10f, 320f, Tall - 20f, "", () => Run2Keys.Waiting == k, () => Run2Keys.Wait(k));
			var words = b.GetComponentInChildren<Text>();
			refresh.Add(() => words.text = Run2Keys.Waiting == k ? "PRESS A KEY" : Run2Keys.Name((Run2Bind)k));
		}
		Key(Row("", Tall), 10f, -10f, 300f, Tall - 20f, "Reset all", null, Run2Keys.Reset);
	}

	void Music()
	{
		Slide("Volume", () => Run2Settings.Volume, v => Run2Settings.Volume = v);
		Tick("Bhop Pro maps play their own music", () => Run2Look.Music, v => { Run2Look.Music = v; Run2World.MusicChanged(); });
		var r = Row("Your own songs", Tall);
		Key(r, wide - 700f, -10f, 330f, Tall - 20f, "Open music folder", null, Run2Songs.OpenFolder);
		Key(r, wide - 360f, -10f, 340f, Tall - 20f, "Look for new songs", null, () => Run2Songs.Scan(Redraw));
		var songs = Run2Songs.Names;
		if (songs.Length == 0) { Note("Put MP3, OGG or WAV files in the folder and they join the radio playlist.", 60f); return; }
		foreach (var n in songs)
		{
			string song = n;
			var s = Row(song, Tall);
			Key(s, wide - 170f, -10f, 150f, Tall - 20f, "Play", () => Run2Songs.Playing == song, () => Run2Songs.Play(song));
		}
	}

	void Hud()
	{
		if (SceneManager.GetActiveScene().name != "GameScene") { Note("Open this inside a map to move things around.", 60f); return; }
		Note("Drag the lit boxes on the screen.", 44f);
		Pick("Part", Run2Hud.Names, 5, () => Run2Hud.Selected, v => Run2Hud.Selected = v);
		Pick("Size", new[] { "S", "M", "L", "XL", "XXL" }, 5, () => Run2Hud.Size, v => Run2Hud.Size = v);
		Colours("Colour", "Normal", null, () => Run2Hud.Colour, v => Run2Hud.Colour = v);
		Tick("Show it", () => !Run2Hud.Hidden, v => Run2Hud.Hidden = !v);
		var r = Row("", Tall);
		Key(r, 10f, -10f, 300f, Tall - 20f, "Reset this one", null, () => Run2Hud.Reset(Run2Hud.Selected));
		Key(r, 320f, -10f, 300f, Tall - 20f, "Reset all", null, () => { for (int i = 0; i < Run2Hud.Names.Length; i++) Run2Hud.Reset(i); });
	}

	int part = -1, keysShown;

	void Update()
	{
		if (keysShown != Run2Keys.Version) { keysShown = Run2Keys.Version; Did(); }
		if (tab != HudTab || part == Run2Hud.Selected) return;
		part = Run2Hud.Selected;
		Did();
	}
}
