using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using WebSocketSharp;

public class Run2Online : MonoBehaviour
{
	const string Version = "2.8.4-run2pc";
	const int RoomLimit = 12;

	public static string Info = "https://infocdn.bhoppro.com";

	static Run2Online me;
	public class Person
	{
		public NetworkPlayerMp body;
		public string nick;
		public int rank, born, avatar = -1, cape, effect, knife = 1, glove;
		public float finished = -9f;
		public float reached;
		public bool onEnd;
		public bool away;
		public bool atStart;
		public float leftAt, ran;
		public Texture2D ownCape;
		public Sprite ownFace;
		public bool run2;
		public bool named;
		public int emote, dance;
	}

	readonly Dictionary<string, Person> people = new Dictionary<string, Person>();
	Wire link;
	GameNetwork ui;
	Transform player;
	string map, room, myId, refused, server;
	static string wantServer, wantAddress;
	string meta = "";
	bool joined, full;
	float nextMove, nextCheck, nextInfo, lastChat, lastFinish = -9f;
	Vector3 lastPos;
	float lastTurn, nextSure;

	public class Score { public string nick, time, demo; public float seconds; }

	public static readonly List<Score> Scores = new List<Score>();
	public static int ScoresVersion { get; private set; }

	public static int Place { get; private set; }

	public static Person Of(NetworkPlayerMp body) { return me == null ? null : me.people.Values.FirstOrDefault(p => p.body == body); }

	public static Person Named(string nick) { return me == null ? null : me.people.Values.FirstOrDefault(p => p.nick == nick); }

	public static WebSocket Socket { get { var l = me == null ? null : me.link as Link; return l == null ? null : l.ws; } }

	public static bool Joined { get { return me != null && me.joined; } }

	public static IEnumerable<KeyValuePair<string, int>> Faces { get { return me == null ? new KeyValuePair<string, int>[0] : new[] { new KeyValuePair<string, int>(me.Nick, Run2Look.Avatar) }.Concat(me.people.Values.Where(p => !string.IsNullOrEmpty(p.nick)).Select(p => new KeyValuePair<string, int>(p.nick, p.avatar))); } }

	public static string Status { get; private set; }

	public static string RoomId { get; private set; }

	public static bool Wanted = true;

	public static bool Session { get { return Wanted && (Run2Room.In ? Run2Room.Here : Run2Maps.Active && !Run2Fight.On && !Run2Far.On && !Run2Maps.Retired(Run2Maps.Current)); } }

	static Vector3 Off { get { return Run2Maps.Active ? Run2Maps.Offset : Vector3.zero; } }

	bool priv;

	void Awake()
	{
		me = this;
		wantServer = wantAddress = null;
		Status = RoomId = "";
	}

	void OnDestroy() { Leave(); }

	void OnApplicationQuit() { Leave(); }

	void Update()
	{
		var scene = SceneManager.GetActiveScene();
		string now = Session && scene.name == "GameScene" ? (Run2Maps.Active ? Run2Maps.Current : "run") + " " + scene.handle : null;
		if (now != map)
		{
			Leave();
			map = now;
			if (now != null) StartCoroutine(Join(Run2Maps.Current));
			return;
		}
		if (link == null) return;
		string line;
		while (link != null && link.Take(out line))
		{
			try { Hear(line); }
			catch (Exception e) { Debug.LogWarning("[RUN2] odd message from the server: " + e.Message); }
		}
		if (link == null || !joined) return;
		Names();
		if (Time.unscaledTime >= nextMove) { nextMove = Time.unscaledTime + .05f; bool again = priv && Time.unscaledTime >= nextSure; if (again) nextSure = Time.unscaledTime + 1f; SendMove(again); }
		if (toldNick != null && (toldNick != Nick || toldWear != Wear && Time.unscaledTime >= toldAt + (priv ? .4f : 2f)) && !Run2Settings.Typing && Time.unscaledTime >= lastChat + 1f) SendInfo();
		if (Time.unscaledTime >= nextInfo) { nextInfo = float.MaxValue; SendInfo(); }
		if (Time.unscaledTime >= nextCheck) { nextCheck = Time.unscaledTime + 15f; SendCheck(); }
	}

	void Leave()
	{
		if (Scores.Count > 0) { Scores.Clear(); ScoresVersion++; }
		StopAllCoroutines();
		Drop();
		Status = meta = "";
		Place = 0;
	}

