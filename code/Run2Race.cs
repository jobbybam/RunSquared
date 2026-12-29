using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class Run2RaceOrder
{
	public class One { public int id, step, ms; public float since; public Vector3 at; public bool seen, done, gone; }

	const float Every = 3f;
	readonly List<Vector3> trail = new List<Vector3>();
	public readonly List<One> all = new List<One>();

	public One Get(int id)
	{
		var o = all.FirstOrDefault(x => x.id == id);
		if (o == null) all.Add(o = new One { id = id });
		return o;
	}

	public void Move(int id, Vector3 p, float now)
	{
		var o = Get(id);
		if (o.done || o.gone) return;
		if (trail.Count == 0) trail.Add(p);
		bool jumped = o.seen && (p - o.at).sqrMagnitude > 36f;
		o.at = p;
		o.seen = true;
		if (jumped && o.step > 0 && (p - trail[0]).sqrMagnitude < 81f) { o.step = 0; o.since = now; return; }
		int found = -1;
		for (int i = Mathf.Min(trail.Count - 1, o.step + 15); i > o.step && found < 0; i--) if ((trail[i] - p).sqrMagnitude < 25f) found = i;
		for (int i = o.step + 16; i < trail.Count && found < 0; i++) if ((trail[i] - p).sqrMagnitude < 9f) found = i;
		if (found > 0) { o.step = found; o.since = now; return; }
		if ((p - trail[o.step]).sqrMagnitude < Every * Every || all.Any(x => x != o && !x.done && !x.gone && x.step > o.step)) return;
		trail.RemoveRange(o.step + 1, trail.Count - o.step - 1);
		trail.Add(p);
		o.step++;
		o.since = now;
	}

	public One[] Order() { return all.OrderBy(o => o.done ? 0 : o.gone ? 2 : 1).ThenBy(o => o.done ? o.ms : 0).ThenByDescending(o => o.step).ThenBy(o => o.since).ToArray(); }
}

[DefaultExecutionOrder(120)]
public class Run2Race : MonoBehaviour
{
	enum Phase { None, Wait, Count, Run, Done }

	class Result { public int id, ms; public string nick; }

	class Rival { public int id, ms; public Run2Replay run; public GhostPlayer body; public string nick; public Vector3 last; }

	static readonly Vector2 Mid = new Vector2(.5f, .5f), Top = new Vector2(.5f, 1f), TopLeft = new Vector2(0f, 1f);
	static Run2Race me;
	static bool coming, comingAlone;

	Phase phase;
	bool alone, ended, fell;
	float goAt, began, shoutUntil, leadAt, voteEnd;
	int slot, of, finalMs, frames, place, leader, voted;
	List<int> order = new List<int>();
	readonly List<Result> results = new List<Result>();
	readonly List<Rival> rivals = new List<Rival>();
	string[] maps = new string[0];
	int[] votes = new int[3];
	FirstPersonController fpc;
	Transform hud, page, stage;
	Text big, spot, shout, left;
	Text[] cards = new Text[0];
	RectTransform spin;
	string stood;
	readonly List<Texture2D> pictures = new List<Texture2D>();

	public static bool On { get { return me != null && me.phase != Phase.None; } }
	public static bool Busy { get { return me != null && me.phase == Phase.Done; } }
	public static bool Alone { get { return On && me.alone; } }
	public static int Ms { get { return me == null ? 0 : me.phase == Phase.Done ? me.finalMs : me.phase == Phase.Run ? me.Clock : 0; } }

	int Clock { get { return Mathf.Max(0, Mathf.RoundToInt((Time.unscaledTime - goAt) * 1000f)); } }

	public static void Coming(bool race) { coming = race; comingAlone = false; }

	public static void Finished()
	{
		if (me == null || me.phase != Phase.Run) return;
		me.finalMs = me.Clock;
		if (!me.alone) { Run2Online.SendRace("{\"k\":\"done\",\"ms\":" + me.finalMs + "}"); me.Podium(); return; }
		me.EndAlone(me.finalMs);
	}

	public static void Fell()
	{
		if (me == null || me.phase != Phase.Run) return;
		me.fell = true;
		me.finalMs = me.Clock;
		if (me.alone) { me.EndAlone(0); return; }
		Run2Online.SendRace("{\"k\":\"out\"}");
		me.Podium();
	}

	void EndAlone(int ms)
	{
		results.Clear();
		results.Add(new Result { id = 0, ms = ms, nick = Run2Online.MyNick });
		foreach (var r in rivals) results.Add(new Result { id = r.id, ms = r.ms, nick = r.nick });
		results.Sort((a, b) => (a.ms > 0 ? a.ms : int.MaxValue).CompareTo(b.ms > 0 ? b.ms : int.MaxValue));
		ended = true;
		Podium();
	}

	void Awake()
	{
		me = this;
		coming = comingAlone = hosting = false;
		SceneManager.sceneLoaded += OnScene;
	}

