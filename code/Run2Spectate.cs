using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class Run2Replay
{
	public struct Spot { public float t, yaw, pitch; public Vector3 at; }

	public readonly List<Spot> spots = new List<Spot>();
	public string nick = "";
	public int place;

	public float Length { get { return spots.Count == 0 ? 0f : spots[spots.Count - 1].t; } }

	public void At(float t, out Vector3 at, out float yaw, out float pitch)
	{
		int lo = 0, hi = spots.Count - 1;
		while (hi - lo > 1) { int m = (lo + hi) / 2; if (spots[m].t <= t) lo = m; else hi = m; }
		Spot a = spots[lo], b = spots[hi];
		float f = b.t > a.t ? Mathf.Clamp01((t - a.t) / (b.t - a.t)) : 0f;
		if ((b.at - a.at).sqrMagnitude > 25f) f = f < 1f ? 0f : 1f;
		at = Vector3.Lerp(a.at, b.at, f);
		yaw = Mathf.LerpAngle(a.yaw, b.yaw, f);
		pitch = Mathf.LerpAngle(a.pitch, b.pitch, f);
	}

	[Serializable] class Frame { public float t = 0f, x = 0f, y = 0f, z = 0f, rx = 0f, ry = 0f; }
	[Serializable] class File_ { public string nick = ""; public List<Frame> frames = null; }

	public static string Unpack(byte[] b)
	{
		if (b.Length < 2 || b[0] != 0x1f || b[1] != 0x8b) return Encoding.UTF8.GetString(b);
		using (var z = new GZipStream(new MemoryStream(b), CompressionMode.Decompress))
		using (var o = new MemoryStream())
		{
			var part = new byte[65536];
			int n;
			while ((n = z.Read(part, 0, part.Length)) > 0) { o.Write(part, 0, n); if (o.Length > 60000000) throw new IOException("too big"); }
			return Encoding.UTF8.GetString(o.ToArray());
		}
	}

	public static Run2Replay Read(string json, Vector3 offset)
	{
		var f = JsonUtility.FromJson<File_>(json);
		if (f == null || f.frames == null || f.frames.Count < 5) return null;
		var a = f.frames[0];
		const float Whole = 100000f;
		var r = new Run2Replay { nick = f.nick ?? "" };
		foreach (var q in f.frames)
			r.spots.Add(new Spot { t = q.t - a.t, at = new Vector3(q.x, q.y, q.z) / Whole + offset, yaw = q.ry / Whole, pitch = q.rx / Whole });
		return r;
	}
}

[DefaultExecutionOrder(150)]
public class Run2Spectate : MonoBehaviour
{
	const string Demos = "https://bhop-demos-scw.bhoppro.com/demos/";
	public static string DemoAddress = Demos;

	class Target { public NetworkPlayerMp net; public Run2Replay replay; public string name; }

	static readonly Vector2 Mid = new Vector2(.5f, .5f);
	static Run2Spectate me;

	bool loading;
	bool on, behind, free;
	float flyYaw, flyPitch, flySpeed = 12f, sense = 2f;
	int offFrame = -9, at;
	readonly List<Target> list = new List<Target>();
	readonly List<Renderer> hidden = new List<Renderer>();
	Target chosen;
	float clock, look, eyes, speed;
	Vector3 last, camHome;
	Transform cam, body, root;
	Text who, rank, time, total, fast, count;

	public static bool On { get { return me != null && (me.on || Time.frameCount <= me.offFrame + 1); } }

	public static Run2Online.Person Eyes1 { get { return me != null && me.on && !me.free && me.at < me.list.Count && me.list[me.at].net != null ? Run2Online.Of(me.list[me.at].net) : null; } }

	public static void WatchPlayer(NetworkPlayerMp n)
	{
		if (me == null || n == null) return;
		me.Begin(null);
		int i = me.on ? me.list.FindIndex(t => t.net == n) : -1;
		if (i >= 0) me.Pick(i - me.at);
	}

	public static bool Behind { get { return me != null && me.on && (me.behind || me.free); } }

	void Awake()
	{
		me = this;
		SceneManager.sceneLoaded += OnScene;
	}

	void OnDestroy() { SceneManager.sceneLoaded -= OnScene; }

	void OnScene(Scene s, LoadSceneMode m)
	{
		if (m == LoadSceneMode.Additive) return;
		StopAllCoroutines();
		asking.Clear();
		on = free = loading = false;
		chosen = null;
		root = null;
		hidden.Clear();
		list.Clear();
	}

