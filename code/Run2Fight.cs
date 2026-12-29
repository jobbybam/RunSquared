using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(130)]
public class Run2Fight : MonoBehaviour
{
	public const string Name = "Industrial";
	const int Body = 1, Head = 2, Legs = 3, Blade = 4, FirstBot = 101, MostBots = 8;
	const float Wait = 3f;
	static readonly int[] Damage = { 0, 30, 100, 20, 100 }, BotDamage = { 0, 16, 40, 10, 100 };
	static readonly string[] Skills = { "EASY", "NORMAL", "HARD" };
	static readonly string[] BotNames = { "Bot Rusty", "Bot Crane", "Bot Diesel", "Bot Cargo", "Bot Barrel", "Bot Pallet", "Bot Gasket", "Bot Forklift" };

	class Fighter
	{
		public int id, hp = 100, kills, deaths;
		public string nick = "";
		public bool alive;
		public float back, safe, bullets = 12f, bulletsAt, stabAt;
		public bool Bot { get { return id >= FirstBot; } }
	}

	class Streak { public LineRenderer line; public Transform spark; public float until; }

	static readonly Vector2 Mid = new Vector2(.5f, .5f), Top = new Vector2(.5f, 1f);
	static Run2Fight me;

	readonly Dictionary<int, Fighter> all = new Dictionary<int, Fighter>();
	readonly Dictionary<int, Vector3> lastAt = new Dictionary<int, Vector3>();
	readonly Dictionary<int, float> speeds = new Dictionary<int, float>();
	readonly List<Streak> streaks = new List<Streak>();
	readonly Queue<GameObject> holes = new Queue<GameObject>();
	readonly List<KeyValuePair<string, float>> feed = new List<KeyValuePair<string, float>>();
	readonly RaycastHit[] hits = new RaycastHit[24];
	readonly Image[] cross = new Image[4], mark = new Image[4];
	FirstPersonController fpc;
	GameScene game;
	bool ready, down, oldCross, asking;
	float stabAt;
	GameObject ammoBox;
	int skill, bots;
	float nextState, nextMoves, nextInfos, hurtAt = -9f, markUntil, backAt, speedAt, boardAt;
	string killer = "";
	Transform hud, page, board;
	Image red, bar;
	Text health, ammo, news, big, hint;
	AudioSource ear;
	AudioClip shot, tick, ding;
	Material lineMat, sparkMat, holeMat;

	public static bool Is(string map) { return map == Name; }

	public static bool On { get { return Run2Maps.Current == Name; } }

	public static bool Down { get { return On && me != null && me.down; } }

	public static bool Page { get { return me != null && me.page != null; } }

	public static int Skill { get { return me.skill; } }

	static int gunId = -1;

	public static int GunId { get { if (gunId < 0) { var g = Run2Knives.All.FirstOrDefault(k => k.kind == Run2Knives.Gun); gunId = g == null ? 1 : g.id; } return gunId; } }

	public static int Holds { get { return Run2Look.InHand; } }

	public static string Score { get { Fighter f; return me != null && me.all.TryGetValue(MyId, out f) ? f.kills + (f.kills == 1 ? " KILL" : " KILLS") : "0 KILLS"; } }

	public static string Leader { get { var f = me == null ? null : me.all.Values.OrderByDescending(x => x.kills).FirstOrDefault(); return f == null || f.kills == 0 ? "" : f.nick + " [" + f.kills + "]"; } }

	static bool Host { get { return !Run2Room.In || Run2Room.IsHost; } }

	static int MyId { get { int n; return !Run2Room.In ? 1 : int.TryParse(Run2Online.MyId, out n) ? n : -1; } }

	public static bool Dead(NetworkPlayerMp body)
	{
		if (!On || me == null) return false;
		foreach (var o in Run2Online.Others) if (o.Value.body == body) { Fighter f; return me.all.TryGetValue(o.Key, out f) && !f.alive; }
		return false;
	}

	void Awake()
	{
		me = this;
		bots = Mathf.Clamp(PlayerPrefs.GetInt("run2_bots", 3), 0, MostBots);
		skill = Mathf.Clamp(PlayerPrefs.GetInt("run2_bot_skill", 1), 0, 2);
		SceneManager.sceneLoaded += OnScene;
	}

	void OnDestroy() { SceneManager.sceneLoaded -= OnScene; }

	void OnScene(Scene s, LoadSceneMode m)
	{
		if (m == LoadSceneMode.Additive) return;
		if (ready) Physics.IgnoreLayerCollision(2, 2, oldCross);
		if (!On) Run2Yard.Leave();
		all.Clear();
		lastAt.Clear();
		speeds.Clear();
		streaks.Clear();
		holes.Clear();
		feed.Clear();
		ready = down = asking = false;
		fpc = null;
		hud = page = board = null;
		nextState = nextMoves = nextInfos = 0f;
		hurtAt = -9f;
	}