	void OnDestroy() { SceneManager.sceneLoaded -= OnScene; }

	void OnScene(Scene s, LoadSceneMode m)
	{
		if (m == LoadSceneMode.Additive) return;
		Clean();
		if (coming && s.name == "GameScene" && Run2Maps.Active)
		{
			phase = Phase.Wait;
			alone = comingAlone;
			began = Time.unscaledTime;
			if (alone) StartCoroutine(FindRivals());
		}
		coming = comingAlone = false;
	}

	void Clean()
	{
		StopAllCoroutines();
		phase = Phase.None;
		alone = ended = fell = false;
		frames = place = leader = finalMs = 0;
		voted = -1;
		order.Clear();
		results.Clear();
		foreach (var r in rivals) if (r.body != null) Destroy(r.body.gameObject);
		rivals.Clear();
		maps = new string[0];
		votes = new int[3];
		fpc = null;
		Shut(ref hud);
		Shut(ref page);
		Shut(ref stage);
		stood = null;
		foreach (var t in pictures) Destroy(t);
		pictures.Clear();
	}

	static void Shut(ref Transform t) { if (t != null) Destroy(t.gameObject); t = null; }

	public static string[] Pick(int kind, int n, string not)
	{
		string key = "run2_race_used_" + kind;
		var all = Run2Maps.List(kind).Where(m => m != not && m != "Graybox" && !Run2Far.Is(m)).ToList();
		var used = PlayerPrefs.GetString(key, "").Split(',').ToList();
		var fresh = all.Where(m => !used.Contains(m)).ToList();
		if (fresh.Count < n) { PlayerPrefs.SetString(key, ""); fresh = all; }
		return fresh.OrderBy(m => UnityEngine.Random.value).Take(n).ToArray();
	}

	static void Use(int kind, string map)
	{
		string key = "run2_race_used_" + kind, was = PlayerPrefs.GetString(key, "");
		PlayerPrefs.SetString(key, was == "" ? map : was + "," + map);
	}

	static int KindOf(string map) { return Enumerable.Range(0, Run2Maps.Kinds.Length).FirstOrDefault(k => Run2Maps.List(k).Contains(map)); }

	public static void StartAlone(int kind)
	{
		if (Run2Room.In || Run2Room.Trying) { Run2Settings.Say("In a private room, start races from the room page"); return; }
		var m = Pick(kind, 1, Run2Maps.Current);
		if (m.Length == 0) return;
		Use(kind, m[0]);
		HideMenu();
		coming = comingAlone = true;
		Run2Maps.Play(m[0]);
	}

	static bool hosting, started, over;
	static float hostGo, deadline, firstDone, closing, nextPlaces, hostVoteEnd, votable;
	static int hostKind;
	static string hostMap;
	static Run2RaceOrder run;
	static string[] hostMaps = new string[0];
	static readonly Dictionary<int, int> hostVotes = new Dictionary<int, int>();

	public static void StartWithFriends(int kind) { var m = Pick(kind, 1, Run2Maps.Current); if (m.Length > 0) HostStart(m[0]); }

	static void HostStart(string map)
	{
		if (!Run2Room.IsHost || !Run2Room.In) return;
		hostKind = KindOf(map);
		hostMap = map;
		Use(hostKind, map);
		Run2Room.StartRace(map);
		hosting = true;
		started = over = false;
		firstDone = closing = 0f;
		deadline = Time.unscaledTime + 25f;
		run = new Run2RaceOrder();
		hostVotes.Clear();
	}

	public static void HostStop() { hosting = false; }

	public static void Moved(int id, Vector3 p)
	{
		if (!hosting || over || !started || Time.unscaledTime < hostGo || run.all.All(o => o.id != id)) return;
		run.Move(id, p, Time.unscaledTime);
	}

	public static void Serve(int id, JSONObject d)
	{
		if (!hosting || !started) return;
		string k = Run2Online.Str(d, "k");
		if (k == "done" && !over)
		{
			var o = run.all.FirstOrDefault(x => x.id == id);
			int real = Mathf.RoundToInt((Time.unscaledTime - hostGo) * 1000f), ms = (int)Run2Online.Num(d, "ms", 0f);
			if (o == null || o.done || o.gone || real < 1000) return;
			o.done = true;
			o.ms = Mathf.Abs(ms - real) < 3000 ? ms : real;
			if (firstDone == 0f) firstDone = Time.unscaledTime;
			Run2Room.TellRace(0, "{\"k\":\"done\",\"id\":" + id + ",\"ms\":" + o.ms + "}");
		}
		else if (k == "out" && !over)
		{
			var o = run.all.FirstOrDefault(x => x.id == id);
			if (o == null || o.done || o.gone || Time.unscaledTime < hostGo) return;
			o.gone = true;
			Run2Room.TellRace(0, "{\"k\":\"out\",\"id\":" + id + "}");
		}
		else if (k == "vote" && over)
		{
			int n = (int)Run2Online.Num(d, "n", -1f);
			if (n < 0 || n >= hostMaps.Length) return;
			hostVotes[id] = n;
			Run2Room.TellRace(0, "{\"k\":\"votes\",\"v\":[" + string.Join(",", Enumerable.Range(0, hostMaps.Length).Select(i => "" + hostVotes.Values.Count(v => v == i)).ToArray()) + "]}");
		}
	}