	void Drop()
	{
		if (link != null) link.Close();
		link = null;
		joined = false;
		myId = null;
		RoomId = "";
		foreach (var p in people.Values) if (p.body != null) Destroy(p.body.gameObject);
		people.Clear();
	}

	public static string RoomName(string name)
	{
		string known;
		if (Run2Stars.Rooms.TryGetValue(name, out known)) return known;
		int kind = Enumerable.Range(0, Run2Maps.Kinds.Length).FirstOrDefault(k => Run2Maps.List(k).Contains(name));
		string shown = name;
		string goals = Path.Combine(Application.streamingAssetsPath, "bhop/goals.txt");
		if (File.Exists(goals))
			foreach (var l in File.ReadAllLines(goals))
			{
				var c = l.Split('\t');
				if (c.Length > 2 && c[0] == name) shown = c[2].Trim();
			}
		if (kind == 5) shown = shown.Replace("Easy", "-Easy").Replace("Normal", "-Normal");
		return new[] { "Speedrun-", "Kz-", "Parkour-", "Parkour-", "Parkour-", "Casual-", "Fight-" }[kind] + shown;
	}

	public static void JoinRoom(string id)
	{
		if (me == null || !Wanted) return;
		if (Run2Room.In || Run2Room.Trying) { Run2Settings.Say("Leave your private room first"); return; }
		me.StartCoroutine(me.FindRoom(id));
	}

	IEnumerator FindRoom(string id)
	{
		Run2Settings.Say("Looking for room " + id + "...");
		using (var q = UnityWebRequest.Get(Info + "/room/" + id))
		{
			q.timeout = 15;
			yield return q.SendWebRequest();
			if (q.result != UnityWebRequest.Result.Success) { Run2Settings.Say("Could not reach Bhop Pro's room list"); yield break; }
			var d = new JSONObject(q.downloadHandler.text)["doc"];
			string name = Str(d, "room"), address = Str(d, "ipport");
			if (name == "" || !System.Text.RegularExpressions.Regex.IsMatch(address, "^[0-9.]+:[0-9]+$")) { Run2Settings.Say("There is no room " + id); yield break; }
			string found = Enumerable.Range(0, Run2Maps.Kinds.Length).SelectMany(k => Run2Maps.List(k)).FirstOrDefault(m => RoomName(m) == name);
			if (found == null) { Run2Settings.Say("Room " + id + " is on " + Clean(name, 40) + ", which this version does not have"); yield break; }
			wantServer = Str(d, "server");
			wantAddress = address;
			Run2Maps.Play(found);
		}
	}

	IEnumerator FindId()
	{
		using (var q = UnityWebRequest.Get(Info + "/code/" + UnityWebRequest.EscapeURL(server) + "/" + UnityWebRequest.EscapeURL(room)))
		{
			q.timeout = 15;
			yield return q.SendWebRequest();
			if (q.result == UnityWebRequest.Result.Success && joined) RoomId = Clean(Str(new JSONObject(q.downloadHandler.text)["doc"], "_id"), 12);
		}
	}

