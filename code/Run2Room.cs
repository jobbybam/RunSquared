using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.SceneManagement;
using runpro.SO;

public class Run2Room : MonoBehaviour
{
	public static string Meet = "wss://run2-rooms.oaselmc.workers.dev";
	public const int Most = 12;
	const string Version = "r1";
	const byte Line = 1, Picture = 2, Word = 3;

	class Member
	{
		public int id, on, emote;
		public string nick = "", info, pos;
		public bool moved;
		public float lastChat = -9f, lastInfo = -9f, lastTime = -9f;
		public readonly byte[][] pics = new byte[2][];
		public readonly float[] picAt = { -99f, -99f };
	}

	public class Seat { public int id, ping; public string nick; }

	class Map { public bool bhop; public string name, id = "", nick = "", ver = "", feat = ""; public bool race; }

	class Best { public string nick, flag, rank; public float time; }

	static Run2Room me;
	static Run2Net net;
	static bool coming;
	static int turn;
	static Map map;
	static RoomLine line;
	static readonly Dictionary<int, Member> members = new Dictionary<int, Member>();
	static readonly Dictionary<string, List<Best>> boards = new Dictionary<string, List<Best>>();
	static readonly Dictionary<int, Texture2D> capes = new Dictionary<int, Texture2D>();
	static readonly Dictionary<int, Sprite> faces = new Dictionary<int, Sprite>();

	float nextMoves, nextAll, nextWho, sentPics = -99f;
	string picSign, helloNick;

	public static bool In { get; private set; }
	public static bool Here { get; private set; }
	public static bool Trying { get { return net != null && !In; } }
	public static bool IsHost { get { return net != null && net.IsHost; } }
	public static bool Pictures { get; private set; }
	public static string Code { get { return net != null ? net.Code : ""; } }
	public static string Password { get; private set; }
	public static string State { get { return net != null ? net.State : Last; } }
	public static string Last { get; private set; }
	public static List<Seat> Seats { get; private set; }
	public static int PicVersion { get; private set; }
	public static string MapName { get { return map == null ? "" : Run2Settings.Nice(map.name).Replace('-', ' '); } }
	public static int MyPing { get { return net == null || net.IsHost ? 0 : net.PingOf(1); } }

	public static Texture2D CapeOf(int id) { Texture2D t; return capes.TryGetValue(id, out t) ? t : null; }

	public static Sprite FaceOf(int id) { Sprite s; return faces.TryGetValue(id, out s) ? s : null; }

	void Awake()
	{
		me = this;
		net = null;
		map = null;
		line = null;
		In = Here = coming = false;
		Pictures = true;
		Last = Password = "";
		Seats = new List<Seat>();
		turn = 0;
		Clear();
		Run2People.PingOf = n => { var s = In ? Seats.FirstOrDefault(x => x.nick == n) : null; return s == null || s.id == 1 ? "" : s.ping < 0 ? "-" : s.ping + " ms"; };
		Run2People.IsHost = n => { var s = In ? Seats.FirstOrDefault(x => x.id == 1) : null; return s != null && s.nick == n; };
		Run2People.Kick = null;
		SceneManager.sceneLoaded -= OnScene;
		SceneManager.sceneLoaded += OnScene;
	}

	void OnDestroy() { SceneManager.sceneLoaded -= OnScene; if (net != null) net.Close(); }

	void OnApplicationQuit() { if (net != null) { net.Close(); System.Threading.Thread.Sleep(60); } }

	static void OnScene(Scene s, LoadSceneMode mode)
	{
		if (mode == LoadSceneMode.Additive) return;
		Here = In && coming && s.name == "GameScene";
		coming = false;
	}

	static void Clear()
	{
		members.Clear();
		boards.Clear();
		foreach (var t in capes.Values) Destroy(t);
		foreach (var f in faces.Values) { Destroy(f.texture); Destroy(f); }
		capes.Clear();
		faces.Clear();
		PicVersion++;
	}

	public static void Create(string password)
	{
		if (net != null) return;
		Begin(password);
		net = Run2Net.Host(Meet, password, Guid, Version, Most);
	}