	public static void Toggle()
	{
		if (me == null || SceneManager.GetActiveScene().name != "GameScene") return;
		if (me.on) me.End(); else me.Begin(null);
	}

	public static void Watch(Run2Online.Score s, int place)
	{
		if (me != null) me.StartCoroutine(me.Fetch(s, place));
	}

	IEnumerator Fetch(Run2Online.Score s, int place)
	{
		string file = DemoFile(s);
		Run2Replay r = null;
		if (!on) Run2Settings.Say("Loading " + s.nick + "'s run...");
		if (Plain(file))
			using (var q = UnityWebRequest.Get(DemoAddress + file))
			{
				q.timeout = 25;
				yield return q.SendWebRequest();
				if (q.result == UnityWebRequest.Result.Success)
				{
					try { r = Run2Replay.Read(Run2Replay.Unpack(q.downloadHandler.data), Run2Maps.Offset); }
					catch (Exception e) { Debug.LogWarning("[RUN2] replay not read: " + e.Message); }
				}
			}
		if (r == null)
		{
			loading = false;
			Run2Settings.Say("That run could not be loaded");
			if (on) yield break;
			var held = FindObjectOfType<FirstPersonController>(true);
			if (held != null && !held.enabled && !Run2Board.On) Run2Hold.Off();
			yield break;
		}
		r.nick = s.nick;
		r.place = place;
		Begin(new Target { replay = r, name = s.nick });
	}

	public static IEnumerator Get(Run2Online.Score s, Action<Run2Replay> got)
	{
		string file = DemoFile(s);
		if (!Plain(file)) yield break;
		using (var q = UnityWebRequest.Get(DemoAddress + file))
		{
			q.timeout = 12;
			yield return q.SendWebRequest();
			if (q.result != UnityWebRequest.Result.Success) yield break;
			try { got(Run2Replay.Read(Run2Replay.Unpack(q.downloadHandler.data), Run2Maps.Offset)); }
			catch (Exception e) { Debug.LogWarning("[RUN2] replay not read: " + e.Message); }
		}
	}

	static readonly Dictionary<string, bool> known = new Dictionary<string, bool>();
	static readonly HashSet<string> asking = new HashSet<string>();
	static readonly Dictionary<string, float> later = new Dictionary<string, float>();

	static bool Plain(string file) { return System.Text.RegularExpressions.Regex.IsMatch(file, @"^[A-Za-z0-9_\-./]+$") && !file.Contains(".."); }

	static readonly Dictionary<string, string> called = new Dictionary<string, string>();
	static readonly HashSet<string> missing = new HashSet<string>();

	static string DemoFile(Run2Online.Score s) { string n; return called.TryGetValue(s.demo, out n) ? n : DemoNames(s.demo)[0]; }

	static string[] DemoNames(string demo)
	{
		string n = demo.StartsWith(Demos) ? demo.Substring(Demos.Length) : demo.TrimStart('/');
		return n.EndsWith(".gz") ? new[] { n } : n.EndsWith(".json") ? new[] { n + ".gz", n } : new[] { n + ".json.gz", n, n + ".json", n + ".gz" };
	}

	static string GhostUrl(GhostDoc g)
	{
		var api = Resources.FindObjectsOfTypeAll<runpro.SO.ApiConfigSO>().FirstOrDefault();
		string from = GhostAddress != "" ? GhostAddress : api != null ? api.urlGhostsBase : "";
		return from != "" && Plain(g.filename) ? from + g.filename : "";
	}

	public static bool Ready(Run2Online.Score s)
	{
		if (s == null || string.IsNullOrEmpty(s.demo) || missing.Contains(s.demo)) return false;
		foreach (var n in DemoNames(s.demo))
		{
			bool yes = false;
			if (!Plain(n)) continue;
			if (There(DemoAddress + n)) { called[s.demo] = n; return true; }
			if (!known.TryGetValue(DemoAddress + n, out yes)) return false;
		}
		missing.Add(s.demo);
		if (missing.Count <= 5) Debug.Log("[RUN2] no recording found for " + s.demo);
		return false;
	}

	public static bool Ready(GhostDoc g) { return g != null && There(GhostUrl(g)); }