	void Begin()
	{
		fpc = FindObjectOfType<FirstPersonController>(true);
		game = FindObjectOfType<GameScene>();
		if (fpc == null || game == null) return;
		ready = true;
		oldCross = Physics.GetIgnoreLayerCollision(2, 2);
		Physics.IgnoreLayerCollision(2, 2, true);
		shot = Resources.Load<AudioClip>("Run2/m4/shoot");
		if (tick == null) { tick = Beep(1900f, .05f, 60f); ding = Beep(2700f, .16f, 24f); }
		if (ear == null) { ear = gameObject.AddComponent<AudioSource>(); ear.spatialBlend = 0f; ear.playOnAwake = false; }
		lineMat = new Material(Shader.Find("Legacy Shaders/Particles/Additive"));
		sparkMat = new Material(lineMat) { mainTexture = Resources.Load<Texture2D>("Run2/portals/glow") };
		holeMat = new Material(Shader.Find("Legacy Shaders/Particles/Alpha Blended")) { mainTexture = Run2BhopHud.Circle.texture };
		holeMat.SetColor("_TintColor", new Color(.02f, .02f, .02f, .5f));
		Hud();
		asking = true;
	}

	static AudioClip Beep(float pitch, float length, float fade)
	{
		int n = (int)(44100 * length);
		var d = new float[n];
		for (int i = 0; i < n; i++) { float t = i / 44100f; d[i] = Mathf.Sin(t * pitch * 2f * Mathf.PI) * Mathf.Exp(-t * fade) * .5f; }
		var c = AudioClip.Create("beep", n, 1, 44100, false);
		c.SetData(d, 0);
		return c;
	}

	static void Ask(string json) { if (Run2Room.In) Run2Online.SendFight(json); else Serve(1, new JSONObject(json)); }

	static void Tell(string json, bool loose = false) { if (Run2Room.In) Run2Room.TellFight(json, loose); else Hear(new JSONObject(json)); }

	static string P(Vector3 v) { return "\"x\":" + Run2Online.F(v.x) + ",\"y\":" + Run2Online.F(v.y) + ",\"z\":" + Run2Online.F(v.z); }

	static Vector3 P(JSONObject d) { return new Vector3(Run2Online.Num(d, "x", 0f), Run2Online.Num(d, "y", 0f), Run2Online.Num(d, "z", 0f)); }

	static int I(JSONObject d, string k) { return (int)Run2Online.Num(d, k, 0f); }

	public static bool Where(int id, out Vector3 at)
	{
		at = Vector3.zero;
		Fighter f;
		return me != null && me.all.TryGetValue(id, out f) && f.alive && me.Spot(id, out at);
	}

	bool Spot(int id, out Vector3 at)
	{
		at = Vector3.zero;
		if (id == MyId) { if (fpc == null) return false; at = fpc.transform.position; return true; }
		foreach (var b in Run2Bot.All) if (b.id == id) { at = b.Position; return true; }
		foreach (var o in Run2Online.Others) if (o.Key == id && o.Value.body != null) { at = o.Value.body.transform.position; return true; }
		return false;
	}

	public static float SpeedOf(int id) { float s; return me.speeds.TryGetValue(id, out s) ? s : 0f; }

	public static int NearestHuman(Vector3 from)
	{
		int best = 0;
		float near = 1e9f;
		foreach (var f in me.all.Values)
		{
			Vector3 at;
			if (f.Bot || !Where(f.id, out at)) continue;
			float d = (at - from).sqrMagnitude;
			if (d < near) { near = d; best = f.id; }
		}
		return best;
	}

	bool Solid(Vector3 from, Vector3 way, float far, out RaycastHit first)
	{
		int n = Physics.RaycastNonAlloc(from, way, hits, far, ~(1 << 2), QueryTriggerInteraction.Ignore);
		first = default(RaycastHit);
		float near = float.MaxValue;
		for (int i = 0; i < n; i++)
		{
			if (hits[i].distance >= near || hits[i].collider.GetComponentInParent<FirstPersonController>() != null || hits[i].collider.GetComponentInParent<NetworkPlayerMp>() != null) continue;
			near = hits[i].distance;
			first = hits[i];
		}
		return near < float.MaxValue;
	}

	public static bool Clear(Vector3 a, Vector3 b)
	{
		RaycastHit h;
		return !me.Solid(a, (b - a).normalized, Vector3.Distance(a, b), out h);
	}

	static float Near(Vector3 from, Vector3 way, Vector3 low, Vector3 high, out float along)
	{
		Vector3 up = high - low, w = from - low;
		float b = Vector3.Dot(way, up), c = up.sqrMagnitude, d = Vector3.Dot(way, w), e = Vector3.Dot(up, w), k = c - b * b;
		float s = k < 1e-5f ? 0f : Mathf.Clamp01((e - b * d) / k);
		along = Mathf.Max(0f, Vector3.Dot(low + up * s - from, way));
		return Vector3.Distance(from + way * along, low + up * Mathf.Clamp01(Vector3.Dot(from + way * along - low, up) / c));
	}