	public static void Enter(string code, string password)
	{
		if (net != null) return;
		code = new string(code.ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray());
		if (code.Length != 6) { Last = "A room code has 6 letters and numbers"; return; }
		Begin(password);
		net = Run2Net.Join(Meet, code, password, Guid, Version);
	}

	static void Begin(string password)
	{
		Clear();
		Last = "";
		Password = password;
		Pictures = true;
		map = null;
		me.picSign = me.helloNick = null;
		me.sentPics = -99f;
		Seats = new List<Seat>();
	}

	public static void Leave()
	{
		if (net == null) return;
		bool there = Here && SceneManager.GetActiveScene().name == "GameScene";
		net.Close();
		Over("");
		if (there) SceneManager.LoadScene("MenuScene");
	}

	static void Over(string why)
	{
		net = null;
		In = false;
		Last = why;
		if (line != null) { line.Why = why; line.Closed = true; }
		line = null;
		map = null;
		Here = coming = false;
		Seats = new List<Seat>();
		Run2People.Kick = null;
		Clear();
		if (why != "") Run2Settings.Say(why);
	}

	static string Guid
	{
		get
		{
			string g = PlayerPrefs.GetString("run2_room_id", "");
			if (g.Length >= 20) return g;
			PlayerPrefs.SetString("run2_room_id", g = System.Guid.NewGuid().ToString("N"));
			PlayerPrefs.Save();
			return g;
		}
	}

	static PrefsSO prefs;

	static string MyNick
	{
		get
		{
			if (prefs == null) prefs = Resources.FindObjectsOfTypeAll<PrefsSO>().FirstOrDefault();
			string n = prefs != null ? prefs.ServerNick : "";
			return string.IsNullOrEmpty(n) ? "Player" : n;
		}
	}

	public static void KickNick(string nick) { var s = Seats.FirstOrDefault(x => x.nick == nick); if (s != null) KickId(s.id); }

	public static void KickId(int id) { if (IsHost && id != 1) net.Kick(id); }

	public static void SetPictures(bool on)
	{
		if (!IsHost || on == Pictures) return;
		ShowPictures(on);
		Tell(0, "{\"t\":\"pics\",\"on\":" + (on ? "true" : "false") + "}");
		if (on) foreach (var m in members.Values) for (int i = 0; i < 2; i++) if (m.pics[i] != null) { net.SendSure(0, Picture, m.pics[i], m.id); Got(m.id, i == 1, m.pics[i]); }
	}

	static void ShowPictures(bool on)
	{
		Pictures = on;
		if (on) { me.picSign = null; return; }
		foreach (var t in capes.Values) Destroy(t, 2f);
		foreach (var f in faces.Values) { Destroy(f.texture, 2f); Destroy(f, 2f); }
		capes.Clear();
		faces.Clear();
		PicVersion++;
	}

	void Update()
	{
		if (net == null) return;
		Run2Net.News n;
		while (net != null && net.Take(out n))
		{
			try { Hear(n); }
			catch (Exception e) { Debug.LogWarning("[RUN2] odd message in the room: " + e.Message); }
		}
		if (net == null) return;
		if (net.Ended) { Over(net.Why); return; }
		if (!In && net.Open)
		{
			In = true;
			if (IsHost) { members[1] = new Member { id = 1 }; Run2People.Kick = KickNick; }
			nextWho = 0f;
		}
		if (!In) return;
		float now = Time.unscaledTime;
		if (helloNick != MyNick && !Run2Settings.Typing)
		{
			helloNick = MyNick;
			if (IsHost) { members[1].nick = Unique(helloNick, 1); nextWho = 0f; }
			else Tell(1, "{\"t\":\"hello\",\"nick\":" + Run2Online.Q(helloNick) + "}");
		}
		string sign = Run2Custom.Version + " " + Run2Look.OwnCape + Run2Look.OwnFace;
		if (Pictures && sign != picSign && now > sentPics + 4f)
		{
			sentPics = now;
			picSign = sign;
			for (int i = 0; i < 2; i++)
			{
				var pic = Run2Custom.ToSend(i == 1) ?? new byte[0];
				var all = new byte[5 + pic.Length];
				all[0] = (byte)i;
				pic.CopyTo(all, 5);
				if (IsHost) Keep(members[1], all); else net.SendSure(1, Picture, all);
			}
		}
		if (!IsHost) return;
		if (now >= nextMoves) { nextMoves = now + .05f; bool full = now >= nextAll; if (full) nextAll = now + 1f; Moves(full); }
		if (now >= nextWho) { nextWho = now + 2f; Who(); }
	}

