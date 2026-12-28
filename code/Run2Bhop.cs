using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class Run2BhopHud : MonoBehaviour
{
	const float U = 1.645f, MapReach = 34f;
	static readonly Color Dark = new Color(.07f, .07f, .07f, .78f);
	static readonly Vector2 TopLeft = new Vector2(0f, 1f), Top = new Vector2(.5f, 1f), Mid = new Vector2(.5f, .5f);

	class Line { public string text; public float until; }

	static Run2BhopHud me;

	class Win { public string nick, time; public float at; }

	const int WinsShown = 3;
	static readonly List<Win> wins = new List<Win>();
	static string winsRoom = "";

	public static void Won(string text, float seconds = 0f)
	{
		if (me == null) return;
		text = Run2Online.Clean(text ?? "", 70).Trim();
		int cut = text.LastIndexOf(" [");
		string nick = cut > 0 && text.EndsWith("]") ? text.Substring(0, cut) : text;
		string time = cut > 0 && text.EndsWith("]") ? text.Substring(cut + 2, text.Length - cut - 3) : seconds > 0f ? Run2Maps.Clock(Mathf.RoundToInt(seconds * 1000f)) : "";
		if (nick == "") return;
		var same = wins.FirstOrDefault(w => Time.unscaledTime - w.at < 3f && w.nick.StartsWith(nick.Substring(0, Mathf.Min(15, nick.Length))));
		if (same != null) { if (same.time == "") same.time = time; me.slow = 0f; return; }
		wins.Insert(0, new Win { nick = nick, time = time, at = Time.unscaledTime });
		if (wins.Count > WinsShown) wins.RemoveAt(WinsShown);
		me.slow = 0f;
	}

	TimeManager watch;
	CharacterController body;
	runpro.SO.InviteUiSO invite;
	readonly List<Line> lines = new List<Line>();
	readonly List<Image> marks = new List<Image>();
	Canvas canvas;
	Text time, speed, code, leader, talk;
	GameObject speedBox, crown;
	RectTransform tiles, map;
	RenderTexture picture;
	Camera eye;
	FirstPersonController fpc;
	NetworkPlayerMp[] others = new NetworkPlayerMp[0];
	string shownTiles;
	float slow, nextPicture;

	public static void Make(Canvas[] canvases)
	{
		var hide = new HashSet<string> { "timer", "ChatPanel", "leftButtonPanel", "btnInvite", "expBarCenter", "panelLevelBox", "PanelNewLevel", "NewLevelAnimation", "PanelNowPlaying", "TimeText", "speedBox", "playerNick" };
		foreach (var c in canvases)
		{
			if (c.name != "CanvasMain" && c.name != "CanvasMain Dynamic") continue;
			foreach (Transform t in c.transform)
			{
				if (!hide.Contains(t.name)) continue;
				var g = t.GetComponent<CanvasGroup>() ?? null;
				if (g == null) g = t.gameObject.AddComponent<CanvasGroup>();
				g.alpha = 0f;
				g.interactable = g.blocksRaycasts = false;
			}
		}
		var root = Run2Menu.NewCanvas("Bhop screen", 3);
		string here = Run2Room.In ? Run2Room.Code : "";
		if (here == "" || here != winsRoom) wins.Clear();
		winsRoom = here;
		var h = root.gameObject.AddComponent<Run2BhopHud>();
		root.gameObject.AddComponent<Run2Board>();
		var king = canvases.SelectMany(c => c.GetComponentsInChildren<Image>(true)).FirstOrDefault(i => i.name == "imgKing");
		h.Build(root, king != null ? king.sprite : null);
	}

	public static bool Visible { get { return me != null && me.canvas != null && me.canvas.enabled; } }

	public static void Say(string type, string text, string nick)
	{
		if (me == null) return;
		string s = type == "msg" ? "<b>" + nick + ":</b> " + text
			: type == "notification" ? "<color=#B8B8B8>" + text + "</color>"
			: type == "king" ? "<b>New leader:</b> " + text : "<color=#B8B8B8>" + text + "</color>";
		me.lines.Add(new Line { text = s, until = Time.unscaledTime + 9f });
		if (me.lines.Count > (Run2Look.AutoButtons ? 4 : 6)) me.lines.RemoveAt(0);
	}

	static Sprite circle, arrow;

	public static Sprite Circle { get { return circle != null ? circle : circle = Draw((x, y) => (.98f - Mathf.Sqrt(x * x + y * y)) * 64f); } }

	static Sprite Arrow { get { return arrow != null ? arrow : arrow = Draw((x, y) => Mathf.Min(y + .8f, (.9f - y) * .45f - Mathf.Abs(x)) * 50f); } }

	public static Sprite Draw(System.Func<float, float, float> inside)
	{
		const int N = 128;
		var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
		var p = new Color[N * N];
		for (int i = 0; i < p.Length; i++) p[i] = new Color(1f, 1f, 1f, Mathf.Clamp01(inside((i % N + .5f) / N * 2f - 1f, (i / N + .5f) / N * 2f - 1f)));
		t.SetPixels(p);
		t.Apply();
		return Sprite.Create(t, new Rect(0f, 0f, N, N), Mid);
	}

	static RectTransform Disc(string name, Transform on, Vector2 anchor, Vector2 at, float size, Color c)
	{
		var r = Run2Menu.Box(name, on, anchor, anchor, at, new Vector2(size, size), Mid, c);
		r.GetComponent<Image>().sprite = Circle;
		return r;
	}

	static void People(Transform on, Vector2 at, float k)
	{
		var r = Run2Menu.Rect("people", on, Mid, Mid, at, Vector2.one, Mid);
		foreach (float x in new[] { 12f, -7f })
		{
			float s = x < 0f ? k : k * .8f;
			Disc("head", r, Mid, new Vector2(x * k, 9f * s), 17f * s, Color.white).GetComponent<Image>().raycastTarget = false;
			var body = Run2Menu.Round("body", r, Mid, Mid, new Vector2(x * k, -9f * s), new Vector2(28f * s, 15f * s), Mid, Color.white).GetComponent<Image>();
			body.pixelsPerUnitMultiplier = 5f;
			body.raycastTarget = false;
		}
	}

	RectTransform RoundButton(string name, Transform on, float x, float y, string key, System.Action click)
	{
		var b = Disc(name, on, TopLeft, new Vector2(x * U, -y * U), 60f * U, Dark);
		Run2Menu.Click(b.gameObject.AddComponent<Button>(), click);
		var k = Disc("key", b, new Vector2(1f, 0f), new Vector2(-12f, 12f), 36f, new Color(.03f, .03f, .03f, .95f));
		k.GetComponent<Image>().raycastTarget = false;
		Run2Menu.Words(k, key, key.Length > 1 ? 17 : 23, TextAnchor.MiddleCenter, Color.white);
		return b;
	}

	static void Icon(Transform on, string file, float size)
	{
		var t = Resources.FindObjectsOfTypeAll<Sprite>().FirstOrDefault(s => s.name == file);
		if (t == null) { Run2Menu.Words(on, file == "chaticon" ? "..." : "=", 40, TextAnchor.MiddleCenter, Color.white); return; }
		var i = Run2Menu.Box("icon", on, Mid, Mid, new Vector2(0f, 3f), new Vector2(size, size), Mid, Color.white).GetComponent<Image>();
		i.sprite = t;
		i.preserveAspect = true;
		i.raycastTarget = false;
	}

	void Build(Transform root, Sprite king)
	{
		me = this;
		canvas = GetComponent<Canvas>();
		var help = FindObjectOfType<GameUIHelpers>(true);

		Icon(RoundButton("gear", root, 59f, 48f, "Esc", () => { if (help != null) help.Run2Pause(); }), "settingsicon", 46f);

		var ring = Disc("minimap", root, TopLeft, new Vector2(189f * U, -115f * U), 196f * U, new Color(.05f, .05f, .05f, .95f));
		ring.gameObject.AddComponent<Mask>();
		ring.GetComponent<Image>().raycastTarget = false;
		picture = new RenderTexture(320, 320, 24) { antiAliasing = 2 };
		var raw = Run2Menu.Rect("picture", ring, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Mid).gameObject.AddComponent<RawImage>();
		raw.texture = picture;
		raw.raycastTarget = false;
		map = ring;
		Mark(Color.white);
		var shader = Shader.Find("Run2/Minimap");
		if (shader != null)
		{
			eye = new GameObject("Run2 minimap eye").AddComponent<Camera>();
			eye.enabled = false;
			eye.orthographic = true;
			eye.orthographicSize = MapReach;
			eye.nearClipPlane = .1f;
			eye.farClipPlane = 300f;
			eye.clearFlags = CameraClearFlags.SolidColor;
			eye.backgroundColor = new Color(.05f, .05f, .05f);
			eye.cullingMask = ~(1 << 5 | 1 << 2);
			eye.allowHDR = eye.allowMSAA = false;
			eye.useOcclusionCulling = false;
			eye.targetTexture = picture;
			eye.SetReplacementShader(shader, "");
		}

		People(RoundButton("spectate", root, 326f, 134f, Run2Keys.Name(Run2Bind.Spectate), () => Run2Spectate.Toggle()), new Vector2(0f, 4f), 1.25f);
		if (Run2Maps.Active) Icon(RoundButton("chat", root, 298f, 196f, Run2Keys.Name(Run2Bind.Chat), () => { if (help != null) help.Run2OpenChat(); }), "chaticon", 48f);

		deaths = Run2Menu.Words(Run2Menu.Rect("deaths", root, Vector2.one, Vector2.one, new Vector2(-35f * U, -82f * U - 136f), new Vector2(700f, 260f), Vector2.one), "", 34, TextAnchor.UpperRight, Color.white);
		deaths.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2f, -2f);
		autoJump = AutoButton(root, "AUTO JUMP  <size=20>" + Run2Keys.Name(Run2Bind.AutoJump) + "</size>", -30f, Run2Auto.PressJump);
		autoWalk = AutoButton(root, "AUTO WALK  <size=20>" + Run2Keys.Name(Run2Bind.AutoWalk) + "</size>", -100f, Run2Auto.PressWalk);

		talk = Run2Menu.Words(Run2Menu.Rect("talk", root, TopLeft, TopLeft, new Vector2(21f * U, -228f * U), new Vector2(760f, 300f), TopLeft), "", 38, TextAnchor.UpperLeft, Color.white);
		talk.horizontalOverflow = HorizontalWrapMode.Wrap;
		talk.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2f, -2f);

		tiles = Run2Menu.Rect("tiles", root, Top, Top, Vector2.zero, Vector2.zero, Top);
		var clock = Run2Menu.Box("timer", root, Top, Top, new Vector2(0f, -62f * U), new Vector2(138f * U, 25f * U), Top, new Color(.07f, .07f, .07f, .72f));
		time = Run2Menu.Words(clock, "00:00.00", 36, TextAnchor.MiddleCenter, Color.white);
		time.fontStyle = FontStyle.Bold;
		var sb = Run2Menu.Box("speed", root, Top, Top, new Vector2(0f, -88f * U), new Vector2(86f * U, 36f * U), Top, new Color(.07f, .07f, .07f, .82f));
		speedBox = sb.gameObject;
		speed = Run2Menu.Words(sb, "0", 40, TextAnchor.MiddleCenter, Color.white);
		speed.fontStyle = FontStyle.Bold;

		var pill = Run2Menu.Round("room", root, Vector2.one, Vector2.one, new Vector2(-35f * U, -19f * U), new Vector2(243f * U, 49f * U), Vector2.one, Dark);
		code = Run2Menu.Words(Run2Menu.Rect("words", pill, Vector2.zero, Vector2.one, new Vector2(24f, 0f), Vector2.zero, Mid), "", 32, TextAnchor.MiddleCenter, Color.white);
		People(pill, new Vector2(-160f, 2f), .95f);

		var lead = Run2Menu.Rect("leader", root, Vector2.one, Vector2.one, new Vector2(-82f * U, -82f * U), new Vector2(900f, 180f), Vector2.one);
		leader = Run2Menu.Words(lead, "", 38, TextAnchor.UpperRight, Color.white);
		leader.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2f, -2f);
		var cr = Run2Menu.Box("crown", root, Vector2.one, Vector2.one, new Vector2(-35f * U, -82f * U), new Vector2(62f, 56f), Vector2.one, king != null ? Color.white : Color.clear);
		cr.GetComponent<Image>().sprite = king;
		cr.GetComponent<Image>().preserveAspect = true;
		cr.GetComponent<Image>().raycastTarget = false;
		crown = cr.gameObject;
		var top1 = Run2Menu.Round("watch top", root, Vector2.one, Vector2.one, new Vector2(-35f * U, -82f * U - 66f), new Vector2(250f, 54f), Vector2.one, Dark);
		Run2Menu.Words(top1, "WATCH #1  <size=20>" + Run2Keys.Name(Run2Bind.WatchTop) + "</size>", 26, TextAnchor.MiddleCenter, Color.white);
		Run2Menu.Click(top1.gameObject.AddComponent<Button>(), Run2Spectate.WatchTop);
		topButton = top1.gameObject;
		topButton.SetActive(false);
		if (!Run2Maps.Active)
		{
			runProBoard = FindObjectOfType<ScoreBoardCanvas>(true);
			var over = Run2Menu.NewCanvas("Run2 spectate button", 60);
			overBoard = over.gameObject;
			var b = Run2Menu.Round("spectate", over, Vector2.one, Vector2.one, new Vector2(-68f, -222f), new Vector2(360f, 90f), Vector2.one, Run2Menu.Grey);
			Run2Menu.Words(b, "SPECTATE  <size=24>" + Run2Keys.Name(Run2Bind.Spectate) + "</size>", 34, TextAnchor.MiddleCenter, Color.white);
			Run2Menu.Click(b.gameObject.AddComponent<Button>(), Run2Spectate.Toggle);
			overBoard.SetActive(false);
		}
		Run2Spectate.RunProTop = null;
		watch = FindObjectOfType<TimeManager>(true);
		invite = Resources.FindObjectsOfTypeAll<runpro.SO.InviteUiSO>().FirstOrDefault();
		Slow();
	}

	readonly List<Line> fallen = new List<Line>();
	Text deaths;

	public static void Died(string nick)
	{
		if (me == null) return;
		me.fallen.Add(new Line { text = nick + " died", until = Time.unscaledTime + 3f });
		if (me.fallen.Count > 5) me.fallen.RemoveAt(0);
	}

	Image autoJump, autoWalk;

	static Image AutoButton(Transform root, string words, float y, System.Action click)
	{
		var b = Run2Menu.Round("auto", root, new Vector2(0f, .5f), new Vector2(0f, .5f), new Vector2(21f * U, y), new Vector2(270f, 60f), new Vector2(0f, .5f), Dark);
		Run2Menu.Words(b, words, 28, TextAnchor.MiddleCenter, Color.white);
		Run2Menu.Click(b.gameObject.AddComponent<Button>(), click);
		return b.GetComponent<Image>();
	}

	static void Lit(Image b, bool there, bool on)
	{
		if (b.gameObject.activeSelf != there) b.gameObject.SetActive(there);
		b.color = on ? Color.white : Dark;
		b.GetComponentInChildren<Text>().color = on ? Run2Menu.Ink : Color.white;
	}

	void OnDestroy()
	{
		if (me == this) me = null;
		if (overBoard != null) Destroy(overBoard);
		if (eye != null) Destroy(eye.gameObject);
		if (picture != null) { picture.Release(); Destroy(picture); }
	}

	Image Mark(Color c)
	{
		var i = Run2Menu.Box("mark", map, Mid, Mid, Vector2.zero, new Vector2(30f, 34f), Mid, c).GetComponent<Image>();
		i.sprite = Arrow;
		i.raycastTarget = false;
		marks.Add(i);
		return i;
	}

	void Slow()
	{
		if (fpc == null) fpc = FindObjectOfType<FirstPersonController>();
		others = FindObjectsOfType<NetworkPlayerMp>();
		if (body == null && fpc != null) body = fpc.GetComponent<CharacterController>();
		bool bhop = Run2Maps.Active;
		int number;
		string id = Run2Room.In ? Run2Room.Code : bhop ? Run2Online.RoomId : invite != null && int.TryParse(invite.roomcode, out number) ? invite.roomcode : "";
		code.text = !string.IsNullOrEmpty(id) ? (id.Length > 5 ? "ROOM: " : "ROOM CODE: ") + id : Run2Fight.On ? "FIGHT" : !bhop || Run2Online.Joined ? "ONLINE" : Run2Online.Wanted ? "CONNECTING..." : "OFFLINE";
		leader.text = Run2Fight.On ? Run2Fight.Leader : !bhop ? ""  : string.Join("\n", wins.Select(w => w.nick + (w.time != "" ? " [" + w.time + "]" : "")).ToArray());
		float below = Mathf.Max(1, Run2Fight.On || !bhop ? 1 : wins.Count) * 46f + 20f;
		((RectTransform)topButton.transform).anchoredPosition = new Vector2(-35f * U, -82f * U - below);
		((RectTransform)deaths.transform.parent).anchoredPosition = new Vector2(-35f * U, -82f * U - below - 70f);
		crown.SetActive(leader.text != "");
		topButton.SetActive(Run2Spectate.TopReady);

		var names = (bhop ? Run2Online.Faces : RunProFaces()).Take(7).ToArray();
		string all = string.Join("\n", names.Select(p => p.Value + p.Key).ToArray()) + Run2Custom.Version + Run2Room.PicVersion + Run2Look.OwnFace + Run2Look.HideCustom;
		if (all == shownTiles) return;
		shownTiles = all;
		foreach (Transform t in tiles) Destroy(t.gameObject);
		for (int i = 0; i < names.Length; i++)
		{
			string n = names[i].Key;
			var face = Run2Custom.FaceOf(n, names[i].Value, i == 0);
			float grey = .22f + (n.Sum(ch => ch) & 3) * .07f;
			var box = Run2Menu.Box("tile", tiles, Top, Top, new Vector2((i - (names.Length - 1) / 2f) * 62f * U, 0f), new Vector2(61f * U, 61f * U), Top, face != null ? Color.white : new Color(grey, grey, grey));
			box.GetComponent<Image>().raycastTarget = false;
			box.GetComponent<Image>().sprite = face;
			if (face == null) Run2Menu.Words(box, new string(n.Where(char.IsLetterOrDigit).Take(2).ToArray()).ToUpperInvariant(), 46, TextAnchor.MiddleCenter, Color.white).fontStyle = FontStyle.Bold;
		}
	}

	IEnumerable<KeyValuePair<string, int>> RunProFaces()
	{
		if (net == null) net = FindObjectOfType<GameNetwork>();
		string mine = net != null ? net.Run2Nick : "";
		return new[] { mine }.Concat(others.Select(o => o.nick)).Where(n => !string.IsNullOrEmpty(n)).Select(n => new KeyValuePair<string, int>(n, -1));
	}

	GameNetwork net;
	ScoreBoardCanvas runProBoard;
	GameObject topButton;
	GameObject overBoard;

	void LateUpdate()
	{
		if (overBoard != null) overBoard.SetActive(runProBoard != null && runProBoard.gameObject.activeInHierarchy && !Run2Spectate.On && !Run2Settings.Open);
		canvas.enabled = !Run2Spectate.On && !Run2Race.Busy;
		if (!canvas.enabled) return;
		Lit(autoJump, Run2Look.AutoButtons && Run2Auto.CanJump, Run2Auto.Jump);
		Lit(autoWalk, Run2Look.AutoButtons && Run2Auto.CanWalk, Run2Auto.Walk);
		if ((slow -= Time.unscaledDeltaTime) <= 0f) { slow = .5f; Slow(); }
		int ms = Run2Race.On ? Run2Race.Ms : Run2Maps.Active || watch == null ? Run2Maps.RunMs : (int)watch.Diff.TotalMilliseconds;
		time.text = Run2Fight.On ? Run2Fight.Score : (ms / 60000).ToString("00") + ":" + (ms / 1000 % 60).ToString("00") + "." + (ms / 10 % 100).ToString("00");
		if (speedBox.activeSelf != Run2Settings.ShowSpeed) speedBox.SetActive(Run2Settings.ShowSpeed);
		float now = BhopMotor.Speed;
		if (!BhopMotor.Active) now = body != null && fpc.enabled ? new Vector2(body.velocity.x, body.velocity.z).magnitude : 0f;
		speed.text = Mathf.RoundToInt(now * BhopMotor.ShownSpeed).ToString();
		if (lines.Count > 0 || talk.text != "")
		{
			lines.RemoveAll(l => l.until < Time.unscaledTime);
			talk.text = string.Join("\n", lines.Select(l => l.text).ToArray());
		}
		if (fallen.Count > 0 || deaths.text != "")
		{
			fallen.RemoveAll(l => l.until < Time.unscaledTime);
			deaths.text = string.Join("\n", fallen.Select(l => l.text).ToArray());
		}
		if (fpc != null) Map();
	}

	void Map()
	{
		var p = fpc.transform.position;
		float yaw = fpc.transform.eulerAngles.y, r = map.sizeDelta.x / 2f;
		if (eye != null && Time.unscaledTime >= nextPicture)
		{
			nextPicture = Time.unscaledTime + .04f;
			eye.transform.SetPositionAndRotation(p + Vector3.up * 12f, Quaternion.Euler(90f, yaw, 0f));
			eye.Render();
		}
		int n = 1;
		foreach (var o in others)
		{
			if (Run2Look.Solo || Run2Fight.On || o == null || !o.isActiveAndEnabled) continue;
			var m = n < marks.Count ? marks[n] : Mark(new Color(.12f, .12f, .12f));
			n++;
			var d = Quaternion.Euler(0f, -yaw, 0f) * (o.transform.position - p);
			m.rectTransform.anchoredPosition = Vector2.ClampMagnitude(new Vector2(d.x, d.z) * r / MapReach, r - 14f);
			m.rectTransform.localEulerAngles = new Vector3(0f, 0f, yaw - o.transform.eulerAngles.y);
			m.enabled = true;
		}
		for (; n < marks.Count; n++) marks[n].enabled = false;
		marks[0].transform.SetAsLastSibling();
	}
}