	static bool There(string url)
	{
		bool yes;
		float wait;
		if (url == "" || me == null) return false;
		if (known.TryGetValue(url, out yes)) return yes;
		if (asking.Count < 3 && !asking.Contains(url) && !(later.TryGetValue(url, out wait) && Time.unscaledTime < wait))
		{
			asking.Add(url);
			me.StartCoroutine(Ask(url));
		}
		return false;
	}

	static IEnumerator Ask(string url)
	{
		if (url.StartsWith("file:")) known[url] = File.Exists(new Uri(url).LocalPath);
		else using (var q = UnityWebRequest.Head(url))
		{
			q.timeout = 10;
			yield return q.SendWebRequest();
			if (q.result == UnityWebRequest.Result.Success) known[url] = true;
			else if (q.responseCode >= 400 && q.responseCode < 500 && q.responseCode != 408 && q.responseCode != 429) known[url] = false;
			else later[url] = Time.unscaledTime + 20f;
		}
		asking.Remove(url);
	}

	public static GameNetwork.ScoreData RunProTop;
	public static string GhostAddress = "";

	static float Seconds(string s)
	{
		float sum = 0f, v;
		foreach (var p in (s ?? "").Split(':')) { if (!float.TryParse(p, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v)) return -9f; sum = sum * 60f + v; }
		return sum;
	}

	public static GhostDoc GhostOf(GameNetwork.ScoreData s)
	{
		if (s == null || Run2Maps.Active) return null;
		var so = Resources.FindObjectsOfTypeAll<GhostSpawnerSO>().FirstOrDefault(g => g.ghostsData != null && g.ghostsData.ghosts != null);
		var map = Resources.FindObjectsOfTypeAll<runpro.SO.LastMapSO>().FirstOrDefault();
		if (so == null || map == null) return null;
		float want = Seconds(s.time);
		return so.ghostsData.ghosts.FirstOrDefault(g => g.nick == s.nick && g.mapid == map.LastMapId && g.type != "fail" && !string.IsNullOrEmpty(g.filename) && Mathf.Abs(Seconds(g.time) - want) <= 1.1f);
	}

	public static bool TopReady { get { return Run2Maps.Active ? Run2Online.Scores.Count > 0 && Ready(Run2Online.Scores[0]) : Ready(GhostOf(RunProTop)); } }

	public static void WatchTop()
	{
		if (me == null || me.on || !TopReady) return;
		if (Run2Maps.Active) Watch(Run2Online.Scores[0], 1);
		else WatchGhost(GhostOf(RunProTop), 1);
	}

	public static void WatchGhost(GhostDoc g, int place) { if (me != null && g != null) me.StartCoroutine(me.FetchGhost(g, place)); }

	IEnumerator FetchGhost(GhostDoc g, int place)
	{
		Run2Replay r = null;
		Run2Settings.Say("Loading " + g.nick + "'s run...");
		string from = GhostUrl(g);
		if (from != "")
			using (var q = UnityWebRequest.Get(from))
			{
				q.timeout = 25;
				yield return q.SendWebRequest();
				if (q.result == UnityWebRequest.Result.Success)
				{
					try
					{
						var d = JsonUtility.FromJson<GhostData>(Run2Replay.Unpack(q.downloadHandler.data));
						if (d != null && d.moves != null && d.moves.Count > 4)
						{
							r = new Run2Replay();
							for (int i = 0; i < d.moves.Count; i++)
							{
								var m = d.moves[i];
								r.spots.Add(new Run2Replay.Spot { t = i * .1f, at = new Vector3(m.x.ToFloatPow3(), m.y.ToFloatPow3(), m.z.ToFloatPow3()), yaw = new Quaternion(0f, m.ry.ToFloatPow3(), 0f, m.rw.ToFloatPow3()).normalized.eulerAngles.y });
							}
						}
					}
					catch (Exception e) { Debug.LogWarning("[RUN2] run not read: " + e.Message); }
				}
			}
		if (r == null) { loading = false; Run2Settings.Say("That run could not be loaded"); yield break; }
		r.nick = g.nick;
		r.place = place;
		Begin(new Target { replay = r, name = g.nick });
	}

	bool Eyes()
	{
		var fpc = FindObjectOfType<FirstPersonController>(true);
		if (fpc == null) return false;
		body = fpc.transform;
		cam = fpc.GetComponentInChildren<Camera>().transform;
		eyes = cam.position.y - body.position.y;
		return true;
	}