	void Hear(Run2Net.News n)
	{
		if (n.What == Run2Net.Joined)
		{
			if (!IsHost) return;
			members[n.From] = new Member { id = n.From };
			Tell(n.From, "{\"t\":\"pics\",\"on\":" + (Pictures ? "true" : "false") + "}");
			if (Pictures) foreach (var m in members.Values) foreach (var p in m.pics) if (p != null) net.SendSure(n.From, Picture, p);
			if (map != null) Tell(n.From, MapWords());
			return;
		}
		if (n.What == Run2Net.Left)
		{
			Member m;
			if (!members.TryGetValue(n.From, out m)) return;
			members.Remove(n.From);
			Got(n.From, false, null);
			Got(n.From, true, null);
			All("leaveroom", "{\"id\":\"" + n.From + "\"}", n.From);
			if (m.nick != "") { All("chatinfo", "{\"info\":" + Run2Online.Q(m.nick + " left the room") + "}", n.From); }
			nextWho = 0f;
			return;
		}
		if (n.Kind == Picture) { if (IsHost) Keep(members[n.From], n.Data); else if (Pictures && n.Data.Length >= 5) Got(BitConverter.ToInt32(n.Data, 1), n.Data[0] == 1, n.Data); return; }
		if (n.Data.Length > 16000) return;
		string s = Encoding.UTF8.GetString(n.Data);
		if (n.Kind == Line)
		{
			int cut = s.IndexOf(' '), on;
			if (cut < 1 || !int.TryParse(s.Substring(0, cut), out on)) return;
			s = s.Substring(cut + 1);
			if (!IsHost) { if (line != null && line.Turn == on) line.Tell(s); return; }
			if (on != turn) return;
			var all = new JSONObject(s);
			if (all.list == null || all.list.Count == 0) return;
			Serve(members[n.From], all.list[0].str, all.list.Count > 1 ? all.list[1] : new JSONObject(JSONObject.Type.OBJECT));
		}
		else if (n.Kind == Word)
		{
			var d = new JSONObject(s);
			if (IsHost) { if (Run2Online.Str(d, "t") == "hello") Named(members[n.From], Run2Online.Str(d, "nick")); }
			else Told(d);
		}
	}

	static void Tell(int to, string words) { net.SendSure(to, Word, Encoding.UTF8.GetBytes(words)); }

	void Told(JSONObject d)
	{
		switch (Run2Online.Str(d, "t"))
		{
			case "pics":
				ShowPictures(Run2Online.Num(d, "on", 1f) != 0f && !(d["on"] != null && d["on"].IsBool && !d["on"].b));
				break;
			case "who":
				var seats = new List<Seat>();
				foreach (var o in d["all"].list.Take(Most)) seats.Add(new Seat { id = (int)Run2Online.Num(o, "id", 0f), ping = (int)Run2Online.Num(o, "ping", -1f), nick = Run2Online.Clean(Run2Online.Str(o, "nick"), Run2Online.LongestName) });
				Seats = seats;
				break;
			case "map":
				Here = false;
				turn = (int)Run2Online.Num(d, "n", 0f);
				map = new Map { bhop = Run2Online.Str(d, "kind") == "bhop", name = Run2Online.Clean(Run2Online.Str(d, "name"), 60), id = Run2Online.Str(d, "id"), nick = Run2Online.Clean(Run2Online.Str(d, "nick"), 40), ver = Run2Online.Str(d, "ver"), feat = Run2Online.Str(d, "feat"), race = Run2Online.Num(d, "race", 0f) == 1f };
				GoThere();
				break;
		}
	}