public static class Run2Hold
{
	public static void On()
	{
		var game = Object.FindObjectOfType<GameScene>();
		var fpc = Object.FindObjectOfType<FirstPersonController>(true);
		if (game == null || fpc == null) return;
		game.SpawnChar();
		fpc.enabled = false;
		var input = Object.FindObjectOfType<InputManager>(true);
		if (input != null)
		{
			input.GetComponent<InputData>().ResetInput();
			input.gameObject.SetActive(false);
		}
		Cursor.lockState = CursorLockMode.None;
		Cursor.visible = true;
	}

	public static void Off()
	{
		var game = Object.FindObjectOfType<GameScene>();
		var fpc = Object.FindObjectOfType<FirstPersonController>(true);
		if (game == null || fpc == null) return;
		fpc.enabled = true;
		game.SpawnChar();
		Cursor.lockState = CursorLockMode.Locked;
		Cursor.visible = false;
	}
}

public class Run2Board : MonoBehaviour
{
	static readonly Vector2 Mid = new Vector2(.5f, .5f), Top = new Vector2(.5f, 1f);
	static Run2Board me;

	bool wanted, open, died;
	float shownAt;
	int ms, best, offFrame = -9, shownVersion;
	bool record;
	Transform root;

	public static bool On { get { return me != null && (me.open || me.wanted || Time.frameCount <= me.offFrame + 1); } }