	void Begin(Target run)
	{
		if (Run2Race.On) { Run2Settings.Say("Not during a race"); return; }
		if (on)
		{
			Unhide();
			if (root != null) Destroy(root.gameObject);
			root = null;
			if (cam != null) { cam.localPosition = camHome; cam.localRotation = Quaternion.identity; }
			on = free = false;
		}
		if (!Eyes()) return;
		loading = false;
		chosen = run;
		at = 0;
		Gather();
		if (list.Count == 0) { chosen = null; Run2Settings.Say("Nobody to spectate here yet"); return; }
		on = true;
		Run2Board.Leave();
		var board = FindObjectOfType<ScoreBoardCanvas>();
		if (board != null) board.Run2Close();
		Run2Settings.Hush();
		behind = false;
		Run2Hold.On();
		camHome = cam.localPosition;
		Build();
		Pick(0);
	}

	public static void StartFree()
	{
		Run2Settings.Shut();
		var pause = FindObjectOfType<SettingsCanvas>();
		if (pause != null) pause.gameObject.SetActive(false);
		if (me != null && !me.on && SceneManager.GetActiveScene().name == "GameScene") me.BeginFree();
	}

	void BeginFree()
	{
		if (Run2Race.On) { Run2Settings.Say("Not during a race"); return; }
		if (!Eyes()) return;
		Vector3 at = cam.position, look = cam.eulerAngles;
		on = free = true;
		behind = false;
		Run2Board.Leave();
		var board = FindObjectOfType<ScoreBoardCanvas>();
		if (board != null) board.Run2Close();
		Run2Settings.Hush();
		Run2Hold.On();
		camHome = cam.localPosition;
		flyYaw = look.y;
		flyPitch = look.x > 180f ? look.x - 360f : look.x;
		var prefs = Resources.FindObjectsOfTypeAll<runpro.SO.PrefsSO>().FirstOrDefault();
		sense = prefs != null ? prefs.Sensitivity : 2f;
		cam.SetPositionAndRotation(at, Quaternion.Euler(flyPitch, flyYaw, 0f));
		root = Run2Menu.NewCanvas("Run2 freecam", 5);
		var bottom = new Vector2(.5f, 0f);
		var bar = Run2Menu.Round("keys", root, bottom, bottom, new Vector2(0f, 26f), new Vector2(1240f, 58f), bottom, new Color(.06f, .06f, .06f, .78f));
		Run2Menu.Words(bar, Run2Keys.Name(Run2Bind.Forward) + " " + Run2Keys.Name(Run2Bind.Left) + " " + Run2Keys.Name(Run2Bind.Back) + " " + Run2Keys.Name(Run2Bind.Right) + " move     " + Run2Keys.Name(Run2Bind.Jump) + " up     Ctrl down     Shift faster     Wheel speed     " + Run2Keys.Name(Run2Bind.Freecam) + " leave", 27, TextAnchor.MiddleCenter, Color.white);
	}

	void Fly()
	{
		if (cam == null) return;
		if (!Run2Settings.Open && !Run2Settings.FreeMouse)
		{
			Cursor.lockState = CursorLockMode.Locked;
			Cursor.visible = false;
			flyYaw += Input.GetAxis("Mouse X") * sense;
			flyPitch = Mathf.Clamp(flyPitch - Input.GetAxis("Mouse Y") * sense, -89f, 89f);
		}
		var turn = Quaternion.Euler(flyPitch, flyYaw, 0f);
		var way = Vector3.zero;
		if (!Run2Settings.Open && !Run2Settings.Typing)
		{
			flySpeed = Mathf.Clamp(flySpeed * (1f + Input.mouseScrollDelta.y * .12f), 1f, 120f);
			way.x = (Run2Keys.Held(Run2Bind.Right) ? 1f : 0f) - (Run2Keys.Held(Run2Bind.Left) ? 1f : 0f);
			way.z = (Run2Keys.Held(Run2Bind.Forward) ? 1f : 0f) - (Run2Keys.Held(Run2Bind.Back) ? 1f : 0f);
			way = turn * way + Vector3.up * ((Run2Keys.Held(Run2Bind.Jump) ? 1f : 0f) - (Input.GetKey(KeyCode.LeftControl) ? 1f : 0f));
		}
		float fast = Input.GetKey(KeyCode.LeftShift) ? 3f : 1f;
		cam.SetPositionAndRotation(cam.position + Vector3.ClampMagnitude(way, 1f) * flySpeed * fast * Time.unscaledDeltaTime, turn);
	}