	static string MapWords()
	{
		return "{\"t\":\"map\",\"n\":" + turn + ",\"kind\":\"" + (map.bhop ? "bhop" : "run") + "\",\"name\":" + Run2Online.Q(map.name) + ",\"id\":" + Run2Online.Q(map.id) + ",\"nick\":" + Run2Online.Q(map.nick) + ",\"ver\":" + Run2Online.Q(map.ver) + ",\"feat\":" + Run2Online.Q(map.feat) + ",\"race\":" + (map.race ? 1 : 0) + "}";
	}

	static bool going;

	static void Next(Map m)
	{
		map = m;
		Run2Race.HostStop();
		Here = false;
		turn++;
		foreach (var p in members.Values) { p.on = 0; p.pos = null; }
		if (line != null) line.Closed = true;
		line = null;
		Tell(0, MapWords());
	}

	public static bool MayPlay(string name)
	{
		if (net == null || going) return true;
		if (!In) { Run2Settings.Say("Still connecting to your room"); return false; }
		if (IsHost) Next(new Map { bhop = true, name = name });
		else if (map == null || !map.bhop || map.name != name) { Run2Settings.Say("The host picks the map in this room"); return false; }
		coming = true;
		return true;
	}

	public static bool Takes(string name, string id, string nick, string version, string featured)
	{
		if (net == null) return false;
		if (!In) Run2Settings.Say("Still connecting to your room");
		else if (IsHost) { Next(new Map { name = name, id = id, nick = nick, ver = version, feat = featured }); GoThere(); }
		else if (map != null && map.id == id) GoThere();
		else Run2Settings.Say("The host picks the map in this room");
		return true;
	}

	public static void StartRace(string name)
	{
		if (!IsHost || !In) return;
		Next(new Map { bhop = true, name = name, race = true });
		GoThere();
	}

	public static int[] OnMap { get { return members.Values.Where(m => m.on == turn).Select(m => m.id).OrderBy(i => i).ToArray(); } }

	public static int PingOf(int id) { return net == null || id == 1 ? 0 : net.PingOf(id); }

	public static void TellRace(int id, string json, bool loose = false)
	{
		Member m;
		if (id == 0) All("race", json, 0, loose);
		else if (members.TryGetValue(id, out m)) To(m, "race", json, loose);
	}

	public static void TellFight(string json, bool loose) { All("fight", json, 0, loose); }

	public static void TellGuests(string name, string json, bool loose = false) { All(name, json, 1, loose); }

	public static void GoThere()
	{
		if (!In || map == null) return;
		Run2RoomPage.Hide();
		Run2Settings.Shut();
		if (!map.bhop) { me.StartCoroutine(me.OpenRunPro(map)); return; }
		if (!Enumerable.Range(0, Run2Maps.Kinds.Length).Any(k => Run2Maps.List(k).Contains(map.name))) { Run2Settings.Say("The host picked " + map.name + ", which this version does not have"); return; }
		going = coming = true;
		Run2Race.Coming(map.race);
		try { Run2Maps.Play(map.name); } finally { going = false; }
	}