	static void HostTick()
	{
		if (!Run2Room.IsHost || !Run2Room.In) { hosting = false; return; }
		float now = Time.unscaledTime;
		var here = Run2Room.OnMap;
		if (here.Length == 0) return;
		if (!started)
		{
			if (here.Length < Run2Room.Seats.Count && now < deadline) return;
			started = true;
			hostGo = now + 4.2f;
			for (int i = 0; i < here.Length; i++) Send(here[i], i, here.Length, now);
			return;
		}
		if (over)
		{
			if (now > hostVoteEnd || now > votable && here.All(hostVotes.ContainsKey)) HostNext();
			return;
		}
		foreach (int id in here) if (run.all.All(o => o.id != id)) Send(id, 0, 1, now);
		if (now < hostGo) return;
		if (now >= nextPlaces)
		{
			nextPlaces = now + .3f;
			Run2Room.TellRace(0, "{\"k\":\"places\",\"o\":[" + string.Join(",", run.Order().Where(o => o.done || here.Contains(o.id)).Select(o => "" + o.id).ToArray()) + "]}", true);
		}
		bool close = run.all.Count(o => o.done) >= 3 || run.all.Where(o => here.Contains(o.id)).All(o => o.done || o.gone);
		if (!close) closing = 0f;
		else if (closing == 0f) closing = now;
		if (!(close && now > closing + 1.5f) && !(firstDone > 0f && now > firstDone + 300f)) return;
		over = true;
		hostMaps = Pick(hostKind, 3, hostMap);
		hostVoteEnd = now + 20f;
		votable = now + 3f;
		Run2Room.TellRace(0, "{\"k\":\"end\",\"o\":[" + string.Join(",", run.Order().Where(o => o.done || here.Contains(o.id)).Select(o => "{\"id\":" + o.id + ",\"ms\":" + (o.done ? o.ms : 0) + "}").ToArray())
			+ "],\"maps\":[" + string.Join(",", hostMaps.Select(m => Run2Online.Q(m)).ToArray()) + "],\"in\":20}");
	}

	static void Send(int id, int slot, int of, float now)
	{
		run.Get(id);
		int ms = Mathf.RoundToInt((hostGo - now) * 1000f) - Mathf.Clamp(Run2Room.PingOf(id), 0, 1000) / 2;
		Run2Room.TellRace(id, "{\"k\":\"count\",\"in\":" + ms + ",\"slot\":" + slot + ",\"of\":" + of + "}");
	}

	static void HostNext()
	{
		if (!hosting || !over || hostMaps.Length == 0) return;
		int most = Enumerable.Range(0, hostMaps.Length).Max(i => hostVotes.Values.Count(v => v == i));
		var best = Enumerable.Range(0, hostMaps.Length).Where(i => hostVotes.Values.Count(v => v == i) == most).ToArray();
		HostStart(hostMaps[best[UnityEngine.Random.Range(0, best.Length)]]);
	}

	static void HostEnd() { Run2Room.TellRace(0, "{\"k\":\"over\"}"); hosting = false; }

	public static void Hear(JSONObject d)
	{
		if (me == null || me.phase == Phase.None || me.alone) return;
		switch (Run2Online.Str(d, "k"))
		{
			case "count":
				if (me.phase != Phase.Wait) break;
				me.slot = (int)Run2Online.Num(d, "slot", 0f);
				me.of = Mathf.Clamp((int)Run2Online.Num(d, "of", 1f), 1, Run2Room.Most);
				me.Count(Run2Online.Num(d, "in", 0f) / 1000f);
				break;
			case "places":
				if (d["o"] != null && d["o"].list != null) me.Places(d["o"].list.Select(x => (int)x.n).ToList());
				break;
			case "done":
				int id = (int)Run2Online.Num(d, "id", 0f), ms = (int)Run2Online.Num(d, "ms", 0f);
				if (me.results.Any(r => r.id == id)) break;
				me.results.Add(new Result { id = id, ms = ms, nick = NickOf(id) });
				me.results.Sort((a, b) => a.ms.CompareTo(b.ms));
				Run2BhopHud.Won(NickOf(id), ms / 1000f);
				if (me.phase == Phase.Done) me.Page();
				else me.Shout(NickOf(id).ToUpperInvariant() + " FINISHED " + Nth(me.results.Count));
				break;
			case "out":
				int lost = (int)Run2Online.Num(d, "id", 0f);
				if (lost != MyId) me.Shout(NickOf(lost).ToUpperInvariant() + " IS OUT");
				break;
			case "end":
				if (d["o"] == null || d["o"].list == null) break;
				me.results.Clear();
				foreach (var o in d["o"].list.Take(Run2Room.Most)) me.results.Add(new Result { id = (int)Run2Online.Num(o, "id", 0f), ms = (int)Run2Online.Num(o, "ms", 0f), nick = NickOf((int)Run2Online.Num(o, "id", 0f)) });
				me.maps = d["maps"] == null || d["maps"].list == null ? new string[0] : d["maps"].list.Where(x => x.IsString).Select(x => Run2Online.Clean(x.str, 60)).Take(3).ToArray();
				me.votes = new int[3];
				me.voteEnd = Time.unscaledTime + Run2Online.Num(d, "in", 20f);
				me.ended = true;
				if (me.phase != Phase.Done) me.Podium(); else me.Page();
				break;
			case "votes":
				if (d["v"] == null || d["v"].list == null) break;
				for (int i = 0; i < me.votes.Length && i < d["v"].list.Count; i++) me.votes[i] = (int)d["v"].list[i].n;
				me.Cards();
				break;
			case "over":
				bool held = me.phase != Phase.Run;
				me.Clean();
				if (held) Run2Hold.Off();
				Run2Settings.Say("The host ended the races");
				break;
		}
	}