	void End()
	{
		if (!on) return;
		on = free = false;
		offFrame = Time.frameCount;
		chosen = null;
		Unhide();
		if (root != null) Destroy(root.gameObject);
		root = null;
		if (cam != null) { cam.localPosition = camHome; cam.localRotation = Quaternion.identity; }
		Run2Hold.Off();
	}

	void Gather()
	{
		var now = at < list.Count ? list[at] : null;
		var people = FindObjectsOfType<NetworkPlayerMp>().Where(n => !string.IsNullOrEmpty(n.nick)).OrderBy(n => n.nick).ToArray();
		list.RemoveAll(t => t.net != null ? !people.Contains(t.net) : t.replay == null || t.replay != null && t != chosen && t.name != "Your best run");
		if (chosen != null && !list.Contains(chosen)) list.Insert(0, chosen);
		foreach (var n in people) if (!list.Any(t => t.net == n)) list.Add(new Target { net = n, name = n.nick });
		if (!list.Any(t => t.name == "Your best run" && t.replay != null))
		{
			var mine = Run2Ghost.Best();
			if (mine != null) list.Add(new Target { replay = mine, name = "Your best run" });
		}
		int i = now != null ? list.IndexOf(now) : -1;
		if (i >= 0) at = i;
		else if (now != null && list.Count > 0) { at = Mathf.Min(at, list.Count - 1); if (on) Pick(0); }
	}

	public static List<GameNetwork.ScoreData> RunProAll;

	bool OnBoard { get { return chosen != null && at < list.Count && list[at] == chosen && chosen.replay.place > 0; } }

	static int Places { get { return Run2Maps.Active ? Run2Online.Scores.Count : RunProAll == null ? 0 : RunProAll.Count; } }

	static bool HasRun(int place) { return Run2Maps.Active ? Ready(Run2Online.Scores[place - 1]) : Ready(GhostOf(RunProAll[place - 1])); }

	static int PlaceOf(string nick)
	{
		return 1 + (Run2Maps.Active ? Run2Online.Scores.FindIndex(s => s.nick == nick) : RunProAll == null ? -1 : RunProAll.FindIndex(s => s.nick == nick));
	}

	void Warm() { for (int i = -4; i <= 4; i++) { int p = chosen.replay.place + i; if (i != 0 && p > 0 && p <= Places) HasRun(p); } }

	void Step(int way)
	{
		if (!OnBoard) { Pick(way); return; }
		if (loading) return;
		for (int p = chosen.replay.place + way; p > 0 && p <= Places && p <= 100; p += way)
		{
			if (!HasRun(p)) continue;
			loading = true;
			if (Run2Maps.Active) StartCoroutine(Fetch(Run2Online.Scores[p - 1], p)); else StartCoroutine(FetchGhost(GhostOf(RunProAll[p - 1]), p));
			return;
		}
		Run2Settings.Say(way < 0 ? "No recorded run above this one" : "No recorded run found below this one yet");
	}

	void Pick(int step)
	{
		if (list.Count == 0) return;
		at = ((at + step) % list.Count + list.Count) % list.Count;
		clock = speed = 0f;
		last = Vector3.zero;
		Unhide();
		Hide();
	}

	void Unhide()
	{
		foreach (var r in hidden) if (r != null) r.enabled = true;
		hidden.Clear();
	}

	void Hide()
	{
		var t = list[at];
		if (behind || t.net == null) return;
		foreach (var r in t.net.GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; hidden.Add(r); }
	}