	IEnumerator OpenRunPro(Map m)
	{
		if (!Regex.IsMatch(m.id, "^[A-Za-z0-9_-]{1,64}$")) { Run2Settings.Say("That map can not be opened"); yield break; }
		bool fits = false;
		try { fits = GameUtils.CompareVersions(ApiConfigSO.i.MapFormatVersion, m.ver == "" ? null : m.ver); } catch (Exception) { }
		if (!fits) { Run2Settings.Say(m.name + " needs a newer Run Pro"); yield break; }
		Run2Settings.Say("Loading " + m.name + "...");
		string file = Path.Combine(Application.persistentDataPath, "cache", m.id + ".json"), text = null;
		if (File.Exists(file)) text = File.ReadAllText(file);
		else using (var q = UnityEngine.Networking.UnityWebRequest.Get(ApiConfigSO.i.urlMapsBase + m.id + ".json"))
		{
			q.timeout = 30;
			yield return q.SendWebRequest();
			if (q.result == UnityEngine.Networking.UnityWebRequest.Result.Success)
			{
				text = q.downloadHandler.text;
				try { Directory.CreateDirectory(Path.GetDirectoryName(file)); File.WriteAllBytes(file, q.downloadHandler.data); } catch (Exception) { }
			}
		}
		if (!In || map != m) yield break;
		MapData data = null;
		try { if (!string.IsNullOrEmpty(text)) data = JsonUtility.FromJson<MapData>(text); } catch (Exception) { }
		if (data == null) { Run2Settings.Say("Could not load " + m.name); yield break; }
		LastMapSO.i.LastMapName = m.name;
		LastMapSO.i.LastMapId = m.id;
		LastMapSO.i.LastMapNick = m.nick;
		LastMapSO.i.LastMapVersion = m.ver;
		LastMapSO.i.LastMapFeatured = m.feat;
		LastMapSO.i.LastMapSeasonName = "";
		LastMapSO.i.LastMapSeasonMapIdx = "0";
		GameStateSO.i.GameMode = GameMode.Normal;
		GameNetworkSO.i.serverIpport = "";
		GameNetworkSO.i.serverRoom = m.name;
		InviteUI.ServerName = InviteUI.RoomName = "";
		ActiveMapSO.i.activeMapData = data;
		Time.timeScale = 1f;
		Run2Maps.NoMap();
		coming = true;
		SceneLoader.Load(SceneName.GameScene);
	}

	class RoomLine : Run2Online.Wire
	{
		public int Turn;

		public override void Send(string name, string json)
		{
			if (Closed || net == null) return;
			if (IsHost) { Serve(members[1], name, new JSONObject(json)); return; }
			var b = Encoding.UTF8.GetBytes(Turn + " [\"" + name + "\"," + json + "]");
			if (name == "move") net.SendLoose(1, Line, b); else net.SendSure(1, Line, b);
		}

		public override void Close()
		{
			if (Closed) return;
			if (net != null && In && Turn == turn) Send("leaveroom", "{}");
			Closed = true;
			if (line == this) line = null;
		}
	}

	public static Run2Online.Wire Connect()
	{
		line = new RoomLine { Turn = turn };
		line.Tell("ready");
		return line;
	}

	public static string Title { get { return MapName == "" ? "your room" : MapName; } }

	static void To(Member m, string name, string json, bool loose = false)
	{
		string s = "[\"" + name + "\"," + json + "]";
		if (m.id == 1) { if (line != null && line.Turn == turn) line.Tell(s); return; }
		var b = Encoding.UTF8.GetBytes(turn + " " + s);
		if (loose) net.SendLoose(m.id, Line, b); else net.SendSure(m.id, Line, b);
	}

	static void All(string name, string json, int except = 0, bool loose = false)
	{
		foreach (var m in members.Values) if (m.on == turn && m.id != except) To(m, name, json, loose);
	}

	static string Unique(string nick, int id)
	{
		nick = Run2Online.Clean(nick, Run2Online.LongestName);
		if (nick == "") nick = "Player";
		string n = nick;
		for (int i = 2; members.Values.Any(m => m.id != id && m.nick == n); i++) n = nick.Substring(0, Math.Min(nick.Length, Run2Online.LongestName - 3)) + " " + i;
		return n;
	}

	static void Named(Member m, string nick)
	{
		bool first = m.nick == "";
		m.nick = Unique(nick, m.id);
		me.nextWho = 0f;
		if (first && m.id != 1) Run2Settings.Say(m.nick + " joined your room");
	}