	static string NickOf(int id)
	{
		if (me.alone) { var r = me.rivals.FirstOrDefault(x => x.id == id); return r != null ? r.nick : Run2Online.MyNick; }
		var s = Run2Room.Seats.FirstOrDefault(x => x.id == id);
		return s != null ? s.nick : "Player";
	}

	static int MyId { get { int n; return me.alone ? 0 : int.TryParse(Run2Online.MyId, out n) ? n : -1; } }

	public static string Nth(int n) { return n + (n % 100 / 10 == 1 ? "th" : n % 10 == 1 ? "st" : n % 10 == 2 ? "nd" : n % 10 == 3 ? "rd" : "th"); }

	void Update()
	{
		if (hosting) HostTick();
		if (phase == Phase.None || SceneManager.GetActiveScene().name != "GameScene") return;
		if (fpc == null) fpc = FindObjectOfType<FirstPersonController>(true);
		if (fpc == null || ++frames < 4) return;
		if (phase != Phase.Run && fpc.enabled) { Run2Hold.On(); if (phase == Phase.Count) Line(); }
		if (phase == Phase.Done) { Slow(); return; }
		if (hud == null) Hud();
		float now = Time.unscaledTime;
		if (phase == Phase.Wait) { shout.text = alone ? "Getting the race ready..." : "WAITING FOR PLAYERS"; return; }
		if (phase == Phase.Count)
		{
			float to = goAt - now;
			big.text = to > 3f ? "" : Mathf.CeilToInt(Mathf.Max(to, .01f)).ToString();
			big.transform.localScale = Vector3.one * (1f + .35f * Mathf.Repeat(to, 1f));
			if (to > 0f) return;
			phase = Phase.Run;
			Run2Hold.Off();
			Line();
			big.text = "GO!";
			big.transform.localScale = Vector3.one;
			leadAt = now + 3f;
		}
		if (now > goAt + .9f) big.text = "";
		if (now > shoutUntil) shout.text = "";
		if (alone) Rivals();
	}

	void Count(float wait)
	{
		goAt = Time.unscaledTime + wait;
		phase = Phase.Count;
		if (hud != null) shout.text = "";
		if (fpc != null && !fpc.enabled) Line();
	}

	void Line()
	{
		var start = FindObjectOfType<BaslangicKutu>();
		if (start == null || fpc == null) return;
		Vector3 from = start.transform.position + Vector3.up * .2f, way = start.transform.right * (slot - (of - 1) / 2f) * 1.3f;
		for (float k = 1f; k > .1f; k -= .2f)
		{
			Vector3 at = from + way * k;
			if (Physics.Raycast(from, way, way.magnitude * k + .6f, ~(1 << 2 | 1 << fpc.gameObject.layer), QueryTriggerInteraction.Ignore)) continue;
			if (!Physics.Raycast(at, Vector3.down, 2.2f, ~(1 << 2 | 1 << fpc.gameObject.layer), QueryTriggerInteraction.Ignore)) continue;
			fpc.transform.position = at;
			return;
		}
	}

	void Places(List<int> now)
	{
		if (phase != Phase.Run || hud == null || now.Count == 0) return;
		int mine = now.IndexOf(MyId) + 1;
		order = now;
		spot.text = mine == 0 ? "" : Nth(mine) + " <size=44>/ " + now.Count + "</size>";
		if (mine != place && mine > 0) { place = mine; spot.transform.localScale = Vector3.one * 1.25f; }
		if (leader != 0 || leadAt > 0f) if (now[0] != leader && Time.unscaledTime > leadAt && now.Count > 1)
		{
			if (leader != 0 || alone) Shout(now[0] == MyId ? "YOU TAKE THE LEAD" : NickOf(now[0]).ToUpperInvariant() + " TAKES THE LEAD");
		}
		leader = now[0];
	}