	int Hit(Vector3 from, Vector3 way, out int where, out Vector3 end, out RaycastHit wall)
	{
		float far = 400f;
		if (Solid(from, way, far, out wall)) far = wall.distance;
		int who = 0, mine = MyId;
		where = 0;
		foreach (var f in all.Values)
		{
			Vector3 at;
			if (f.id == mine || !Where(f.id, out at)) continue;
			Vector3 feet = at - Vector3.up * .74f;
			float along;
			int part = 0;
			if (Near(from, way, feet + Vector3.up * 1.6f, feet + Vector3.up * 1.68f, out along) < .17f && along < far) part = Head;
			else if (Near(from, way, feet + Vector3.up * .95f, feet + Vector3.up * 1.4f, out along) < .33f && along < far) part = Body;
			else if (Near(from, way, feet + Vector3.up * .15f, feet + Vector3.up * .8f, out along) < .26f && along < far) part = Legs;
			if (part == 0) continue;
			who = f.id;
			where = part;
			far = along;
		}
		end = from + way * far;
		if (who != 0) wall = default(RaycastHit);
		return who;
	}

	public static void Shot(Transform eye, Vector3 muzzle)
	{
		if (!On || me == null || !me.ready || me.down) return;
		Vector3 way = eye.forward, end;
		RaycastHit wall;
		int part, who = me.Hit(eye.position, way, out part, out end, out wall);
		me.Draw(muzzle, end, wall);
		Ask("{\"k\":\"shot\"," + P(end) + ",\"t\":" + who + ",\"h\":" + part + "}");
	}

	const float Reach = 2.5f, StabEvery = .4f;

	public static bool CanStab { get { return me != null && me.ready && !me.down && Time.time >= me.stabAt; } }

	public static void Stab(Transform eye)
	{
		if (!CanStab) return;
		me.stabAt = Time.time + StabEvery;
		int who = 0;
		float near = Reach;
		foreach (var f in me.all.Values)
		{
			Vector3 at;
			if (f.id == MyId || !Where(f.id, out at)) continue;
			float along, side = Near(eye.position, eye.forward, at - Vector3.up * .5f, at + Vector3.up * .9f, out along);
			float far = new Vector2(at.x - eye.position.x, at.z - eye.position.z).magnitude;
			if (side > .75f || along <= 0f || far > near || Mathf.Abs(at.y - eye.position.y) > 2.2f || !Clear(eye.position, at + Vector3.up * .5f)) continue;
			near = far;
			who = f.id;
		}
		if (who != 0) Ask("{\"k\":\"stab\",\"t\":" + who + "}");
	}

	public static void BotShot(Run2Bot b, Vector3 eye, Vector3 way, int target)
	{
		RaycastHit wall;
		Vector3 at, end = me.Solid(eye, way, 300f, out wall) ? wall.point : eye + way * 300f;
		if (target != 0 && Where(target, out at)) end = at + Vector3.up * .3f;
		Tell("{\"k\":\"shot\",\"id\":" + b.id + "," + P(end) + "}", true);
		if (target != 0) me.Hurt(target, b.id, UnityEngine.Random.value < .07f ? Head : UnityEngine.Random.value < .2f ? Legs : Body);
	}

	public static void Lost(Run2Bot b) { b.Place(me.Free(b.id)); }

	void Draw(Vector3 from, Vector3 to, RaycastHit wall)
	{
		var s = streaks.FirstOrDefault(x => x.line != null && !x.line.enabled);
		if (s == null)
		{
			var go = new GameObject("streak");
			s = new Streak { line = go.AddComponent<LineRenderer>(), spark = Quad(go.transform, sparkMat, .35f) };
			s.line.sharedMaterial = lineMat;
			s.line.positionCount = 2;
			s.line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
			s.line.startColor = new Color(1f, .8f, .45f, .05f);
			s.line.endColor = new Color(1f, .8f, .45f, .4f);
			s.line.startWidth = .012f;
			s.line.endWidth = .03f;
			streaks.Add(s);
		}
		s.until = Time.time + .05f;
		s.line.enabled = true;
		s.line.SetPosition(0, from);
		s.line.SetPosition(1, to);
		s.spark.gameObject.SetActive(wall.collider != null);
		if (wall.collider == null) return;
		s.spark.position = wall.point + wall.normal * .05f;
		if (Camera.main != null) s.spark.rotation = Camera.main.transform.rotation;
		var hole = holes.Count < 80 ? null : holes.Dequeue();
		if (hole == null) hole = Quad(null, holeMat, .07f).gameObject;
		hole.transform.SetPositionAndRotation(wall.point + wall.normal * .008f, Quaternion.LookRotation(-wall.normal));
		holes.Enqueue(hole);
	}

	static Transform Quad(Transform on, Material m, float size)
	{
		var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
		DestroyImmediate(q.GetComponent<Collider>());
		q.name = "mark";
		q.transform.SetParent(on, false);
		q.transform.localScale = Vector3.one * size;
		q.GetComponent<MeshRenderer>().sharedMaterial = m;
		return q.transform;
	}