	void Awake() { me = this; }

	void OnDestroy()
	{
		if (me == this) me = null;
		if (root != null) Destroy(root.gameObject);
	}

	public static void Finished(int time, int bestBefore)
	{
		if (me == null) return;
		string key = "run2_times_" + Run2Maps.Current;
		var mine = Times(key);
		mine.Add(time);
		PlayerPrefs.SetString(key, string.Join(",", mine.OrderBy(t => t).Take(10).Select(t => t.ToString()).ToArray()));
		PlayerPrefs.Save();
		me.ms = time;
		me.record = bestBefore == 0 || time < bestBefore;
		me.best = me.record ? time : bestBefore;
		me.died = false;
		me.wanted = !Run2Race.On && !Run2Maps.Boxed;
	}

	public static void Died(int time)
	{
		Run2People.Died(Run2Online.MyNick);
		if (me == null || me.open || Run2Look.QuickRespawn || Run2Race.On) return;
		me.ms = time;
		me.best = PlayerPrefs.GetInt("run2_best_" + Run2Maps.Current, 0);
		me.record = false;
		me.died = me.wanted = true;
	}

	public static void Leave() { if (me != null && me.open) me.Close(); }

	static List<int> Times(string key)
	{
		var l = new List<int>();
		foreach (var s in PlayerPrefs.GetString(key, "").Split(',')) { int v; if (int.TryParse(s, out v) && v > 0) l.Add(v); }
		return l;
	}