	void Shout(string s) { if (hud == null) return; shout.text = s; shoutUntil = Time.unscaledTime + 2.2f; }

	void LateUpdate() { if (spot != null) spot.transform.localScale = Vector3.MoveTowards(spot.transform.localScale, Vector3.one, Time.unscaledDeltaTime); }

	void Hud()
	{
		hud = Run2Menu.NewCanvas("Run2 race", 4);
		hud.GetComponent<GraphicRaycaster>().enabled = false;
		big = Big("count", Mid, new Vector2(0f, 60f), 300, TextAnchor.MiddleCenter);
		shout = Big("shout", Top, new Vector2(0f, -420f), 56, TextAnchor.MiddleCenter);
		spot = Big("place", Vector2.zero, new Vector2(330f, 130f), 110, TextAnchor.MiddleLeft);
	}

	Text Big(string name, Vector2 side, Vector2 at, int size, TextAnchor how)
	{
		var t = Run2Menu.Words(Run2Menu.Rect(name, hud, side, side, at, new Vector2(how == TextAnchor.MiddleLeft ? 560f : 1700f, 340f), Mid), "", size, how, Color.white);
		t.fontStyle = FontStyle.Bold;
		t.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(3f, -3f);
		return t;
	}

	Run2RaceOrder soloRun;
	float nextPlace;

	IEnumerator FindRivals()
	{
		soloRun = new Run2RaceOrder();
		slot = 0;
		of = 1;
		float end = Time.unscaledTime + 12f;
		while (Time.unscaledTime < end && Run2Online.Scores.Count == 0) yield return null;
		var pool = Run2Online.Scores.Take(60).Where(s => !string.IsNullOrEmpty(s.demo) && s.seconds > 0f && s.nick != Run2Online.MyNick).OrderBy(s => UnityEngine.Random.value).Take(9).ToList();
		end = Time.unscaledTime + 8f;
		while (pool.Count > 0 && rivals.Count < 3 && Time.unscaledTime < end)
		{
			var s = pool.FirstOrDefault(x => Run2Spectate.Ready(x));
			if (s == null) { yield return new WaitForSecondsRealtime(.1f); continue; }
			pool.Remove(s);
			Run2Replay got = null;
			yield return Run2Spectate.Get(s, r => got = r);
			if (got != null) Add(s.nick, Mathf.RoundToInt(s.seconds * 1000f), got);
		}
		var own = rivals.Count == 0 ? Run2Ghost.Best() : null;
		if (own != null) Add("Your best run", Run2Ghost.BestMs, own);
		while (fpc == null || frames < 6) yield return null;
		Count(3.4f);
		if (rivals.Count == 0) Run2Settings.Say("No recorded runs here yet, so this one is against the clock");
	}

	void Add(string nick, int ms, Run2Replay run) { rivals.Add(new Rival { id = rivals.Count + 1, nick = nick, ms = ms, run = run }); }