	static void Serve(Member m, string name, JSONObject d)
	{
		float now = Time.unscaledTime;
		if (name != "joinroom" && m.on != turn) return;
		switch (name)
		{
			case "joinroom":
				m.on = turn;
				m.pos = null;
				m.emote = 0;
				To(m, "register", "{\"id\":\"" + m.id + "\"}");
				To(m, "connectToRoom", "{\"room\":" + Run2Online.Q(Title) + "}");
				var known = members.Values.Where(o => o.on == turn && o.id != m.id && o.info != null).Select(o => "\"" + o.id + "\":" + o.info).ToArray();
				if (known.Length > 0) To(m, "playersinfo", "{\"res\":{" + string.Join(",", known) + "}}");
				foreach (var o in members.Values) if (o.on == turn && o.emote > 0) To(m, "emote", "{\"id\":\"" + o.id + "\",\"n\":" + o.emote + "}");
				SendBoard(m);
				All("chatinfo", "{\"info\":" + Run2Online.Q((m.nick != "" ? m.nick : "Somebody") + " is here") + "}", m.id);
				me.nextAll = 0f;
				break;
			case "leaveroom":
				m.on = 0;
				All("leaveroom", "{\"id\":\"" + m.id + "\"}", m.id);
				break;
			case "move":
				m.pos = "{\"id\":\"" + m.id + "\",\"x\":" + N(d, "x") + ",\"y\":" + N(d, "y") + ",\"z\":" + N(d, "z") + ",\"ry\":" + N(d, "ry") + ",\"rw\":" + N(d, "rw") + "}";
				m.moved = true;
				Run2Race.Moved(m.id, new Vector3(Run2Online.Num(d, "x", 0f), Run2Online.Num(d, "y", 0f), Run2Online.Num(d, "z", 0f)));
				break;
			case "race":
				Run2Race.Serve(m.id, d);
				break;
			case "trap":
				All("trap", "{\"nick\":" + Run2Online.Q(m.nick) + ",\"trapIdx\":" + N(d, "trapIdx") + "}", m.id);
				break;
			case "fight":
				Run2Fight.Serve(m.id, d);
				break;
			case "emote":
				m.emote = Mathf.Clamp((int)Run2Online.Num(d, "n", 0f), 0, Run2Emotes.Last);
				All("emote", "{\"id\":\"" + m.id + "\",\"n\":" + m.emote + "}", m.id);
				break;
			case "playerinfo":
				if (now < m.lastInfo + .3f && m.info != null) break;
				m.lastInfo = now;
				Named(m, Run2Online.Str(d, "nick"));
				m.info = "{\"nick\":" + Run2Online.Q(m.nick) + ",\"rank_id\":" + N(d, "rank_id") + ",\"score\":" + N(d, "score") + ",\"avatar_id\":" + N(d, "avatar_id") + ",\"knife_id\":" + N(d, "knife_id") + ",\"glove_id\":" + N(d, "glove_id") + ",\"dance\":" + N(d, "dance")
					+ (d["run2_level"] != null ? ",\"run2_level\":" + N(d, "run2_level") : "") + ",\"cape_str\":" + S(d, "cape_str") + ",\"playereffect_str\":" + S(d, "playereffect_str") + "}";
				All("playersinfo", "{\"res\":{\"" + m.id + "\":" + m.info + "}}", m.id);
				break;
			case "chatmessage":
				if (now < m.lastChat + .7f) break;
				m.lastChat = now;
				string said = Run2Online.Clean(Run2Online.Str(d, "msg"), 80);
				if (said != "") All("chatmessage", "{\"msg\":" + Run2Online.Q(said) + ",\"nick\":" + Run2Online.Q(m.nick) + ",\"numb\":\"\"}");
				break;
			case "newscore":
				float time = Run2Online.Num(d, "time", 0f);
				if (time < .1f || time > 36000f || now < m.lastTime + .8f) break;
				m.lastTime = now;
				All("levelcomplete", "{\"res\":{\"nick\":" + Run2Online.Q(m.nick + " [" + Clock(time) + "]") + ",\"time\":" + Run2Online.F(time) + "}}", m.id);
				var board = Board();
				var old = board.FirstOrDefault(b => b.nick == m.nick);
				if (old != null && old.time <= time) break;
				if (old != null) board.Remove(old);
				board.Add(new Best { nick = m.nick, time = time, flag = Run2Online.Clean(Run2Online.Str(d, "flag"), 30), rank = Run2Online.Clean(Run2Online.Str(d, "rank"), 20) });
				board.Sort((a, b) => a.time.CompareTo(b.time));
				foreach (var o in members.Values) if (o.on == turn) SendBoard(o);
				break;
		}
	}

