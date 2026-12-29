using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class Run2People : MonoBehaviour
{
	class Row
	{
		public string nick, level = "", time = "", ping = "";
		public int badge = -1, avatar = -1;
		public bool run2, you, host;
		public NetworkPlayerMp body;

		public string Sign { get { return nick + "|" + level + "|" + time + "|" + badge + avatar + Run2Custom.Version + Run2Room.PicVersion + run2 + host + (body != null) + Muted(nick); } }
	}

	static readonly Vector2 Mid = new Vector2(.5f, .5f), Top = new Vector2(.5f, 1f), Left = new Vector2(0f, .5f), Right = new Vector2(1f, .5f);
	static readonly HashSet<string> muted = new HashSet<string>();
	static Run2People me;

	Transform root;
	string shown;
	float look;
	Text ping;
	GameNetwork net;

	public static Func<string, string> PingOf = n => "";
	public static Func<string, bool> IsHost = n => false;
	public static Action<string> Kick;

	public static bool Muted(string nick) { return nick != null && muted.Contains(nick); }

	public static bool On { get { return me != null && me.root != null; } }

	public static bool Held { get { return Run2Keys.Held(Run2Bind.Players) && !Run2Settings.Typing && !Run2Settings.Open && SceneManager.GetActiveScene().name == "GameScene"; } }

	void Awake() { me = this; }

	void Update()
	{
		bool want = Held && !Run2Loading.On && !Run2Fight.On;
		if (!want) { Close(); return; }
		if ((look -= Time.unscaledDeltaTime) > 0f && root != null) return;
		look = .3f;
		Show();
	}

	public static void ShowNow() { if (me != null) me.Show(); }

	void Close()
	{
		if (root != null) Destroy(root.gameObject);
		root = null;
		shown = null;
	}

	List<Row> Everyone()
	{
		bool bhop = Run2Maps.Active;
		if (net == null) net = FindObjectOfType<GameNetwork>();
		string mine = net != null ? net.Run2Nick : "";
		if (string.IsNullOrEmpty(mine)) mine = "You";
		var rows = new List<Row>();
		var self = new Row { nick = mine, you = true, run2 = true, ping = Run2Ping.Words };
		if (bhop)
		{
			self.badge = Run2Look.BhopRank > 0 ? Run2Look.BhopRank - 1 : Run2Level.Rank;
			self.avatar = Run2Look.Avatar;
			self.time = Run2Maps.Best(Run2Maps.Current);
		}
		else
		{
			var ranks = Resources.FindObjectsOfTypeAll<runpro.SO.PlayerRanksSO>().FirstOrDefault();
			self.level = "" + (Run2Look.ProLevel > 0 ? Run2Look.ProLevel : ranks != null ? Mathf.Max(1, ranks.Level) : 1);
			self.time = Run2Ghost.BestText;
		}
		rows.Add(self);
		foreach (var n in FindObjectsOfType<NetworkPlayerMp>().Where(n => !string.IsNullOrEmpty(n.nick)).OrderBy(n => n.nick))
		{
			var r = new Row { nick = n.nick, body = n, run2 = n.run2 };
			var p = bhop ? Run2Online.Of(n) : null;
			if (p != null) { r.badge = p.rank; r.avatar = p.avatar; }
			else if (!bhop && n.mpLevelText != null) r.level = n.mpLevelText.text;
			r.time = bhop ? Run2Online.Scores.Where(s => s.nick == n.nick).Select(s => s.time).FirstOrDefault() ?? "" : Run2Spectate.RunProAll == null ? "" : Run2Spectate.RunProAll.Where(s => s.nick == n.nick).Select(s => s.time).FirstOrDefault() ?? "";
			r.ping = PingOf(n.nick);
			rows.Add(r);
		}
		foreach (var r in rows) r.host = IsHost(r.nick);
		return rows;
	}

	void Show()
	{
		var rows = Everyone();
		string sign = string.Join("\n", rows.Select(r => r.Sign).ToArray());
		if (root != null && sign == shown) { if (ping != null) ping.text = Run2Ping.Words; return; }
		Close();
		shown = sign;
		root = Run2Menu.NewCanvas("Run2 people", 62);
		const float Wide = 1240f, Tall = 62f;
		int seen = Mathf.Min(rows.Count, 14);
		var p = Run2Menu.Round("panel", root, Mid, Mid, Vector2.zero, new Vector2(Wide, 150f + seen * (Tall + 6f)), Mid, new Color(.06f, .06f, .06f, .95f));
		var title = Run2Menu.Words(Run2Menu.Rect("title", p, Top, Top, new Vector2(0f, -16f), new Vector2(Wide - 60f, 50f), Top), "PLAYERS  " + rows.Count, 34, TextAnchor.MiddleLeft, Color.white);
		title.fontStyle = FontStyle.Bold;
		Run2Menu.Words(Run2Menu.Rect("best", p, Top, Top, new Vector2(0f, -70f), new Vector2(Wide - 60f, 32f), Top), "<color=#00000000>.</color>", 22, TextAnchor.MiddleLeft, Run2Menu.Sub);
		Head(p, "BEST TIME", Kick != null ? 60f : 150f);
		Head(p, "PING", Kick != null ? 215f : 330f);
		for (int i = 0; i < seen; i++) Line(p, rows[i], -106f - i * (Tall + 6f), Wide - 40f, Tall);
	}

	static void Head(Transform p, string words, float x)
	{
		Run2Menu.Words(Run2Menu.Rect("head", p, Top, Top, new Vector2(x, -70f), new Vector2(200f, 32f), Top), words, 22, TextAnchor.MiddleCenter, Run2Menu.Sub);
	}

	void Line(Transform p, Row r, float y, float wide, float tall)
	{
		var line = Run2Menu.Round("player " + r.nick, p, Top, Top, new Vector2(0f, y), new Vector2(wide, tall), Top, r.you ? new Color(1f, 1f, 1f, .2f) : new Color(1f, 1f, 1f, .07f));
		if (r.badge >= 0)
		{
			var b = Run2Menu.Box("rank", line, Left, Left, new Vector2(14f, 0f), new Vector2(126f, 42f), Left, Color.white).GetComponent<Image>();
			b.sprite = Run2Level.Badge(r.badge);
			b.preserveAspect = true;
			b.raycastTarget = false;
		}
		else Run2Menu.Words(Run2Menu.Rect("level", line, Left, Left, new Vector2(14f, 0f), new Vector2(126f, tall), Left), r.level != "" ? "LV " + r.level : "", 26, TextAnchor.MiddleCenter, Run2Menu.Sub);

		var face = Run2Custom.FaceOf(r.nick, r.avatar, r.you);
		if (face != null)
		{
			var pic = Run2Menu.Box("face", line, Left, Left, new Vector2(152f, 0f), new Vector2(48f, 48f), Left, Color.white).GetComponent<Image>();
			pic.sprite = face;
			pic.raycastTarget = false;
		}
		var name = Run2Menu.Words(Run2Menu.Rect("name", line, Left, Left, new Vector2(214f, 0f), new Vector2(390f, tall), Left), r.nick, 32, TextAnchor.MiddleLeft, Color.white);
		name.fontStyle = FontStyle.Bold;
		float x = 214f + Mathf.Min(name.preferredWidth, 390f) + 14f;
		var mark = r.run2 ? Run2Menu.Art("ui_RSquared", 0f) : null;
		if (mark != null)
		{
			var i = Run2Menu.Box("run2", line, Left, Left, new Vector2(x, 0f), new Vector2(38f, 38f), Left, Color.white).GetComponent<Image>();
			i.sprite = mark;
			i.preserveAspect = true;
			i.raycastTarget = false;
			x += 48f;
		}
		if (r.host) Run2Menu.Words(Run2Menu.Rect("host", line, Left, Left, new Vector2(x, 0f), new Vector2(110f, tall), Left), "HOST", 22, TextAnchor.MiddleLeft, Run2Menu.Sub);

		Cell(line, r.time != "" ? r.time : "-", Kick != null ? 60f : 150f, tall);
		var pings = Cell(line, r.ping != "" ? r.ping : "-", Kick != null ? 215f : 330f, tall);
		if (r.you) { ping = pings; return; }

		if (r.body != null)
		{
			var body = r.body;
			Run2Menu.Click(line.gameObject.AddComponent<Button>(), () => { Close(); Run2Spectate.WatchPlayer(body); });
		}
		string nick = r.nick;
		Press(line, Muted(nick) ? "UNMUTE" : "MUTE", -14f, () => { if (!muted.Remove(nick)) muted.Add(nick); look = 0f; });
		if (Kick != null) Press(line, "KICK", -150f, () => Kick(nick));
	}

	static Text Cell(Transform line, string words, float x, float tall)
	{
		return Run2Menu.Words(Run2Menu.Rect("cell", line, Mid, Mid, new Vector2(x, 0f), new Vector2(190f, tall), Mid), words, 28, TextAnchor.MiddleCenter, Color.white);
	}

	static void Press(Transform line, string words, float x, Action click)
	{
		var b = Run2Menu.Round("press " + words, line, Right, Right, new Vector2(x, 0f), new Vector2(128f, 44f), Right, Run2Menu.Grey);
		Run2Menu.Words(b, words, 22, TextAnchor.MiddleCenter, Color.white);
		Run2Menu.Click(b.gameObject.AddComponent<Button>(), click);
	}

	const float Start = 3.5f;

	static readonly Dictionary<string, float> told = new Dictionary<string, float>();

	public static void Watch(Run2Online.Person p)
	{
		if (p.body == null || string.IsNullOrEmpty(p.nick)) return;
		var d = p.body.targetPos - new Vector3(0f, 10f, 0f);
		bool there = new Vector2(d.x, d.z).magnitude < Start && Mathf.Abs(d.y) < 4f;
		if (!there)
		{
			if (!p.away) p.leftAt = p.atStart ? Time.unscaledTime : 0f;
			p.away = true;
			return;
		}
		p.atStart = true;
		if (!p.away) return;
		p.away = false;
		if (Time.unscaledTime > p.finished + 4f && p.reached == 0f) Died(p.nick);
	}

	public static void Reached(Run2Online.Person p)
	{
		if (p.body == null || string.IsNullOrEmpty(p.nick)) return;
		bool there = Run2Maps.AtFinish(p.body.targetPos);
		if (there && !p.onEnd && p.away) { p.reached = Time.unscaledTime; p.ran = p.leftAt > 0f ? Time.unscaledTime - p.leftAt : 0f; }
		p.onEnd = there;
		if (p.reached == 0f || Time.unscaledTime < p.reached + 2f) return;
		if (p.finished < p.reached - 3f) { p.finished = Time.unscaledTime; Run2BhopHud.Won(p.nick, p.ran, true); }
		p.reached = 0f;
	}

	public static void Died(string nick)
	{
		float last;
		if (!Run2Look.Deaths || told.TryGetValue(nick, out last) && Time.unscaledTime < last + 1f) return;
		told[nick] = Time.unscaledTime;
		Run2BhopHud.Died(nick);
	}
}