	public static void Serve(int id, JSONObject d)
	{
		Fighter f;
		if (!On || me == null || !Host || !me.all.TryGetValue(id, out f) || !f.alive) return;
		string what = Run2Online.Str(d, "k");
		float now = Time.time;
		if (what == "stab")
		{
			Vector3 a, b;
			int to = I(d, "t");
			if (now < f.stabAt || to == id || !Where(id, out a) || !Where(to, out b) || Vector3.Distance(a, b) > Reach + 2.5f) return;
			f.stabAt = now + StabEvery * .75f;
			me.Hurt(to, id, Blade);
			return;
		}
		if (what != "shot") return;
		f.bullets = Mathf.Min(12f, f.bullets + (now - f.bulletsAt) * 12f);
		f.bulletsAt = now;
		if (f.bullets < 1f) return;
		f.bullets--;
		Tell("{\"k\":\"shot\",\"id\":" + id + "," + P(P(d)) + "}", true);
		int part = I(d, "h");
		if (part >= Body && part <= Legs && I(d, "t") != id) me.Hurt(I(d, "t"), id, part);
	}

	void Hurt(int target, int by, int part)
	{
		Fighter t, b;
		if (!all.TryGetValue(target, out t) || !all.TryGetValue(by, out b) || !t.alive || Time.time < t.safe) return;
		int left = Mathf.Max(0, t.hp - (b.Bot ? BotDamage : Damage)[part]);
		if (left == 0)
		{
			t.deaths++;
			b.kills++;
			t.back = Time.time + Wait;
			nextState = 0f;
		}
		t.hp = left;
		Tell("{\"k\":\"hurt\",\"t\":" + target + ",\"by\":" + by + ",\"hp\":" + left + ",\"h\":" + part + "}");
		if (left == 0) t.alive = false;
	}

	Vector3 Free(int id)
	{
		var pool = Run2Yard.Starts;
		if (pool.Count == 0) return new Vector3(0f, Run2Yard.Floor, 0f);
		var others = new List<Vector3>();
		Vector3 at;
		foreach (var f in all.Values) if (f.id != id && Where(f.id, out at)) others.Add(at);
		Vector3 best = pool[0];
		float most = -1e9f;
		for (int i = 0; i < 14; i++)
		{
			var p = pool[UnityEngine.Random.Range(0, pool.Count)];
			float near = others.Count == 0 ? 40f : others.Min(o => Vector3.Distance(o, p)), good = -Mathf.Abs(near - 42f);
			if (others.Any(o => Clear(o + Vector3.up * .7f, p + Vector3.up * 1.3f))) good -= 25f;
			if (good > most) { most = good; best = p; }
		}
		return best;
	}

	void Rise(Fighter f)
	{
		var p = Free(f.id);
		f.hp = 100;
		f.alive = true;
		f.safe = Time.time + 1.2f;
		if (f.Bot) foreach (var b in Run2Bot.All) if (b.id == f.id) b.Place(p);
		Tell("{\"k\":\"spawn\",\"id\":" + f.id + "," + P(p) + "}");
	}

	void HostTick()
	{
		var here = Run2Room.In ? Run2Room.OnMap : new[] { 1 };
		foreach (int id in here)
		{
			var seat = Run2Room.In ? Run2Room.Seats.FirstOrDefault(s => s.id == id) : null;
			Fighter f;
			bool fresh = !all.TryGetValue(id, out f);
			if (fresh) all[id] = f = new Fighter { id = id };
			f.nick = seat != null ? seat.nick : Run2Room.In ? "Player" : Run2Online.MyNick;
			if (fresh) { Rise(f); nextState = nextInfos = 0f; }
		}
		foreach (int id in all.Keys.Where(k => k < FirstBot && !here.Contains(k)).ToArray()) all.Remove(id);

		for (int i = 0; i < MostBots; i++)
		{
			int id = FirstBot + i;
			bool want = !asking && i < bots;
			if (want == all.ContainsKey(id)) continue;
			nextState = nextInfos = 0f;
			if (want)
			{
				var f = all[id] = new Fighter { id = id, nick = BotNames[i] };
				Run2Bot.Make(id);
				Rise(f);
				continue;
			}
			all.Remove(id);
			foreach (var b in Run2Bot.All.ToArray()) if (b.id == id) { Run2Bot.All.Remove(b); Destroy(b.gameObject); }
			if (Run2Room.In) Run2Room.TellGuests("leaveroom", "{\"id\":\"" + id + "\"}");
		}
		foreach (var f in all.Values.ToArray()) if (!f.alive && Time.time >= f.back) Rise(f);

		float now = Time.unscaledTime;
		if (Run2Room.In && here.Length > 1 && Run2Bot.All.Count > 0)
		{
			if (now >= nextInfos)
			{
				nextInfos = now + 3f;
				Run2Room.TellGuests("playersinfo", "{\"res\":{" + string.Join(",", Run2Bot.All.Select(b => "\"" + b.id + "\":{\"nick\":" + Run2Online.Q(BotNames[b.id - FirstBot]) + ",\"rank_id\":1,\"score\":0,\"avatar_id\":-1,\"knife_id\":" + GunId + ",\"glove_id\":0,\"cape_str\":\"cape-\",\"playereffect_str\":\"playereffect-\"}").ToArray()) + "}}");
			}
			if (now >= nextMoves)
			{
				nextMoves = now + .05f;
				Run2Room.TellGuests("playersPos", "{\"res\":{" + string.Join(",", Run2Bot.All.Where(b => b.alive).Select(b => BotMove(b)).ToArray()) + "}}", true);
			}
		}
		if (now < nextState) return;
		nextState = now + 1f;
		Tell("{\"k\":\"all\",\"o\":[" + string.Join(",", all.Values.Select(x => "{\"id\":" + x.id + ",\"n\":" + Run2Online.Q(x.nick) + ",\"k\":" + x.kills + ",\"d\":" + x.deaths + ",\"hp\":" + x.hp + ",\"a\":" + (x.alive ? 1 : 0) + "}").ToArray()) + "]}");
	}

