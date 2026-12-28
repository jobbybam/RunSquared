using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Movable on-screen parts: timer, FPS, speed, keys, ping.
[DefaultExecutionOrder(200)]
public class Run2Hud : MonoBehaviour
{
	class Part
	{
		public string path, key;
		public Vector2 home; // where it sits by default, as a part of the screen (drawn parts only)
		public Vector2 at = -Vector2.one;
		public Vector2 wide = new Vector2(150f, 44f); // drawn parts only
		public int size = 1, colour;
		public bool hidden;
		public RectTransform[] rects;
		public Vector2[] wasAt;
		public Vector3[] wasScale;
		public Text[] texts;
		public Color[] wasColour;
	}

	public static readonly string[] Names = { "Timer", "FPS", "Speed", "Keys", "Ping" };
	public static readonly float[] Sizes = { .7f, 1f, 1.35f, 1.8f, 2.4f };

	public static bool Editing;
	public static int Selected;

	static readonly Part[] parts =
	{
		new Part { key = "1", path = "Bhop screen/timer" },
		new Part { key = "2", home = new Vector2(.05f, .965f) },
		new Part { key = "3", path = "Bhop screen/speed" },
		new Part { key = "4", home = new Vector2(.09f, .8f), wide = new Vector2(134f, 134f) },
		new Part { key = "5", home = new Vector2(.05f, .925f) }
	};

	static bool dirty;
	static Vector2Int screen;

	int drag = -1, frames, fps;
	Vector2 grab;
	float fpsTime, wait;
	SettingsCanvas pause;
	ScoreBoardCanvas board;

	public static int Size { get { return parts[Selected].size; } set { if (parts[Selected].size != value) { parts[Selected].size = value; Changed(); } } }

	public static int Colour { get { return parts[Selected].colour; } set { if (parts[Selected].colour != value) { parts[Selected].colour = value; Changed(); } } }

	public static bool Hidden { get { return parts[Selected].hidden; } set { if (parts[Selected].hidden != value) { parts[Selected].hidden = value; Changed(); } } }

	static void Changed() { dirty = true; Save(Selected); }

	public static void Reset(int i)
	{
		parts[i].at = -Vector2.one;
		parts[i].size = 1;
		parts[i].colour = 0;
		parts[i].hidden = false;
		dirty = true;
		Save(i);
	}

	static void Save(int i)
	{
		var p = parts[i];
		string k = "run2_hud" + p.key;
		PlayerPrefs.SetFloat(k + "x", p.at.x);
		PlayerPrefs.SetFloat(k + "y", p.at.y);
		PlayerPrefs.SetInt(k + "s", p.size);
		PlayerPrefs.SetInt(k + "c", p.colour);
		PlayerPrefs.SetInt(k + "h", p.hidden ? 1 : 0);
	}

	void Awake()
	{
		Editing = false;
		for (int i = 0; i < parts.Length; i++)
		{
			var p = parts[i];
			string k = "run2_hud" + p.key;
			p.at = new Vector2(PlayerPrefs.GetFloat(k + "x", -1f), PlayerPrefs.GetFloat(k + "y", -1f));
			p.size = Mathf.Clamp(PlayerPrefs.GetInt(k + "s", 1), 0, Sizes.Length - 1);
			p.colour = Mathf.Clamp(PlayerPrefs.GetInt(k + "c", 0), 0, 8);
			p.hidden = PlayerPrefs.GetInt(k + "h", 0) == 1;
			p.rects = null;
		}
	}

	static bool Bind(Part p)
	{
		if (p.rects != null && p.rects[0] != null) return true;
		p.rects = null;
		var go = GameObject.Find(p.path);
		if (go == null) return false;
		var found = new[] { (RectTransform)go.transform };
		p.rects = found;
		p.wasAt = System.Array.ConvertAll(found, r => r.anchoredPosition);
		p.wasScale = System.Array.ConvertAll(found, r => r.localScale);
		var texts = new System.Collections.Generic.List<Text>();
		foreach (var r in found) texts.AddRange(r.GetComponentsInChildren<Text>(true));
		p.texts = texts.ToArray();
		p.wasColour = System.Array.ConvertAll(p.texts, t => t.color);
		dirty = true;
		return true;
	}