	void Build()
	{
		Vector2 tl = new Vector2(0f, 1f), tr = Vector2.one, br = new Vector2(1f, 0f), bottom = new Vector2(.5f, 0f);
		Color dark = new Color(.06f, .06f, .06f, .78f);
		root = Run2Menu.NewCanvas("Run2 spectate", 5);
		var name = Run2Menu.Box("name", root, tl, tl, Vector2.zero, new Vector2(720f, 74f), tl, dark);
		who = Run2Menu.Words(Run2Menu.Rect("w", name, Vector2.zero, Vector2.one, new Vector2(14f, 0f), new Vector2(-28f, 0f), Mid), "", 42, TextAnchor.MiddleLeft, Color.white);
		var under = Run2Menu.Box("rank", root, tl, tl, new Vector2(0f, -78f), new Vector2(400f, 54f), tl, dark);
		rank = Run2Menu.Words(Run2Menu.Rect("w", under, Vector2.zero, Vector2.one, new Vector2(14f, 0f), new Vector2(-28f, 0f), Mid), "", 32, TextAnchor.MiddleLeft, Color.white);
		time = Side("time", -6f, 76f, 66);
		total = Side("total", -84f, 40f, 32);
		var fastBox = Run2Menu.Box("speed", root, tr, tr, new Vector2(0f, -132f), new Vector2(200f, 72f), tr, dark);
		fast = Run2Menu.Words(Run2Menu.Rect("w", fastBox, Vector2.zero, Vector2.one, new Vector2(-8f, 0f), new Vector2(-32f, 0f), Mid), "", 46, TextAnchor.MiddleRight, Color.white);
		fast.fontStyle = FontStyle.BoldAndItalic;
		var back = Run2Menu.Box("back", root, br, br, new Vector2(0f, 30f), new Vector2(230f, 84f), br, dark);
		Run2Menu.Words(back, "BACK  <size=24>Esc</size>", 38, TextAnchor.MiddleCenter, Color.white);
		Run2Menu.Click(back.gameObject.AddComponent<Button>(), End);
		Arrow("previous", "<  <size=24>" + Run2Keys.Name(Run2Bind.Left) + "</size>", -330f, -1);
		Arrow("next", "<size=24>" + Run2Keys.Name(Run2Bind.Right) + "</size>  >", 330f, 1);
		var mid = Run2Menu.Box("count", root, bottom, bottom, new Vector2(0f, 30f), new Vector2(480f, 84f), bottom, dark);
		count = Run2Menu.Words(mid, "", 28, TextAnchor.MiddleCenter, Color.white);
	}

	Text Side(string name, float y, float high, int size)
	{
		var t = Run2Menu.Words(Run2Menu.Rect(name, root, Vector2.one, Vector2.one, new Vector2(-16f, y), new Vector2(500f, high), Vector2.one), "", size, TextAnchor.MiddleRight, Color.white);
		t.fontStyle = FontStyle.Italic;
		t.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2f, -2f);
		return t;
	}

	void Arrow(string name, string words, float x, int step)
	{
		var bottom = new Vector2(.5f, 0f);
		var b = Run2Menu.Box(name, root, bottom, bottom, new Vector2(x, 30f), new Vector2(150f, 84f), bottom, new Color(.06f, .06f, .06f, .78f));
		Run2Menu.Words(b, words, 44, TextAnchor.MiddleCenter, Color.white);
		Run2Menu.Click(b.gameObject.AddComponent<Button>(), () => Step(step));
	}

	void Update()
	{
		if (SceneManager.GetActiveScene().name != "GameScene") return;
		bool keys = !Run2Settings.Open && !Run2Settings.Typing;
		if (!on)
		{
			if (keys && Run2Keys.Down(Run2Bind.Spectate) && FindObjectOfType<SettingsCanvas>() == null) Begin(null);
			else if (keys && Run2Keys.Down(Run2Bind.WatchTop)) WatchTop();
			else if (keys && Run2Keys.Down(Run2Bind.Freecam) && FindObjectOfType<SettingsCanvas>() == null) StartFree();
			return;
		}
		if (free)
		{
			if (keys && (Run2Keys.Down(Run2Bind.Freecam) || Input.GetKeyDown(KeyCode.Escape))) End();
			return;
		}
		if ((look -= Time.unscaledDeltaTime) <= 0f) { look = .5f; Gather(); if (list.Count > 0) Hide(); if (OnBoard) Warm(); }
		if (list.Count == 0) { Run2Settings.Say("Nobody left to spectate"); End(); return; }
		if (!keys) return;
		if (Run2Keys.Down(Run2Bind.Spectate) || Input.GetKeyDown(KeyCode.Escape)) { End(); return; }
		if (Run2Keys.Down(Run2Bind.Left) || Input.GetKeyDown(KeyCode.LeftArrow)) Step(-1);
		if (Run2Keys.Down(Run2Bind.Right) || Input.GetKeyDown(KeyCode.RightArrow)) Step(1);
		if (Run2Keys.Down(Run2Bind.Jump)) { behind = !behind; Unhide(); Hide(); }
	}

	static string Clock(float s)
	{
		int ms = Mathf.RoundToInt(s * 1000f);
		return (ms / 60000).ToString("00") + ":" + (ms / 1000 % 60).ToString("00") + "." + (ms % 1000).ToString("000");
	}

	void LateUpdate()
	{
		if (on && free) { Fly(); return; }
		if (!on || list.Count == 0 || cam == null) return;
		if (at >= list.Count) at = 0;
		var t = list[at];
		Vector3 p;
		float yaw, pitch = 0f;
		if (t.net != null) { p = t.net.transform.position; yaw = t.net.transform.eulerAngles.y; }
		else if (t.replay != null)
		{
			t.replay.At(clock, out p, out yaw, out pitch);
			clock += Time.deltaTime;
			if (clock > t.replay.Length + 1.5f) { clock = 0f; last = Vector3.zero; }
		}
		else return;

		if (last != Vector3.zero && Time.deltaTime > 0f)
		{
			var d = p - last;
			d.y = 0f;
			if (d.magnitude < 4f) speed = Mathf.Lerp(speed, d.magnitude / Time.deltaTime, 1f - Mathf.Exp(-8f * Time.deltaTime));
		}
		last = p;

		var turn = Quaternion.Euler(pitch, yaw, 0f);
		Vector3 eye = p + Vector3.up * eyes;
		if (behind)
		{
			Vector3 way = turn * new Vector3(0f, .22f, -1f).normalized;
			RaycastHit hit;
			float far = 4f;
			if (Physics.SphereCast(eye, .25f, way, out hit, far, ~(1 << 2), QueryTriggerInteraction.Ignore)) far = Mathf.Max(.6f, hit.distance);
			eye += way * far;
			turn = Quaternion.Euler(pitch + 10f, yaw, 0f);
		}
		cam.SetPositionAndRotation(eye, turn);

		bool run = t.replay != null;
		who.text = t.name;
		int spot = run ? t.replay.place : PlaceOf(t.name);
		rank.text = spot > 0 ? (Run2Maps.Active ? "World Ranking   #" : "Best Times   #") + spot : run ? "Saved on this PC" : "In your room";
		time.text = run ? Clock(Mathf.Min(clock, t.replay.Length)) : "LIVE";
		total.text = run ? Clock(t.replay.Length) : "";
		fast.transform.parent.parent.gameObject.SetActive(Run2Maps.Active);
		fast.text = Mathf.RoundToInt(speed * BhopMotor.ShownSpeed).ToString();
		count.text = (OnBoard ? "#" + t.replay.place + " of " + Places : at + 1 + " / " + list.Count) + "     " + Run2Keys.Name(Run2Bind.Jump) + ": " + (behind ? "their eyes" : "from behind");
	}
}