	void Update()
	{
		if (wanted)
		{
			wanted = false;
			open = true;
			shownAt = Time.unscaledTime;
			Run2Hold.On();
			Build();
			return;
		}
		if (!open) return;
		if (shownVersion != Run2Online.ScoresVersion) Build();
		if (Run2Settings.Open || Run2Settings.Typing || Time.unscaledTime < shownAt + .35f) return;
		if (Run2Keys.Down(Run2Bind.Jump) || Run2Keys.Down(Run2Bind.Restart) || Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Return)) Again();
	}

	void Close()
	{
		open = false;
		offFrame = Time.frameCount;
		if (root != null) Destroy(root.gameObject);
		root = null;
	}

	void Again()
	{
		Close();
		Run2Hold.Off();
	}

	void Build()
	{
		if (root != null) Destroy(root.gameObject);
		shownVersion = Run2Online.ScoresVersion;
		root = Run2Menu.NewCanvas("Bhop board", 5);
		Run2Menu.Box("dim", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Mid, new Color(0f, 0f, 0f, .6f));
		var p = Run2Menu.Round("panel", root, Mid, Mid, Vector2.zero, new Vector2(1620f, 1140f), Mid, new Color(.08f, .08f, .08f, .95f));
		Words(p, died ? "YOU DIED" : "LEVEL COMPLETE", 0f, -30f, 1540f, 70f, 56, TextAnchor.MiddleCenter, Color.white).fontStyle = FontStyle.Bold;
		Words(p, Run2Settings.Nice(Run2Maps.Current).ToUpperInvariant(), 0f, -96f, 1540f, 44f, 32, TextAnchor.MiddleCenter, Run2Menu.Sub);
		Run2Stars.Row(p, Top, new Vector2(0f, -232f), 62f, Run2Stars.Count(Run2Maps.Current, died ? best : ms));
		Line(p, -156f);
		Words(p, died ? "RUN TIME" : "FINISH TIME", -290f, -172f, 520f, 36f, 28, TextAnchor.MiddleCenter, Run2Menu.Sub);
		Words(p, Run2Maps.Clock(ms), -290f, -206f, 520f, 76f, 62, TextAnchor.MiddleCenter, Color.white).fontStyle = FontStyle.Bold;
		Words(p, record ? "NEW BEST" : "YOUR BEST", 290f, -172f, 520f, 36f, 28, TextAnchor.MiddleCenter, record ? Color.white : Run2Menu.Sub);
		Words(p, best > 0 ? Run2Maps.Clock(best) : "-", 290f, -206f, 520f, 76f, 62, TextAnchor.MiddleCenter, Color.white).fontStyle = FontStyle.Bold;
		Line(p, -296f);

		var scores = Run2Online.Scores;
		bool server = scores.Count > 0;
		var own = Times("run2_times_" + Run2Maps.Current);
		float sec = ms / 1000f;
		string place = "";
		if (Run2Online.Place > 0) place = "   you are #" + Run2Online.Place;
		else if (!died && server && scores.All(s => s.seconds > 0f)) { int at = scores.Count(s => s.seconds < sec) + 1; if (at <= scores.Count) place = "   this run is #" + at; }
		Words(p, server ? "LEADERBOARD" + place : "YOUR BEST TIMES", 0f, -308f, 1540f, 50f, 32, TextAnchor.MiddleLeft, Color.white).fontStyle = FontStyle.Bold;

		var view = Run2Menu.Box("list", p, Top, Top, new Vector2(0f, -366f), new Vector2(1540f, 558f), Top, new Color(0f, 0f, 0f, .3f));
		view.gameObject.AddComponent<RectMask2D>();
		var scroll = view.gameObject.AddComponent<ScrollRect>();
		scroll.horizontal = false;
		scroll.scrollSensitivity = 50f;
		scroll.movementType = ScrollRect.MovementType.Clamped;
		scroll.viewport = view;
		int rows = server ? Mathf.Min(scores.Count, 100) : own.Count;
		var list = scroll.content = Run2Menu.Rect("rows", view, new Vector2(0f, 1f), Vector2.one, Vector2.zero, new Vector2(0f, rows * 64f), Top);
		bool marked = false;
		for (int i = 0; i < rows; i++)
		{
			var s = server ? scores[i] : null;
			bool mine = !server && !died && !marked && own[i] == ms;
			marked |= mine;
			Row(list, i, server ? s.nick : mine ? "This run" : "You", server ? s.time : Run2Maps.Clock(own[i]), mine, s != null && s.demo != "" ? s : null);
		}
		int rank = Run2Look.BhopRank > 0 ? Run2Look.BhopRank - 1 : Run2Level.Rank;
		var badge = Run2Menu.Box("rank", p, Top, Top, new Vector2(-680f, -938f), new Vector2(175f, 56f), Top, Color.white).GetComponent<Image>();
		badge.sprite = Run2Level.Badge(rank);
		badge.preserveAspect = true;
		Words(p, Run2Level.Name(rank) + (Run2Level.LastPoints > 0 ? "   +" + Run2Level.LastPoints : ""), 100f, -932f, 1340f, 36f, 28, TextAnchor.MiddleLeft, Color.white).fontStyle = FontStyle.Bold;
		Words(p, Run2Level.Next(), 100f, -966f, 1340f, 32f, 23, TextAnchor.MiddleLeft, Run2Menu.Sub);

		Press(p, died ? "RESPAWN" : "PLAY AGAIN  (" + Run2Keys.Name(Run2Bind.Jump) + ")", -330f, 440f, Color.white, Run2Menu.Ink, Again);
		Press(p, "SPECTATE  (" + Run2Keys.Name(Run2Bind.Spectate) + ")", 75f, 330f, Run2Menu.Grey, Color.white, Run2Spectate.Toggle);
		Press(p, "MAIN MENU", 420f, 330f, Run2Menu.Grey, Color.white, () => { Close(); SceneManager.LoadScene("MenuScene"); });
	}

	static Text Words(Transform on, string s, float x, float y, float w, float h, int size, TextAnchor side, Color c)
	{
		return Run2Menu.Words(Run2Menu.Rect("words", on, Top, Top, new Vector2(x, y), new Vector2(w, h), Top), s, size, side, c);
	}

	static void Line(Transform on, float y) { Run2Menu.Box("line", on, Top, Top, new Vector2(0f, y), new Vector2(1540f, 2f), Top, new Color(1f, 1f, 1f, .25f)); }

	static void Press(Transform on, string words, float x, float wide, Color c, Color ink, System.Action click)
	{
		var b = Run2Menu.Round("press " + words, on, new Vector2(.5f, 0f), new Vector2(.5f, 0f), new Vector2(x, 28f), new Vector2(wide, 92f), new Vector2(.5f, 0f), c);
		Run2Menu.Words(b, words, 36, TextAnchor.MiddleCenter, ink).fontStyle = FontStyle.Bold;
		Run2Menu.Click(b.gameObject.AddComponent<Button>(), click);
	}

	void Row(Transform list, int i, string nick, string time, bool mine, Run2Online.Score watch)
	{
		var r = Run2Menu.Box("row", list, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -i * 64f), new Vector2(0f, 60f), Top, mine ? new Color(1f, 1f, 1f, .22f) : new Color(1f, 1f, 1f, i % 2 == 0 ? .07f : .03f));
		Color c = i < 3 ? Color.white : Run2Menu.Sub;
		Words(r, "#" + (i + 1), -690f, 0f, 120f, 60f, 32, TextAnchor.MiddleLeft, c).fontStyle = FontStyle.Bold;
		var name = Words(r, nick, -170f, 0f, 900f, 60f, 32, TextAnchor.MiddleLeft, Color.white);
		Words(r, time, 600f, 0f, 300f, 60f, 32, TextAnchor.MiddleRight, c);
		if (mine || watch != null && nick == Run2Online.MyNick) Run2Custom.Stamp(name);
		if (watch == null) return;
		int place = i + 1;
		Run2WatchRow.Add(r.gameObject, name, () => Run2Spectate.Ready(watch), () => { Close(); Run2Spectate.Watch(watch, place); });
	}
}