	static string BotMove(Run2Bot b)
	{
		var q = Quaternion.Euler(0f, b.Yaw, 0f);
		return "\"" + b.id + "\":{\"id\":\"" + b.id + "\"," + P(b.Position) + ",\"ry\":" + Run2Online.F(q.y) + ",\"rw\":" + Run2Online.F(q.w) + "}";
	}

	Fighter Get(int id) { Fighter f; if (!all.TryGetValue(id, out f)) all[id] = f = new Fighter { id = id, nick = "Player" }; return f; }

	public static void Hear(JSONObject d)
	{
		if (!On || me == null || !me.ready) return;
		switch (Run2Online.Str(d, "k"))
		{
			case "shot": if (I(d, "id") != MyId) me.Seen(I(d, "id"), P(d)); break;
			case "hurt": me.Hurts(I(d, "t"), I(d, "by"), I(d, "hp"), I(d, "h")); break;
			case "spawn":
				var up = me.Get(I(d, "id"));
				up.hp = 100;
				up.alive = true;
				if (up.id == MyId) me.Up(P(d));
				break;
			case "all": if (!Host && d["o"] != null && d["o"].list != null) me.State(d["o"].list); break;
		}
	}

	void State(List<JSONObject> list)
	{
		var seen = new HashSet<int>();
		foreach (var o in list.Take(40))
		{
			var x = Get(I(o, "id"));
			seen.Add(x.id);
			x.nick = Run2Online.Clean(Run2Online.Str(o, "n"), Run2Online.LongestName);
			x.kills = I(o, "k");
			x.deaths = I(o, "d");
			x.hp = I(o, "hp");
			x.alive = I(o, "a") == 1;
		}
		foreach (int gone in all.Keys.Where(k => !seen.Contains(k)).ToArray()) all.Remove(gone);
	}

	void Hurts(int target, int by, int hp, int part)
	{
		int mine = MyId;
		var f = Get(target);
		if (!Host) f.hp = hp;
		if (target == mine) hurtAt = Time.time;
		if (by == mine)
		{
			markUntil = Time.time + (hp <= 0 ? .5f : .25f);
			foreach (var m in mark) m.color = hp <= 0 ? new Color(1f, .2f, .15f) : Color.white;
			ear.PlayOneShot(hp <= 0 ? ding : tick, .7f);
		}
		if (hp <= 0) Fell(f, Get(by), part);
	}

	void Seen(int id, Vector3 end)
	{
		Vector3 at, from;
		if (!Spot(id, out at)) return;
		from = at + Vector3.up * .6f;
		var bot = Run2Bot.All.FirstOrDefault(b => b.id == id);
		if (bot != null) from = bot.Muzzle;
		else foreach (var o in Run2Online.Others) if (o.Key == id && o.Value.body != null)
		{
			var y = o.Value.body.GetComponentInChildren<Run2Aim>();
			if (y != null) { y.At(end - from, .6f); from = y.Muzzle; }
		}
		RaycastHit wall;
		Vector3 way = (end - from).normalized;
		if (!Solid(end - way * .4f, way, .8f, out wall)) wall = default(RaycastHit);
		Draw(from, end, wall);
		if (shot == null) return;
		var s = new GameObject("shot").AddComponent<AudioSource>();
		s.transform.position = from;
		s.spatialBlend = 1f;
		s.rolloffMode = AudioRolloffMode.Linear;
		s.minDistance = 3f;
		s.maxDistance = 90f;
		s.volume = .5f;
		s.clip = shot;
		s.Play();
		Destroy(s.gameObject, shot.length + .1f);
	}