	void Rivals()
	{
		float t = Time.unscaledTime - goAt;
		bool count = Time.unscaledTime >= nextPlace;
		foreach (var r in rivals)
		{
			Vector3 p;
			float yaw, pitch;
			r.run.At(t, out p, out yaw, out pitch);
			if (r.body == null) r.body = Run2Ghost.Copy(r.nick);
			if (r.body != null)
			{
				bool see = (p - fpc.transform.position).sqrMagnitude > 3.2f && t * 1000f < r.ms + 1500f;
				if (r.body.gameObject.activeSelf != see) { r.body.gameObject.SetActive(see); r.last = p; }
				r.body.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, yaw, 0f));
				r.body.targetPos = r.body.lastPos = p;
				r.body.d_position = p - r.last;
				if (r.body.txtNick != null && Run2Look.Names == 0 && r.body.txtNick.text != r.nick) r.body.txtNick.text = r.nick;
				r.last = p;
			}
			if (!count) continue;
			soloRun.Move(r.id, p, Time.unscaledTime);
			var o = soloRun.Get(r.id);
			if (!o.done && t * 1000f >= r.ms) { o.done = true; o.ms = r.ms; Shout(r.nick.ToUpperInvariant() + " FINISHED"); }
		}
		if (!count) return;
		nextPlace = Time.unscaledTime + .1f;
		soloRun.Move(0, fpc.transform.position, Time.unscaledTime);
		Places(soloRun.Order().Select(o => o.id).ToList());
		if (soloRun.all.Count(o => o.id != 0 && o.done) >= 3) { finalMs = Clock; EndAlone(0); }
	}

	void Podium()
	{
		phase = Phase.Done;
		Shut(ref hud);
		foreach (var r in rivals) if (r.body != null) Destroy(r.body.gameObject);
		Run2Emotes.Do(0);
		Run2Settings.Shut();
		stage = new GameObject("Run2 podium").transform;
		stage.position = new Vector3(0f, 1000f, 0f);
		var cam = new GameObject("eye").AddComponent<Camera>();
		cam.transform.SetParent(stage, false);
		cam.transform.localPosition = new Vector3(2.35f, 2.05f, -7.2f);
		cam.fieldOfView = 48f;
		cam.depth = 90f;
		cam.farClipPlane = 200f;
		cam.clearFlags = CameraClearFlags.Skybox;
		var dark = new Material(Shader.Find("Legacy Shaders/Diffuse")) { color = new Color(.13f, .13f, .13f) };
		for (int i = 0; i < 3; i++) Block(new Vector3(Side[i], High[i] / 2f, 0f), new Vector3(1.5f, High[i], 1.5f), dark);
		Block(new Vector3(0f, -.1f, 0f), new Vector3(9f, .2f, 6f), dark);
		for (int i = 0; i < 3; i++) Letters("" + (i + 1), new Vector3(Side[i], High[i] / 2f, -.77f), .09f);
		Page();
	}

	static readonly float[] Side = { 0f, -1.6f, 1.6f }, High = { 1.15f, .8f, .55f };

	void Block(Vector3 at, Vector3 size, Material m)
	{
		var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
		Destroy(b.GetComponent<Collider>());
		b.transform.SetParent(stage, false);
		b.transform.localPosition = at;
		b.transform.localScale = size;
		b.GetComponent<Renderer>().sharedMaterial = m;
	}

	TextMesh Letters(string s, Vector3 at, float size)
	{
		var t = new GameObject("words " + s).AddComponent<TextMesh>();
		t.transform.SetParent(stage, false);
		t.transform.localPosition = at;
		t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
		t.GetComponent<MeshRenderer>().sharedMaterial = t.font.material;
		t.fontSize = 72;
		t.characterSize = size;
		t.anchor = TextAnchor.MiddleCenter;
		t.fontStyle = FontStyle.Bold;
		t.text = Run2Words.T(s);
		return t;
	}

	void Stand()
	{
		var three = results.Where(r => r.ms > 0).Take(3).ToArray();
		string sign = string.Join(",", three.Select(r => "" + r.id).ToArray());
		if (sign == stood) return;
		stood = sign;
		foreach (Transform t in stage) if (t.name.StartsWith("winner")) Destroy(t.gameObject);
		var net = FindObjectOfType<GameNetwork>();
		var from = net == null || net.playerPrefab == null ? null : net.playerPrefab.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "ybot_lod");
		if (from == null) return;
		for (int i = 0; i < three.Length; i++)
		{
			var r = three[i];
			bool mine = r.id == MyId;
			var o = mine || alone ? null : Run2Online.Named(r.nick);
			var holder = new GameObject("winner " + (i + 1)).transform;
			holder.SetParent(stage, false);
			holder.localPosition = new Vector3(Side[i], High[i], 0f);
			holder.localRotation = Quaternion.Euler(0f, 180f, 0f);
			var y = Instantiate(from.gameObject, holder, false).transform;
			y.gameObject.SetActive(true);
			var place = y.localPosition;
			foreach (var c in y.GetComponentsInChildren<Collider>(true)) Destroy(c);
			foreach (var b in y.GetComponentsInChildren<Renderer>(true)) if (!(b is SkinnedMeshRenderer) || b.name.StartsWith("Alpha_")) b.enabled = false;
			foreach (var c in y.GetComponentsInChildren<Canvas>(true)) c.enabled = false;
			y.localPosition = Vector3.zero;
			Run2Players.Soldier(y);
			var hips = y.Find("Armature/mixamorig:Hips");
			var own = mine ? Run2Custom.Cape : o != null && !Run2Look.HideCustom ? o.ownCape : null;
			int cape = mine ? Run2Look.Cape : o != null ? o.cape : 0, effect = mine ? Run2Look.Effect : o != null ? o.effect : 0;
			if (hips != null) { Run2Players.Cloak(hips, cape, own); Run2Players.Sparkle(hips, effect - 1); }
			var moves = y.GetComponent<Animator>();
			if (moves != null) { moves.SetBool("isIdle", true); moves.SetBool("isRunning", false); moves.SetBool("isJumping", false); }
			int dance = mine ? Run2Look.WinDance : o != null ? o.dance : (r.id * 3 + r.ms) % Run2Emotes.Dances;
			Run2Poser.Play(y, Run2Emotes.Dance + dance);
			var name = Letters(r.nick, new Vector3(Side[i], High[i] + 2.12f, 0f), .035f);
			name.name = "winner name";
		}
	}

	void Slow()
	{
		if (spin != null) spin.Rotate(0f, 0f, -220f * Time.unscaledDeltaTime);
		if (left != null) left.text = "NEXT MAP   " + Mathf.CeilToInt(Mathf.Max(0f, voteEnd - Time.unscaledTime));
	}

	static string Time3(int ms) { return (ms / 60000).ToString("00") + ":" + (ms / 1000 % 60).ToString("00") + "." + (ms % 1000).ToString("000"); }

	void Page()
	{
		Stand();
		Shut(ref page);
		left = null;
		spin = null;
		cards = new Text[0];
		page = Run2Menu.NewCanvas("Run2 race page", 60);
		var p = Run2Menu.Box("panel", page, new Vector2(1f, 0f), Vector2.one, Vector2.zero, new Vector2(900f, 0f), new Vector2(1f, .5f), new Color(.05f, .05f, .05f, .9f));
		Put(p, Run2Settings.Nice(Run2Maps.Current).ToUpperInvariant(), 0f, -36f, 840f, 80f, 62, TextAnchor.MiddleCenter, Color.white).fontStyle = FontStyle.Bold;
		int mine = results.FindIndex(r => r.id == MyId);
		string how = mine >= 0 && results[mine].ms > 0 ? "You finished the race in " + Nth(mine + 1) + " place!" : fell ? "You were knocked out" : ended ? "The podium filled up before you finished" : "You finished the race!";
		Put(p, how, 0f, -122f, 840f, 50f, 38, TextAnchor.MiddleCenter, Run2Menu.Pale);
		float y = -196f;
		for (int i = 0; i < results.Count; i++, y -= 56f)
		{
			var r = results[i];
			bool me1 = r.id == MyId;
			var o = me1 || alone ? null : Run2Online.Named(r.nick);
			var row = Run2Menu.Box("row " + r.nick, p, Top, Top, new Vector2(0f, y), new Vector2(840f, 52f), Top, new Color(1f, 1f, 1f, me1 ? .22f : .07f));
			var box = Run2Menu.Box("place", row, TopLeft, TopLeft, Vector2.zero, new Vector2(64f, 52f), TopLeft, i == 0 && r.ms > 0 ? Color.white : new Color(1f, 1f, 1f, i < 3 && r.ms > 0 ? .3f : .12f));
			Run2Menu.Words(box, "" + (i + 1), 30, TextAnchor.MiddleCenter, i == 0 && r.ms > 0 ? Run2Menu.Ink : Color.white).fontStyle = FontStyle.Bold;
			var face = Run2Custom.FaceOf(r.nick, me1 ? Run2Look.Avatar : o != null ? o.avatar : -1, me1);
			if (face != null) Run2Menu.Box("face", row, TopLeft, TopLeft, new Vector2(74f, -4f), new Vector2(44f, 44f), TopLeft, Color.white).GetComponent<Image>().sprite = face;
			Run2Menu.Words(Run2Menu.Rect("nick", row, TopLeft, TopLeft, new Vector2(132f, 0f), new Vector2(440f, 52f), TopLeft), r.nick, 30, TextAnchor.MiddleLeft, Color.white);
			Run2Menu.Words(Run2Menu.Rect("time", row, Vector2.one, Vector2.one, new Vector2(-18f, 0f), new Vector2(240f, 52f), Vector2.one), r.ms > 0 ? Time3(r.ms) : "-", 30, TextAnchor.MiddleRight, r.ms > 0 ? Color.white : Run2Menu.Sub);
		}
		if (!ended)
		{
			Put(p, "Waiting for all players", 0f, y - 16f, 840f, 50f, 34, TextAnchor.MiddleCenter, Run2Menu.Sub);
			spin = Run2Menu.Rect("turning", p, Top, Top, new Vector2(0f, y - 110f), Vector2.one, Mid);
			for (int i = 0; i < 8; i++)
			{
				var d = Run2Menu.Box("dot", spin, Mid, Mid, Quaternion.Euler(0f, 0f, 45f * i) * Vector3.up * 28f, new Vector2(12f, 12f), Mid, new Color(1f, 1f, 1f, 1f - i * .11f));
				d.GetComponent<Image>().sprite = Run2BhopHud.Circle;
			}
		}
		else if (!alone && maps.Length > 0)
		{
			left = Run2Menu.Words(Run2Menu.Rect("left", p, new Vector2(.5f, 0f), new Vector2(.5f, 0f), new Vector2(0f, 376f), new Vector2(840f, 44f), new Vector2(.5f, 0f)), "", 32, TextAnchor.MiddleCenter, Color.white);
			left.fontStyle = FontStyle.Bold;
			cards = new Text[maps.Length];
			for (int i = 0; i < maps.Length; i++) Card(p, i);
			Cards();
		}
		bool host = !alone && Run2Room.IsHost;
		if (alone) { Button(p, "MAIN MENU", -215f, false, Home); Button(p, "NEXT RACE", 215f, true, () => StartAlone(Mathf.Max(0, Run2Maps.Kind))); }
		else if (host && ended) { Button(p, "STOP RACING", -215f, false, HostEnd); Button(p, "START NOW", 215f, true, HostNext); }
		else Button(p, "MAIN MENU", 0f, false, Home);
	}

	static void Home() { SceneManager.LoadScene("MenuScene"); }

	void Card(Transform p, int i)
	{
		var low = new Vector2(.5f, 0f);
		var c = Run2Menu.Box("vote " + maps[i], p, low, low, new Vector2((i - (maps.Length - 1) / 2f) * 284f, 150f), new Vector2(272f, 216f), low, new Color(.16f, .16f, .16f, 1f));
		string file = Path.Combine(Application.streamingAssetsPath, "bhop", "thumbs", maps[i] + ".jpg");
		if (maps[i].All(ch => char.IsLetterOrDigit(ch) || ch == '-' || ch == '_') && File.Exists(file))
		{
			var pic = new Texture2D(2, 2, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp };
			pic.LoadImage(File.ReadAllBytes(file), true);
			pictures.Add(pic);
			var raw = Run2Menu.Rect("picture", c, Top, Top, new Vector2(0f, -6f), new Vector2(260f, 150f), Top).gameObject.AddComponent<RawImage>();
			raw.texture = pic;
			raw.raycastTarget = false;
			float shape = (float)pic.width / pic.height, want = 260f / 150f;
			raw.uvRect = shape > want ? new Rect(.5f - want / shape / 2f, 0f, want / shape, 1f) : new Rect(0f, .5f - shape / want / 2f, 1f, shape / want);
		}
		cards[i] = Run2Menu.Words(Run2Menu.Rect("name", c, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 58f), new Vector2(.5f, 0f)), "", 23, TextAnchor.MiddleCenter, Color.white);
		int n = i;
		Run2Menu.Click(c.gameObject.AddComponent<Button>(), () => { voted = n; Run2Online.SendRace("{\"k\":\"vote\",\"n\":" + n + "}"); Cards(); });
	}

	void Cards()
	{
		for (int i = 0; i < cards.Length; i++)
		{
			if (cards[i] == null) continue;
			cards[i].text = Run2Settings.Nice(maps[i]).Replace('-', ' ') + "\n<b>" + votes[i] + (votes[i] == 1 ? " vote" : " votes") + "</b>";
			cards[i].color = voted == i ? Run2Menu.Ink : Color.white;
			cards[i].transform.parent.parent.GetComponent<Image>().color = voted == i ? Color.white : new Color(.16f, .16f, .16f, 1f);
		}
	}

	static Text Put(Transform on, string s, float x, float y, float w, float h, int size, TextAnchor side, Color c)
	{
		return Run2Menu.Words(Run2Menu.Rect("words", on, Top, Top, new Vector2(x, y), new Vector2(w, h), Top), s, size, side, c);
	}

	static void Button(Transform on, string words, float x, bool bright, Action click)
	{
		var low = new Vector2(.5f, 0f);
		var b = Run2Menu.Round("press " + words, on, low, low, new Vector2(x, 36f), new Vector2(410f, 88f), low, bright ? Color.white : Run2Menu.Grey);
		Run2Menu.Words(b, words, 36, TextAnchor.MiddleCenter, bright ? Run2Menu.Ink : Color.white).fontStyle = FontStyle.Bold;
		Run2Menu.Click(b.gameObject.AddComponent<Button>(), click);
	}

	static Transform menu;

	static void HideMenu() { Shut(ref menu); }

	public static void Menu()
	{
		if (menu != null) return;
		if (Run2Room.In && Run2Room.IsHost) { Run2RoomPage.Show(); return; }
		menu = Run2Menu.NewCanvas("Run2 race menu", 71);
		var back = Run2Menu.Box("back", menu, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Mid, new Color(.03f, .03f, .03f, .97f));
		Say(back, "RACE", 360f, 80).fontStyle = FontStyle.Bold;
		Say(back, "A random map against the recorded runs of up to three players.\nTo race friends, make a private room.", 230f, 34);
		Choose(back, "SPEEDRUN", -260f, 20f, () => StartAlone(0));
		Choose(back, "SURF", 260f, 20f, () => StartAlone(2));
		Choose(back, "PRIVATE ROOM", -260f, -150f, () => { HideMenu(); Run2RoomPage.Show(); });
		Choose(back, "BACK", 260f, -150f, HideMenu);
	}

	static Text Say(Transform on, string s, float y, int size) { return Run2Menu.Words(Run2Menu.Rect("words", on, Mid, Mid, new Vector2(0f, y), new Vector2(1600f, 120f), Mid), s, size, TextAnchor.MiddleCenter, Color.white); }

	static void Choose(Transform on, string words, float x, float y, Action click)
	{
		bool bright = y > 0f;
		var b = Run2Menu.Round("press " + words, on, Mid, Mid, new Vector2(x, y), new Vector2(480f, 130f), Mid, bright ? Color.white : Run2Menu.Grey);
		Run2Menu.Words(b, words, 42, TextAnchor.MiddleCenter, bright ? Run2Menu.Ink : Color.white).fontStyle = FontStyle.Bold;
		Run2Menu.Click(b.gameObject.AddComponent<Button>(), click);
	}
}