public class Run2WatchRow : MonoBehaviour
{
	Text nick;
	System.Func<bool> ready;
	System.Action watch;
	RectTransform view;
	float look;

	public static void Add(GameObject row, Text nick, System.Func<bool> ready, System.Action watch)
	{
		var w = row.AddComponent<Run2WatchRow>();
		w.nick = nick;
		w.ready = ready;
		w.watch = watch;
	}

	public static void Add(GameObject row, Text nick, GameNetwork.ScoreData s, int place)
	{
		if (s.nick == Run2Online.MyNick) Run2Custom.Stamp(nick);
		Add(row, nick, () => Run2Spectate.Ready(Run2Spectate.GhostOf(s)), () => Run2Spectate.WatchGhost(Run2Spectate.GhostOf(s), place));
	}

	bool Seen()
	{
		if (view == null)
		{
			var scroll = GetComponentInParent<ScrollRect>();
			if (scroll == null) return true;
			view = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
		}
		Vector3 y = view.InverseTransformPoint(transform.position);
		return y.y > view.rect.yMin - 80f && y.y < view.rect.yMax + 80f;
	}

	void Update()
	{
		if ((look -= Time.unscaledDeltaTime) > 0f) return;
		look = .25f;
		if (!Seen() || !ready()) return;
		enabled = false;
		float wide = Mathf.Min(nick.preferredWidth, nick.rectTransform.rect.width) + (nick.transform.Find("own face") != null ? 56f : 0f);
		var left = new Vector2(0f, .5f);
		var b = Run2Menu.Round("watch", nick.transform, left, left, new Vector2(wide + 20f, 0f), new Vector2(140f, 46f), left, Run2Menu.Grey);
		b.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
		Run2Menu.Words(b, "WATCH", 25, TextAnchor.MiddleCenter, Color.white);
		Run2Menu.Click(b.gameObject.AddComponent<Button>(), watch);
	}
}