	static string N(JSONObject d, string k) { return Run2Online.F(Run2Online.Num(d, k, 0f)); }

	static string S(JSONObject d, string k) { return Run2Online.Q(Run2Online.Clean(Run2Online.Str(d, k), 40)); }

	static string Clock(float s) { int ms = Mathf.RoundToInt(s * 1000f); return (ms / 60000).ToString("00") + ":" + (ms / 1000 % 60).ToString("00") + "." + (ms % 1000).ToString("000"); }

	static List<Best> Board()
	{
		string k = map.bhop + map.name + map.id;
		List<Best> b;
		if (!boards.TryGetValue(k, out b)) boards[k] = b = new List<Best>();
		return b;
	}

	static void SendBoard(Member m)
	{
		var b = Board();
		if (b.Count == 0) return;
		To(m, "scores", "{\"scores\":[" + string.Join(",", b.Take(50).Select(x => "{\"nick\":" + Run2Online.Q(x.nick) + ",\"time\":\"" + Clock(x.time) + "\",\"timef\":" + Run2Online.F(x.time) + ",\"flag\":" + Run2Online.Q(x.flag) + ",\"rank\":" + Run2Online.Q(x.rank) + "}").ToArray()) + "]}");
		int at = b.FindIndex(x => x.nick == m.nick);
		if (at >= 0) To(m, "ranking", "{\"rank\":" + (at + 1) + ",\"besttime\":\"" + Clock(b[at].time) + "\"}");
	}

	static void Moves(bool full)
	{
		var now = members.Values.Where(m => m.on == turn && m.pos != null && (full || m.moved)).ToArray();
		for (int i = 0; i < now.Length; i += 8)
		{
			var part = now.Skip(i).Take(8).ToArray();
			string s = "{\"res\":{" + string.Join(",", part.Select(m => "\"" + m.id + "\":" + m.pos).ToArray()) + "}}";
			foreach (var m in members.Values) if (m.on == turn && !(part.Length == 1 && part[0] == m)) To(m, "playersPos", s, true);
		}
		foreach (var m in now) m.moved = false;
	}

	static void Who()
	{
		var seats = members.Values.OrderBy(m => m.id).Select(m => new Seat { id = m.id, nick = m.nick, ping = m.id == 1 ? 0 : net.PingOf(m.id) }).Where(s => s.nick != "").ToList();
		Seats = seats;
		Tell(0, "{\"t\":\"who\",\"all\":[" + string.Join(",", seats.Select(s => "{\"id\":" + s.id + ",\"nick\":" + Run2Online.Q(s.nick) + ",\"ping\":" + s.ping + "}").ToArray()) + "]}");
	}

	static void Keep(Member m, byte[] b)
	{
		if (b.Length < 5 || b.Length > 120000) return;
		int k = b[0] == 1 ? 1 : 0;
		if (Time.unscaledTime < m.picAt[k] + 2f && m.id != 1) return;
		m.picAt[k] = Time.unscaledTime;
		b[0] = (byte)k;
		BitConverter.GetBytes(m.id).CopyTo(b, 1);
		m.pics[k] = b;
		if (!Pictures) return;
		net.SendSure(0, Picture, b, m.id);
		if (m.id != 1) Got(m.id, k == 1, b);
	}

	static void Got(int id, bool cape, byte[] b)
	{
		Texture2D made = null;
		if (b != null && b.Length > 5) made = Run2Custom.Decode(b.Skip(5).ToArray(), 512);
		if (cape)
		{
			Texture2D was;
			if (capes.TryGetValue(id, out was)) { capes.Remove(id); Destroy(was, 2f); }
			if (made != null) capes[id] = made;
		}
		else
		{
			Sprite was;
			if (faces.TryGetValue(id, out was)) { faces.Remove(id); Destroy(was.texture, 2f); Destroy(was, 2f); }
			if (made != null) faces[id] = Run2Custom.ToSprite(made);
		}
		PicVersion++;
	}
}