	static Rect ScreenRect(RectTransform r) // top-left origin, pixels
	{
		var c = new Vector3[4];
		r.GetWorldCorners(c);
		var canvas = r.GetComponentInParent<Canvas>().rootCanvas;
		var cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
		Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, c[0]), b = RectTransformUtility.WorldToScreenPoint(cam, c[2]);
		return Rect.MinMaxRect(a.x, Screen.height - b.y, b.x, Screen.height - a.y);
	}

	static void Apply(Part p)
	{
		for (int i = 0; i < p.rects.Length; i++)
		{
			p.rects[i].anchoredPosition = p.wasAt[i];
			p.rects[i].localScale = p.wasScale[i];
		}
		if (p.at.x >= 0f)
		{
			Vector2 move = new Vector2(p.at.x * Screen.width, p.at.y * Screen.height) - ScreenRect(p.rects[0]).center;
			foreach (var r in p.rects)
			{
				float k = r.GetComponentInParent<Canvas>().rootCanvas.scaleFactor;
				r.anchoredPosition += new Vector2(move.x, -move.y) / Mathf.Max(.01f, k);
			}
		}
		float size = p.hidden ? 0f : Sizes[p.size];
		for (int i = 0; i < p.rects.Length; i++) p.rects[i].localScale = p.wasScale[i] * size;
		for (int i = 0; i < p.texts.Length; i++) p.texts[i].color = p.colour == 0 ? p.wasColour[i] : (Color)Run2Players.Palette[p.colour - 1];
	}

	void Update()
	{
		frames++;
		fpsTime += Time.unscaledDeltaTime;
		if (fpsTime >= .5f)
		{
			fps = Mathf.RoundToInt(frames / fpsTime);
			frames = 0;
			fpsTime = 0f;
		}
	}

	void LateUpdate()
	{
		if (SceneManager.GetActiveScene().name != "GameScene") return;
		var now = new Vector2Int(Screen.width, Screen.height);
		if (now != screen) { screen = now; dirty = true; }
		if ((wait -= Time.unscaledDeltaTime) <= 0f)
		{
			wait = .5f;
			foreach (var p in parts) if (p.path != null) Bind(p);
			if (pause == null) pause = FindObjectOfType<SettingsCanvas>(true);
			if (board == null) board = FindObjectOfType<ScoreBoardCanvas>(true);
		}
		if (!dirty) return;
		dirty = false;
		foreach (var p in parts) if (p.path != null && p.rects != null && p.rects[0] != null) Apply(p);
	}

	static Rect Drawn(Part p, float k)
	{
		Vector2 c = p.at.x >= 0f ? p.at : p.home;
		var size = p.wide * Sizes[p.size] * k;
		return new Rect(c.x * Screen.width - size.x / 2f, c.y * Screen.height - size.y / 2f, size.x, size.y);
	}

	void OnGUI()
	{
		if (SceneManager.GetActiveScene().name != "GameScene") return;
		GUI.depth = 10; // behind the panel
		float k = Mathf.Max(1f, Screen.height / 720f);
		bool editing = Editing && Run2Settings.Open;
		if (Run2Spectate.On || !editing && (Run2Loading.On || Run2Settings.Open || pause != null && pause.isActiveAndEnabled || board != null && board.isActiveAndEnabled || Run2Board.On)) return; // not on top of menus
		if (!parts[1].hidden && (Run2Look.FpsCounter || editing)) Text(parts[1], k, fps + " FPS", Color.white, 16);
		if (!parts[4].hidden && (Run2Look.Ping || editing)) Text(parts[4], k, Run2Ping.Words, Color.white, 16);
		if (!parts[3].hidden && (Run2Look.Keystrokes || editing) && Event.current.type == EventType.Repaint) Keys(parts[3], k);
		if (!editing) { drag = -1; return; }

		var e = Event.current;
		for (int i = 0; i < parts.Length; i++)
		{
			var p = parts[i];
			if (p.path != null && (p.rects == null || p.rects[0] == null)) continue;
			Rect r = p.path == null ? Drawn(p, k) : ScreenRect(p.rects[0]);
			if (p.hidden) continue;
			var was = GUI.color;
			GUI.color = new Color(1f, 1f, 1f, i == Selected ? .3f : .12f);
			GUI.DrawTexture(r, Texture2D.whiteTexture);
			GUI.color = was;
			if (e.type == EventType.MouseDown && r.Contains(e.mousePosition) && !Run2Settings.Covers(e.mousePosition))
			{
				Selected = drag = i;
				grab = r.center - e.mousePosition;
				e.Use();
			}
		}
		if (drag < 0) return;
		if (e.type == EventType.MouseDrag)
		{
			Vector2 c = e.mousePosition + grab;
			parts[drag].at = new Vector2(Mathf.Clamp(c.x / Screen.width, .02f, .98f), Mathf.Clamp(c.y / Screen.height, .02f, .98f));
			dirty = true;
			e.Use();
		}
		else if (e.rawType == EventType.MouseUp) { Save(drag); drag = -1; }
	}

	GUIStyle keyStyle;

	void Keys(Part p, float k)
	{
		var r = Drawn(p, k);
		float u = r.width / 134f;
		if (keyStyle == null) keyStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Overflow, padding = new RectOffset() };
		var lit = p.colour == 0 ? Color.white : (Color)Run2Players.Palette[p.colour - 1];
		bool live = !Run2Settings.Typing && !Run2Settings.Open;
		OneKey(new Rect(r.x + 46f * u, r.y, 42f * u, 42f * u), "W", live && Input.GetKey(KeyCode.W), lit, u);
		OneKey(new Rect(r.x, r.y + 46f * u, 42f * u, 42f * u), "A", live && Input.GetKey(KeyCode.A), lit, u);
		OneKey(new Rect(r.x + 46f * u, r.y + 46f * u, 42f * u, 42f * u), "S", live && Input.GetKey(KeyCode.S), lit, u);
		OneKey(new Rect(r.x + 92f * u, r.y + 46f * u, 42f * u, 42f * u), "D", live && Input.GetKey(KeyCode.D), lit, u);
		OneKey(new Rect(r.x, r.y + 92f * u, 134f * u, 42f * u), "SPACE", live && Input.GetKey(KeyCode.Space), lit, u);
	}

	void OneKey(Rect r, string name, bool down, Color lit, float u)
	{
		GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, down ? lit : new Color(.05f, .05f, .05f, .62f), 0f, 7f * u);
		keyStyle.fontSize = Mathf.RoundToInt((name.Length > 1 ? 14f : 20f) * u);
		keyStyle.normal.textColor = down ? (Color)Run2Menu.Ink : lit;
		GUI.Label(r, name, keyStyle);
	}

	static void Text(Part p, float k, string s, Color own, int size)
	{
		var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = Mathf.RoundToInt(size * k * Sizes[p.size]), wordWrap = false, clipping = TextClipping.Overflow };
		Run2Settings.Shadowed(Drawn(p, k), s, style, p.colour == 0 ? own : (Color)Run2Players.Palette[p.colour - 1]);
	}
}