	void Fell(Fighter f, Fighter by, int part)
	{
		f.alive = false;
		feed.Add(new KeyValuePair<string, float>("<b>" + by.nick + "</b>  <color=#B8B8B8>" + (part == Head ? "headshot" : part == Blade ? "knifed" : "killed") + "</color>  <b>" + f.nick + "</b>", Time.time + 5f));
		if (feed.Count > 5) feed.RemoveAt(0);
		if (f.id == MyId)
		{
			down = true;
			killer = by.nick;
			backAt = Time.time + Wait;
			Chosen();
			fpc.enabled = false;
			var input = FindObjectOfType<InputManager>(true);
			if (input != null) { input.GetComponent<InputData>().ResetInput(); input.gameObject.SetActive(false); }
			return;
		}
		Vector3 at;
		float yaw = 0f;
		if (!Spot(f.id, out at)) return;
		var bot = Run2Bot.All.FirstOrDefault(b => b.id == f.id);
		if (bot != null) { yaw = bot.Yaw; bot.Down(); }
		foreach (var o in Run2Online.Others) if (o.Key == f.id && o.Value.body != null) yaw = o.Value.body.transform.eulerAngles.y;
		RaycastHit floor;
		float ground = Solid(at, Vector3.down, 30f, out floor) ? floor.point.y : at.y - .74f;
		var holder = new GameObject("fallen").transform;
		holder.SetPositionAndRotation(at - Vector3.up * .74f, Quaternion.Euler(0f, yaw, 0f));
		if (Dummy(holder) != null) holder.gameObject.AddComponent<Run2Fallen>().floor = ground + .12f;
		Destroy(holder.gameObject, 4f);
	}

	void Up(Vector3 ground)
	{
		down = false;
		hurtAt = -9f;
		var cube = FindObjectOfType<BaslangicKutu>();
		if (cube == null) return;
		Vector3 to = Vector3.zero, enemy;
		float near = 1e9f;
		foreach (var f in all.Values) if (f.id != MyId && Where(f.id, out enemy) && (enemy - ground).sqrMagnitude < near) { near = (enemy - ground).sqrMagnitude; to = enemy - ground; }
		to.y = 0f;
		cube.transform.SetPositionAndRotation(ground + Vector3.up * .7f, to.sqrMagnitude > 1f ? Quaternion.LookRotation(to) : Quaternion.identity);
		fpc.enabled = true;
		game.SpawnChar();
		Run2View.FreshGun();
	}