	IEnumerator Join(string name)
	{
		priv = Run2Room.Here;
		room = priv ? Run2Room.Title : RoomName(name);
		refused = null;
		string exact = wantAddress, exactName = wantServer;
		wantAddress = wantServer = null;
		Status = "Looking for a room...";
		yield return null;
		yield return null;
		ui = FindObjectOfType<GameNetwork>();
		var fpc = FindObjectOfType<FirstPersonController>();
		player = fpc != null ? fpc.transform : null;

		if (priv)
		{
			Status = "Connecting...";
			link = Run2Room.Connect();
			float end = Time.unscaledTime + 15f;
			while (!joined && link != null && !link.Closed && Time.unscaledTime < end) yield return null;
			while (joined && link != null && !link.Closed) yield return null;
			Drop();
			Status = Run2Room.Last != "" ? Run2Room.Last : "Not in the room any more";
			yield break;
		}

		int lost = 0;
		string[] last = null;
		while (refused == null)
		{
			var servers = new List<string[]>();
			if (exact != null) servers.Add(new[] { exact, exactName });
			else using (var q = UnityWebRequest.Get(Info + "/map/" + UnityWebRequest.EscapeURL(room)))
			{
				q.timeout = 15;
				yield return q.SendWebRequest();
				if (q.result == UnityWebRequest.Result.Success)
				{
					var list = new JSONObject(q.downloadHandler.text)["mapinfos"];
					if (list != null && list.list != null)
						foreach (var s in list.list) if (Num(s, "user", 0f) < RoomLimit && Str(s, "ipport") != "") servers.Add(new[] { Str(s, "ipport"), Str(s, "server") });
				}
			}
			if (servers.Count == 0) { Finish("Bhop Pro has no free room right now"); yield break; }

			if (last != null)
			{
				var back = servers.FirstOrDefault(s => s[0] == last[0]);
				if (back != null) { servers.Remove(back); servers.Insert(0, back); }
			}
			bool was = false;
			float since = 0f;
			foreach (var s in servers.Take(3))
			{
				full = false;
				Status = "Connecting...";
				server = s[1];
				link = new Link("ws://" + s[0] + "/socket.io/?EIO=4&transport=websocket");
				float until = Time.unscaledTime + 12f;
				while (!joined && !link.Closed && !full && refused == null && Time.unscaledTime < until) yield return null;
				was = joined;
				since = Time.unscaledTime;
				while (joined && !link.Closed && refused == null) yield return null;
				if (was) { last = s; Debug.Log("[RUN2] connection ended after " + Mathf.RoundToInt(Time.unscaledTime - since) + " s: " + link.Why); }
				Drop();
				if (refused != null) { Finish("Bhop Pro's server said no: " + refused); yield break; }
				if (was) break;
			}
			if (exact != null && full) { Finish("That room is full"); yield break; }
			if (was && Time.unscaledTime - since > 60f) lost = 0;
			if (++lost >= 4) { Finish(was ? "Lost the connection to Bhop Pro" : "Could not join a Bhop Pro room"); yield break; }
			Status = was ? "Connection lost, trying again..." : "Could not join, trying again...";
			yield return new WaitForSecondsRealtime(was && lost == 1 ? 1f : 5f);
		}
	}

	static void Finish(string why)
	{
		Status = why;
		Run2Settings.Say(why);
	}

	void Hear(string line)
	{
		if (line == "ready") { SendJoin(); return; }
		if (line.StartsWith("error")) { refused = Clean(line.Substring(5), 100); return; }
		var all = new JSONObject(line);
		if (all.list == null || all.list.Count == 0) return;
		var d = all.list.Count > 1 ? all.list[1] : new JSONObject(JSONObject.Type.OBJECT);
		switch (all.list[0].str)
		{
			case "register":
				myId = Str(d, "id");
				break;
			case "connectToRoom":
				if (joined) break;
				joined = true;
				Status = "Online in " + room;
				Run2Settings.Say("Online in " + room);
				nextInfo = Time.unscaledTime + .5f;
				nextCheck = Time.unscaledTime + 1f;
				SendMove(true);
				if (priv) RoomId = Run2Room.Code; else StartCoroutine(FindId());
				break;
			case "playersPos": Positions(d["res"]); break;
			case "playersinfo": Infos(d["res"]); break;
			case "leaveroom":
			case "disconnected": Gone(Str(d, "id")); break;
			case "chatmessage": Say("msg", Clean(Str(d, "msg"), 80), Clean(Str(d, "nick"), LongestName), Clean(Str(d, "numb"), 8)); break;
			case "chatinfo": Say("info", Clean(Str(d, "info"), 120), "", ""); break;
			case "notification": Say("notification", Clean(Str(d, "noti"), 120), "", ""); break;
			case "chatking": if (Str(d, "newking") != "") { Say("king", Clean(Str(d, "newking"), LongestName), "", ""); Run2BhopHud.Won(Str(d, "newking")); } break;
			case "info": Run2Settings.Say(Clean(Str(d, "msg"), 100)); break;
			case "savedata": Keep(d); break;
			case "scores": Board(d["scores"]); break;
			case "meta": meta = Str(d, "meta"); break;
			case "ranking":
				var mine = d["ranking"] != null && d["ranking"].IsObject ? d["ranking"] : d;
				Place = (int)Num(mine, "rank", 0f);
				ScoresVersion++;
				break;
			case "levelcomplete":
				var res = d["res"] != null ? d["res"] : d;
				string winner = Clean(Str(res, "nick"), 70);
				Run2BhopHud.Won(winner, Num(res, "time", 0f));
				foreach (var p in people.Values) if (!string.IsNullOrEmpty(p.nick) && winner.StartsWith(p.nick)) p.finished = Time.unscaledTime;
				break;
			case "race":
				if (priv) Run2Race.Hear(d);
				break;
			case "trap": Run2Mover.Play((int)Num(d, "trapIdx", -1f)); break;
			case "fight":
				if (priv) Run2Fight.Hear(d);
				break;
			case "emote":
				Person doing;
				if (priv && people.TryGetValue(Str(d, "id"), out doing)) doing.emote = Mathf.Clamp((int)Num(d, "n", 0f), 0, Run2Emotes.Last);
				break;
			case "dc":
				string why = Clean(Str(d, "msg"), 100);
				if (why == "ROOM_FULL") full = true;
				else refused = why == "" ? "no reason given" : why;
				break;
		}
	}