	public static Transform Dummy(Transform holder)
	{
		var net = FindObjectOfType<GameNetwork>();
		var from = net == null || net.playerPrefab == null ? null : net.playerPrefab.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "ybot_lod");
		if (from == null) return null;
		var y = Instantiate(from.gameObject, holder, false).transform;
		y.gameObject.SetActive(true);
		foreach (var c in y.GetComponentsInChildren<Collider>(true)) Destroy(c);
		foreach (var b in y.GetComponentsInChildren<Renderer>(true)) if (!(b is SkinnedMeshRenderer) || b.name.StartsWith("Alpha_")) b.enabled = false;
		foreach (var c in y.GetComponentsInChildren<Canvas>(true)) c.enabled = false;
		y.localPosition = Vector3.zero;
		Run2Players.Soldier(y);
		var moves = y.GetComponent<Animator>();
		if (moves != null) { moves.SetBool("isIdle", true); moves.SetBool("isRunning", false); moves.SetBool("isJumping", false); }
		return y;
	}

	void Update()
	{
		if (!On || SceneManager.GetActiveScene().name != "GameScene") return;
		if (!ready) { Begin(); if (!ready) return; }
		if (Run2Room.In && MyId < 0) return;
		if (asking && page == null && !Run2Loading.On) { if (Host) OpenPage(); else asking = false; }
		if (Host) HostTick();
		if (Time.time >= speedAt)
		{
			float dt = Time.time - speedAt + .2f;
			speedAt = Time.time + .2f;
			foreach (int id in all.Keys)
			{
				Vector3 at, was;
				if (!Spot(id, out at)) continue;
				if (lastAt.TryGetValue(id, out was)) speeds[id] = Mathf.Min(30f, Vector3.Distance(at, was) / dt);
				lastAt[id] = at;
			}
		}
		foreach (var o in Run2Online.Others) if (o.Value.body != null)
		{
			var y = o.Value.body.GetComponentInChildren<Animator>(true);
			if (y != null && y.GetComponent<Run2Aim>() == null) Run2Aim.On(y.transform);
		}
		if (page != null && (Input.GetKeyDown(KeyCode.Escape) || Run2Settings.Open)) Chosen();
		else if (Run2Keys.Down(Run2Bind.Bots) && !Run2Settings.Typing && !Run2Settings.Open && FindObjectOfType<SettingsCanvas>() == null) { if (page != null) Chosen(); else OpenPage(); }
		Board();
		foreach (var s in streaks) if (s.line != null && s.line.enabled && Time.time > s.until) { s.line.enabled = false; s.spark.gameObject.SetActive(false); }
	}

	void LateUpdate()
	{
		if (hud == null) return;
		Fighter f;
		int hp = all.TryGetValue(MyId, out f) ? Mathf.Max(0, f.hp) : 100;
		health.text = "" + hp;
		health.color = hp > 30 ? Color.white : new Color(1f, .35f, .3f);
		bar.rectTransform.sizeDelta = new Vector2(2.6f * hp, 12f);
		bar.color = health.color;
		ammo.text = Run2Sight.Left;
		if (ammoBox.activeSelf != (Holds == GunId)) ammoBox.SetActive(Holds == GunId);
		for (int i = 0; i < 4; i++)
		{
			cross[i].rectTransform.anchoredPosition = Quaternion.Euler(0f, 0f, i * 90f) * Vector3.up * 14f;
			cross[i].enabled = !down && !Run2View.Aiming;
			mark[i].enabled = Time.time < markUntil;
		}
		red.color = new Color(.8f, .05f, .03f, down ? .32f : Mathf.Clamp01(1f - (Time.time - hurtAt) * 2.2f) * .3f);
		feed.RemoveAll(x => x.Value < Time.time);
		news.text = string.Join("\n", feed.Select(x => x.Key).ToArray());
		big.text = !down ? "" : "KILLED BY " + killer.ToUpperInvariant() + "\n<size=34>Respawn in " + Mathf.CeilToInt(Mathf.Max(0f, backAt - Time.time)) + "</size>";
		hint.text = Host && all.Count < 2 && page == null ? "Nobody to fight yet.  Press " + Run2Keys.Name(Run2Bind.Bots) + " to add bots" : "";
	}

	void Hud()
	{
		hud = Run2Menu.NewCanvas("Run2 fight", 4);
		hud.GetComponent<GraphicRaycaster>().enabled = false;
		red = Run2Menu.Box("hurt", hud, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Mid, Color.clear).GetComponent<Image>();
		for (int i = 0; i < 4; i++)
		{
			cross[i] = Run2Menu.Box("cross", hud, Mid, Mid, Vector2.zero, new Vector2(3f, 14f), Mid, new Color(1f, 1f, 1f, .92f)).GetComponent<Image>();
			cross[i].transform.localRotation = Quaternion.Euler(0f, 0f, i * 90f);
			cross[i].gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, .6f);
			mark[i] = Run2Menu.Box("hit", hud, Mid, Mid, Quaternion.Euler(0f, 0f, 45f + i * 90f) * Vector3.up * 28f, new Vector2(5f, 24f), Mid, Color.white).GetComponent<Image>();
			mark[i].transform.localRotation = Quaternion.Euler(0f, 0f, 45f + i * 90f);
			mark[i].gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, .7f);
			mark[i].enabled = false;
		}
		var dark = new Color(.07f, .07f, .07f, .78f);
		var low = Run2Menu.Round("health", hud, new Vector2(.5f, 0f), new Vector2(.5f, 0f), new Vector2(0f, 35f), new Vector2(300f, 104f), new Vector2(.5f, 0f), dark);
		health = Put(low, "100", new Vector2(20f, 8f), 58, TextAnchor.MiddleLeft, 260f);
		bar = Run2Menu.Box("bar", low, Vector2.zero, Vector2.zero, new Vector2(20f, 14f), new Vector2(260f, 12f), Vector2.zero, Color.white).GetComponent<Image>();
		var right = Run2Menu.Round("ammo", hud, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-35f, 35f), Run2Sight.Box, new Vector2(1f, 0f), dark);
		ammo = Run2Menu.Words(right, "", Run2Sight.Letters, TextAnchor.MiddleCenter, Color.white);
		ammo.fontStyle = FontStyle.Bold;
		ammoBox = right.gameObject;
		news = Run2Menu.Words(Run2Menu.Rect("news", hud, Vector2.one, Vector2.one, new Vector2(-58f, -205f), new Vector2(900f, 260f), Vector2.one), "", 30, TextAnchor.UpperRight, Color.white);
		big = Run2Menu.Words(Run2Menu.Rect("big", hud, Mid, Mid, new Vector2(0f, 150f), new Vector2(1700f, 240f), Mid), "", 72, TextAnchor.MiddleCenter, Color.white);
		big.fontStyle = FontStyle.Bold;
		hint = Run2Menu.Words(Run2Menu.Rect("hint", hud, Mid, Mid, new Vector2(0f, -190f), new Vector2(1500f, 60f), Mid), "", 34, TextAnchor.MiddleCenter, Color.white);
		foreach (var t in new[] { news, big, hint }) t.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2f, -2f);
	}

	static Text Put(Transform on, string s, Vector2 at, int size, TextAnchor side, float wide)
	{
		var t = Run2Menu.Words(Run2Menu.Rect("words", on, Vector2.zero, Vector2.zero, at, new Vector2(wide, 104f), Vector2.zero), s, size, side, Color.white);
		t.fontStyle = FontStyle.Bold;
		return t;
	}

	public static bool ShowBoard;

	void Board()
	{
		if (!Run2People.Held && !ShowBoard) { if (board != null) Destroy(board.gameObject); board = null; return; }
		if (board != null && Time.unscaledTime < boardAt) return;
		boardAt = Time.unscaledTime + .3f;
		if (board != null) Destroy(board.gameObject);
		var rows = all.Values.OrderByDescending(f => f.kills).ThenBy(f => f.deaths).ToArray();
		board = Run2Menu.NewCanvas("Run2 fight board", 61);
		var p = Run2Menu.Round("panel", board, Mid, Mid, Vector2.zero, new Vector2(1000f, 170f + rows.Length * 58f), Mid, new Color(.06f, .06f, .06f, .92f));
		Cell(p, "INDUSTRIAL", -440f, -24f, 500f, 44, TextAnchor.MiddleLeft, Color.white);
		Cell(p, "KILLS", 230f, -80f, 160f, 24, TextAnchor.MiddleCenter, Run2Menu.Sub);
		Cell(p, "DEATHS", 390f, -80f, 160f, 24, TextAnchor.MiddleCenter, Run2Menu.Sub);
		for (int i = 0; i < rows.Length; i++)
		{
			var f = rows[i];
			var r = Run2Menu.Box("row", p, Top, Top, new Vector2(0f, -140f - i * 58f), new Vector2(940f, 54f), Top, new Color(1f, 1f, 1f, f.id == MyId ? .22f : .07f));
			Cell(r, f.nick, -440f, 0f, 560f, 30, TextAnchor.MiddleLeft, f.alive ? Color.white : Run2Menu.Sub);
			Cell(r, "" + f.kills, 230f, 0f, 160f, 30, TextAnchor.MiddleCenter, Color.white);
			Cell(r, "" + f.deaths, 390f, 0f, 160f, 30, TextAnchor.MiddleCenter, Color.white);
		}
	}

	static Text Cell(Transform on, string s, float x, float y, float w, int size, TextAnchor side, Color c)
	{
		var pivot = new Vector2(side == TextAnchor.MiddleLeft ? 0f : .5f, 1f);
		var t = Run2Menu.Words(Run2Menu.Rect("words", on, Top, Top, new Vector2(x, y), new Vector2(w, 54f), pivot), s, size, side, c);
		t.fontStyle = FontStyle.Bold;
		return t;
	}

	void ShutPage()
	{
		if (page != null) Destroy(page.gameObject);
		page = null;
	}

	void Chosen()
	{
		asking = false;
		ShutPage();
	}

	void SetBots(int n, int s)
	{
		bots = Mathf.Clamp(n, 0, MostBots);
		skill = Mathf.Clamp(s, 0, 2);
		PlayerPrefs.SetInt("run2_bots", bots);
		PlayerPrefs.SetInt("run2_bot_skill", skill);
		PlayerPrefs.Save();
		OpenPage();
	}

	public static void OpenNow() { if (me != null && me.ready) me.OpenPage(); }

	void OpenPage()
	{
		ShutPage();
		if (!Host) { Run2Settings.Say("The host picks the bots"); return; }
		page = Run2Menu.NewCanvas("Run2 bots", 62);
		var p = Run2Menu.Round("panel", page, Mid, Mid, Vector2.zero, new Vector2(860f, 560f), Mid, new Color(.07f, .07f, .07f, .96f));
		Cell(p, "BOTS", 0f, -30f, 800f, 56, TextAnchor.MiddleCenter, Color.white);
		Press(p, "ON", -215f, -120f, 400f, bots > 0, () => SetBots(bots > 0 ? bots : 3, skill));
		Press(p, "OFF", 215f, -120f, 400f, bots == 0, () => SetBots(0, skill));
		if (bots > 0)
		{
			Press(p, "-", -330f, -230f, 170f, false, () => SetBots(Mathf.Max(1, bots - 1), skill));
			Cell(p, "" + bots, 0f, -248f, 300f, 60, TextAnchor.MiddleCenter, Color.white);
			Press(p, "+", 330f, -230f, 170f, false, () => SetBots(bots + 1, skill));
			for (int i = 0; i < 3; i++) { int n = i; Press(p, Skills[i], (i - 1) * 280f, -340f, 260f, skill == i, () => SetBots(bots, n)); }
		}
		Press(p, "DONE", 0f, -450f, 400f, false, Chosen);
	}

	static void Press(Transform on, string words, float x, float y, float wide, bool bright, Action click)
	{
		var b = Run2Menu.Round("press " + words, on, Top, Top, new Vector2(x, y), new Vector2(wide, 88f), Top, bright ? Color.white : Run2Menu.Grey);
		Run2Menu.Words(b, words, 36, TextAnchor.MiddleCenter, bright ? Run2Menu.Ink : Color.white).fontStyle = FontStyle.Bold;
		Run2Menu.Click(b.gameObject.AddComponent<Button>(), click);
	}
}

public class Run2Fallen : MonoBehaviour
{
	public float floor;
	float turned, fall;

	void Update()
	{
		float way = Mathf.Min(86f - turned, Mathf.Max(60f, turned * 7f) * 3f * Time.deltaTime);
		turned += way;
		transform.Rotate(-way, 0f, 0f, Space.Self);
		fall += 14f * Time.deltaTime;
		var p = transform.position;
		p.y = Mathf.Max(floor, p.y - fall * Time.deltaTime);
		transform.position = p;
	}
}