	void Board(JSONObject all)
	{
		if (all == null || all.list == null) return;
		Scores.Clear();
		foreach (var o in all.list.Take(200))
		{
			var s = new Score { nick = Clean(Str(o, "nick"), LongestName), time = Clean(Str(o, "time"), 14), demo = Str(o, "demoFile") };
			s.seconds = Seconds(s.time);
			if (s.seconds <= 0f) s.seconds = Num(o, "timef", 0f);
			if (s.time.IndexOf(':') < 0 && s.seconds > 0f) s.time = Run2Maps.Clock(Mathf.RoundToInt(s.seconds * 1000f));
			if (s.nick != "" && s.time != "") Scores.Add(s);
		}
		if (Scores.All(s => s.seconds > 0f)) Scores.Sort((a, b) => a.seconds.CompareTo(b.seconds));
		ScoresVersion++;
		if (!Run2Maps.Active && ui != null) ui.Run2Scores(new List<GameNetwork.ScoreData>(all.list.Take(100).Select(o => new GameNetwork.ScoreData { nick = Clean(Str(o, "nick"), LongestName), time = Clean(Str(o, "time"), 14), flag = Str(o, "flag"), rank = Str(o, "rank"), operatingSystem = "PC" })));
	}

	static float Seconds(string s)
	{
		float sum = 0f, v;
		if (s.IndexOf(':') < 0) return 0f;
		foreach (var p in s.Split(':')) { if (!float.TryParse(p, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return 0f; sum = sum * 60f + v; }
		return sum;
	}

	void Say(string type, string text, string nick, string number)
	{
		if (type == "msg" && Run2People.Muted(nick)) return;
		if (text != "") Run2BhopHud.Say(type, text, nick);
		if (ui != null && text != "") ui.Run2Chat(type, text, nick, number);
	}

	void Positions(JSONObject res)
	{
		if (res == null || res.list == null || ui == null) return;
		for (int i = 0; i < res.list.Count; i++)
		{
			var o = res.list[i];
			string id = Str(o, "id");
			if (id == "" && res.keys != null && i < res.keys.Count) id = res.keys[i];
			if (id == "" || id == myId || people.Count > 40) continue;
			var p = Get(id);
			bool fresh = p.body == null;
			if (fresh)
			{
				if (!o.HasField("x")) continue;
				p.body = Instantiate(ui.playerPrefab, Vector3.zero, Quaternion.identity).GetComponent<NetworkPlayerMp>();
				p.born = Time.frameCount;
				p.body.str_parent = "-";
				p.body.targetPos = Off;
			}
			var at = p.body.targetPos - Off;
			at = new Vector3(Num(o, "x", at.x), Num(o, "y", at.y), Num(o, "z", at.z)) + Off;
			var turn = new Quaternion(0f, Num(o, "ry", p.body.targetRot.y), 0f, Num(o, "rw", p.body.targetRot.w));
			if (turn.y * turn.y + turn.w * turn.w < .01f) turn = Quaternion.identity;
			p.body.targetPos = p.body.targetLocalPos = at;
			p.body.targetRot = turn.normalized;
			if (fresh) p.body.transform.SetPositionAndRotation(at, p.body.targetRot);
			if (!p.body.gameObject.activeSelf) p.body.gameObject.SetActive(true);
			if (Run2Maps.Active) Run2People.Watch(p);
		}
	}

	void Infos(JSONObject res)
	{
		if (res == null || res.list == null || res.keys == null) return;
		for (int i = 0; i < res.list.Count && i < res.keys.Count; i++)
		{
			if (res.keys[i] == myId || people.Count > 40) continue;
			var p = Get(res.keys[i]);
			p.nick = Clean(Str(res.list[i], "nick"), LongestName);
			p.rank = (int)Num(res.list[i], "rank_id", 1f);
			int chosen = Run2Players.ChosenLevel(res.list[i], Run2Maps.Active ? 19 : 999);
			if (chosen > 0) p.rank = Run2Maps.Active ? chosen - 1 : chosen;
			p.avatar = (int)Num(res.list[i], "avatar_id", -1f);
			p.cape = Part(Str(res.list[i], "cape_str"));
			p.knife = (int)Num(res.list[i], "knife_id", 1f);
			if (Run2Knives.Get(p.knife) == null) p.knife = 1;
			p.glove = Mathf.Clamp((int)Num(res.list[i], "glove_id", 0f), 0, Run2Arms.Gloves.Length - 1);
			p.dance = Mathf.Clamp((int)Num(res.list[i], "dance", 0f), 0, Run2Emotes.Dances - 1);
			p.effect = Part(Str(res.list[i], "playereffect_str"));
			p.run2 = Run2Players.Marked(Str(res.list[i], "playereffect_str"));
			p.named = false;
		}
	}

	public static string MyId { get { return me != null && me.myId != null ? me.myId : ""; } }

	public static IEnumerable<KeyValuePair<int, Person>> Others
	{
		get
		{
			int n;
			if (me != null) foreach (var p in me.people) if (int.TryParse(p.Key, out n)) yield return new KeyValuePair<int, Person>(n, p.Value);
		}
	}

	public static void SendTrap(int n)
	{
		if (me == null || !me.joined || me.link == null) return;
		me.link.Send("trap", "{\"nick\":" + Q(me.Nick) + ",\"trapIdx\":" + n + "}");
	}

	public static void SendFight(string json) { if (me != null && me.priv && me.joined && me.link != null) me.link.Send("fight", json); }

	public static void SendRace(string json) { if (me != null && me.priv && me.joined && me.link != null) me.link.Send("race", json); }

	public static void SendEmote(int n) { if (me != null && me.priv && me.joined && me.link != null) { me.SendMove(true); me.link.Send("emote", "{\"n\":" + n + "}"); } }

	static int Part(string s)
	{
		int n;
		return int.TryParse(s.Substring(s.LastIndexOf('-') + 1), out n) && n > 0 ? n : 0;
	}

	void Names()
	{
		int number;
		if (priv) foreach (var k in people) if (int.TryParse(k.Key, out number)) { k.Value.ownCape = Run2Room.CapeOf(number); k.Value.ownFace = Run2Room.FaceOf(number); }
		foreach (var p in people.Values)
		{
			if (!priv && Run2Maps.Active) Run2People.Reached(p);
			if (p.named || p.body == null || string.IsNullOrEmpty(p.nick) || Time.frameCount < p.born + 2) continue;
			p.named = true;
			p.body.run2 = p.run2;
			p.body.CanvasAyarla(p.nick, p.rank.ToString(), p.rank, 0);
		}
	}

	Person Get(string id)
	{
		Person p;
		if (!people.TryGetValue(id, out p)) people[id] = p = new Person();
		return p;
	}

	void Gone(string id)
	{
		Person p;
		if (!people.TryGetValue(id, out p)) return;
		if (p.body != null) Destroy(p.body.gameObject);
		people.Remove(id);
	}

	void SendJoin()
	{
		link.Send("joinroom", "{\"room\":" + Q(room) + ",\"v\":" + Q(Version) + ",\"c\":0,\"guid\":" + Q(Guid) + ",\"guidsub\":" + Q(Guid.Substring(0, 12)) + ",\"ignoreMapLimits\":false}");
	}

	public static void MarkChanged()
	{
		if (Run2Maps.Active || Run2Room.In) return;
		var net = FindObjectOfType<GameNetwork>();
		if (net != null) net.SendPlayerInfo();
	}

	public static void RankChanged() { if (me != null && me.joined) me.SendInfo(); }

	public static void SendFinish(int ms, int points, Vector3 at)
	{
		if ((Run2Maps.Current == "Graybox" || Run2Maps.Retired(Run2Maps.Current)) && me != null && !me.priv) return;
		if (me == null || !me.joined || me.link == null || ms < 100 || Time.unscaledTime < me.lastFinish + 1f) return;
		me.lastFinish = Time.unscaledTime;
		string clock = (ms / 60000).ToString("00") + ":" + (ms / 1000 % 60).ToString("00") + "." + (ms % 1000).ToString("000");
		string first = "{\"nick\":" + Q(points < 1 ? me.Nick : me.Nick + " [" + clock + "]") + ",\"score\":" + points + ",\"time\":" + F(ms / 1000f)
			+ ",\"finish_pos\":{\"x\":" + F(at.x) + ",\"y\":" + F(at.y) + ",\"z\":" + F(at.z) + "}";
		me.link.Send("levelcomplete", first + "}");
		me.link.Send("newscore", first + ",\"str_time\":" + Q(clock) + ",\"str_nick\":" + Q(me.Nick) + ",\"flag\":" + Q(me.ui != null ? me.ui.Run2Flag : "") + ",\"guid\":" + Q(Guid)
			+ ",\"rank\":" + Q(Run2Maps.Active ? Run2Level.Name(Run2Level.Rank) : ProLevel.ToString()) + ",\"m\":" + Q(me.meta) + ",\"installerName\":\"pc\",\"platform\":\"pc\",\"appversion\":" + Q(Version) + ",\"timescale\":" + F(Time.timeScale) + "}");
	}

	static int ProLevel { get { var r = Resources.FindObjectsOfTypeAll<runpro.SO.PlayerRanksSO>().FirstOrDefault(); return r != null ? Mathf.Max(1, r.Level) : 1; } }

	string toldNick, toldWear;
	float toldAt;

	static string Wear { get { return Run2Look.Cape + " " + Run2Look.Avatar + " " + Run2Players.Shared(Run2Maps.Active) + " " + Run2Players.Mark + (Run2Room.Here ? " " + Run2Fight.Holds + " " + Run2Look.Glove + " " + Run2Look.WinDance : ""); } }

	void SendInfo()
	{
		toldNick = Nick;
		toldWear = Wear;
		toldAt = Time.unscaledTime;
		bool bhop = Run2Maps.Active;
		int rank = bhop ? Run2Level.Rank : ProLevel, shared = Run2Players.Shared(bhop);
		if (priv)
		{
			link.Send("playerinfo", "{\"nick\":" + Q(Nick) + ",\"cape_str\":" + Q(Run2Players.CapeFor(Run2Look.Cape, shared)) + (shared > 0 ? ",\"run2_level\":" + shared : "") + ",\"playereffect_str\":" + Q(Run2Players.Mark) + ",\"rank_id\":" + rank + ",\"score\":" + (bhop ? Run2Level.Points : 0)
				+ ",\"avatar_id\":" + Run2Look.Avatar + ",\"glove_id\":" + Run2Look.Glove + ",\"knife_id\":" + Run2Fight.Holds + ",\"dance\":" + Run2Look.WinDance + "}");
			return;
		}
		link.Send("playerinfo", "{\"nick\":" + Q(Nick) + ",\"rank_str\":" + Q(Run2Level.Name(rank)) + ",\"cape_str\":" + Q(Run2Players.CapeFor(Run2Look.Cape, Run2Players.Shared(true))) + (Run2Players.Shared(true) > 0 ? ",\"run2_level\":" + Run2Players.Shared(true) : "") + ",\"playereffect_str\":" + Q(Run2Players.Mark) + ",\"rank_id\":" + rank + ",\"score\":" + Run2Level.Points
			+ ",\"userid\":" + Q(Saved("userid")) + ",\"guid\":" + Q(Guid) + ",\"guidsub\":" + Q(Guid.Substring(0, 12))
			+ ",\"flag_id\":0,\"avatar_id\":" + Run2Look.Avatar + ",\"inv_value\":0,\"glove_id\":0,\"knife_id\":0"
			+ ",\"u_key\":" + Q(Saved("u_key")) + ",\"u_publicid\":" + Q(Saved("u_publicid")) + ",\"platform\":\"pc\",\"appversion\":" + Q(Version) + "}");
	}

	void SendCheck()
	{
		if (priv) return;
		link.Send("onlinecheck", "{\"userid\":" + Q(Saved("userid")) + ",\"url\":" + Q(((Link)link).Url) + ",\"map\":" + Q(room) + ",\"nick\":" + Q(Nick) + ",\"guid\":" + Q(Guid) + ",\"guidsub\":" + Q(Guid.Substring(0, 12)) + "}");
	}

	void SendMove(bool force)
	{
		if (player == null) return;
		Vector3 p = player.position - Off;
		var r = Run2Emotes.Mine > 0 ? Quaternion.Euler(0f, Run2Emotes.Yaw, 0f) : player.rotation;
		if (!force && (p - lastPos).sqrMagnitude < 1e-6f && Mathf.Abs(r.y - lastTurn) < .001f) return;
		lastPos = p;
		lastTurn = r.y;
		string x = F(p.x), y = F(p.y), z = F(p.z);
		link.Send("move", "{\"x\":" + x + ",\"y\":" + y + ",\"z\":" + z + ",\"lx\":" + x + ",\"ly\":" + y + ",\"lz\":" + z + ",\"ry\":" + F(r.y) + ",\"rw\":" + F(r.w) + ",\"pr\":\"-\"}");
	}

	public static bool Chat(string text)
	{
		if (!Run2Maps.Active && !Run2Room.In) return false;
		if (me == null || !me.joined || me.link == null) { Run2Settings.Say("Not connected, message not sent"); return true; }
		if (Time.unscaledTime < me.lastChat + 1f) { Run2Settings.Say("Slow down a little"); return true; }
		me.lastChat = Time.unscaledTime;
		text = text.Trim();
		if (text.Length > 80) text = text.Substring(0, 80);
		if (text != "") me.link.Send("chatmessage", "{\"msg\":" + Q(text) + ",\"nick\":" + Q(me.Nick) + "}");
		return true;
	}

	public static string MyNick
	{
		get
		{
			if (me == null) return "You";
			if (me.ui == null) me.ui = FindObjectOfType<GameNetwork>();
			return me.Nick;
		}
	}

	string Nick { get { string n = ui != null ? ui.Run2Nick : ""; return string.IsNullOrEmpty(n) ? "Player" : n.Length > Run2Look.NameMost ? n.Substring(0, Run2Look.NameMost) : n; } }

	static string Guid
	{
		get
		{
			string g = PlayerPrefs.GetString("run2_bhop_guid", "");
			if (g.Length >= 12) return g;
			g = Convert.ToBase64String(System.Guid.NewGuid().ToByteArray());
			PlayerPrefs.SetString("run2_bhop_guid", g);
			PlayerPrefs.Save();
			return g;
		}
	}

	public static string PublicId { get { string s = Saved("u_publicid"); return s != "" ? s : Saved("userid"); } }

	static string Saved(string what) { return PlayerPrefs.GetString("run2_bhop_" + what, ""); }

	static void Keep(JSONObject d)
	{
		if (d["result"] != null && d["result"].IsObject) d = d["result"];
		foreach (var k in new[] { "u_key", "u_publicid", "userid" })
		{
			string v = Str(d, k);
			if (v != "" && v.Length < 200) PlayerPrefs.SetString("run2_bhop_" + k, v);
		}
		PlayerPrefs.Save();
	}

	internal static string F(float v) { return v.ToString("0.####", CultureInfo.InvariantCulture); }

	internal static string Q(string s)
	{
		var b = new StringBuilder("\"");
		foreach (char c in s ?? "")
		{
			if (c == '"' || c == '\\') b.Append('\\').Append(c);
			else if (c < ' ') b.Append("\\u").Append(((int)c).ToString("x4"));
			else b.Append(c);
		}
		return b.Append('"').ToString();
	}

	internal static string Str(JSONObject o, string k)
	{
		var v = o != null && o.IsObject ? o[k] : null;
		if (v == null) return "";
		if (v.IsNumber) return v.n.ToString("0.###", CultureInfo.InvariantCulture);
		if (!v.IsString || v.str == null) return "";
		if (v.str.IndexOf('\\') < 0) return v.str;
		try { return System.Text.RegularExpressions.Regex.Unescape(v.str.Replace("\\/", "/")); } catch (ArgumentException) { return v.str; }
	}

	internal static float Num(JSONObject o, string k, float or)
	{
		var v = o != null && o.IsObject ? o[k] : null;
		float f = or;
		if (v != null && v.IsNumber) f = v.n;
		else if (v != null && v.IsString && !float.TryParse(v.str, NumberStyles.Float, CultureInfo.InvariantCulture, out f)) f = or;
		return float.IsNaN(f) || float.IsInfinity(f) || Mathf.Abs(f) > 1e6f ? or : f;
	}

	internal const int LongestName = Run2Look.NameMost;

	internal static string Clean(string s, int most)
	{
		s = s.Replace('<', '\u02c2').Replace('>', '\u02c3').Replace('\n', ' ').Replace('\r', ' ').Trim();
		return s.Length > most ? s.Substring(0, most) : s;
	}

	public abstract class Wire
	{
		public volatile bool Closed;
		public volatile string Why = "closed here";
		readonly Queue<string> heard = new Queue<string>();

		public bool Take(out string line) { lock (heard) { line = heard.Count > 0 ? heard.Dequeue() : null; return line != null; } }

		public void Tell(string s) { lock (heard) if (heard.Count < 2000) heard.Enqueue(s); }

		public abstract void Send(string name, string json);

		public abstract void Close();
	}

	class Link : Wire
	{
		public readonly string Url;
		public readonly WebSocket ws;
		readonly Queue<string> waiting = new Queue<string>();
		readonly AutoResetEvent wake = new AutoResetEvent(false);
		int every = 25000, patience = 20000;
		long lastBeat, heardAt;
		volatile bool ready, serverBeats;

		static long Now { get { return DateTime.UtcNow.Ticks / 10000; } }

		public Link(string url)
		{
			Url = url;
			ws = new WebSocket(url);
			ws.OnMessage += (s, e) => { try { Read(e.Data); } catch (Exception) { } };
			ws.OnClose += (s, e) => { if (!Closed) Why = "code " + e.Code + " " + e.Reason; Closed = true; wake.Set(); };
			ws.OnError += (s, e) => { };
			new Thread(Run) { IsBackground = true }.Start();
		}

		public override void Send(string name, string json) { Raw("42[\"" + name + "\"," + json + "]"); }

		void Raw(string s)
		{
			lock (waiting) { if (waiting.Count > 200) return; waiting.Enqueue(s); }
			wake.Set();
		}

		public override void Close() { Closed = true; wake.Set(); }

		void Read(string s)
		{
			if (string.IsNullOrEmpty(s)) return;
			heardAt = Now;
			if (s[0] == '0')
			{
				var m = System.Text.RegularExpressions.Regex.Match(s, "\"pingInterval\":(\\d+)");
				if (m.Success) every = Mathf.Clamp(int.Parse(m.Groups[1].Value), 1000, 60000);
				m = System.Text.RegularExpressions.Regex.Match(s, "\"pingTimeout\":(\\d+)");
				if (m.Success) patience = Mathf.Clamp(int.Parse(m.Groups[1].Value), 1000, 120000);
				if (s.Contains("maxPayload")) serverBeats = true;
				Raw("40");
			}
			else if (s[0] == '2') { serverBeats = true; Raw("3" + s.Substring(1)); }
			else if (s[0] == '1' || s.StartsWith("41")) { Why = "the server ended it"; Closed = true; }
			else if (s.StartsWith("40")) { if (!ready) { ready = true; Tell("ready"); } }
			else if (s.StartsWith("44"))
			{
				var m = System.Text.RegularExpressions.Regex.Match(s, "\"message\":\"([^\"]*)\"");
				Tell("error" + (m.Success ? m.Groups[1].Value : s.Substring(2)));
			}
			else if (s.StartsWith("42")) { int at = s.IndexOf('['); if (at > 0) Tell(s.Substring(at)); }
		}

		void Run()
		{
			try
			{
				ws.Connect();
				lastBeat = heardAt = Now;
				while (!Closed)
				{
					while (!Closed)
					{
						string s;
						lock (waiting) s = waiting.Count > 0 ? waiting.Dequeue() : null;
						if (s == null) break;
						ws.Send(s);
					}
					if (ready && !serverBeats && Now - lastBeat > every + Math.Min(patience / 2, 10000)) { lastBeat = Now; ws.Send("2"); }
					if (ready && Now - heardAt > every + patience + 15000L) { Why = "nothing heard for too long"; Closed = true; }
					wake.WaitOne(200);
				}
				if (ws.ReadyState == WebSocketState.Open) { ws.Send("41"); ws.Send("1"); }
			}
			catch (Exception) { }
			Closed = true;
			try { ws.Close(); } catch (Exception) { }
		}
	}
}
