using System;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class Run2RoomPage : MonoBehaviour
{
	static readonly Vector2 Mid = new Vector2(.5f, .5f), Top = new Vector2(.5f, 1f), Left = new Vector2(0f, .5f), Right = new Vector2(1f, .5f);
	static readonly Color Card = new Color(.1f, .1f, .1f, 1f);
	static Run2RoomPage me;
	static Transform chip;
	static bool wantMaps;

	Transform root, page;
	string shown;
	InputField code, password, own;

	public static bool On { get { return me != null; } }

	public static void Show()
	{
		if (me != null) return;
		var r = Run2Menu.NewCanvas("Run2 room page", 72);
		me = r.gameObject.AddComponent<Run2RoomPage>();
		me.root = r;
		me.Build();
	}

	public static void Hide() { if (me != null) Destroy(me.gameObject); me = null; }

	void OnDestroy() { if (me == this) me = null; }

	string Sign
	{
		get
		{
			return Run2Room.In + "" + Run2Room.Trying + Run2Room.State + Run2Room.Code + Run2Room.MapName + Run2Room.Pictures + Run2Room.Last + Run2Room.Here + string.Join(",", Run2Room.Seats.Select(s => s.id + s.nick + s.ping).ToArray());
		}
	}

	void Update()
	{
		if (Input.GetKeyDown(KeyCode.Escape) && !Run2Settings.Typing) { Hide(); return; }
		if (Sign != shown && !Run2Settings.Typing) Build();
	}

	void Build()
	{
		shown = Sign;
		string c = code != null ? code.text : "", p = password != null ? password.text : "", o = own != null ? own.text : "";
		if (page != null) Destroy(page.gameObject);
		page = Run2Menu.Box("page", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Mid, new Color(.03f, .03f, .03f, .97f));
		Words(page, "PRIVATE ROOM", 0f, 520f, 1400f, 90f, 60, TextAnchor.MiddleCenter, Color.white).fontStyle = FontStyle.Bold;
		if (Run2Room.In) Inside();
		else if (Run2Room.Trying)
		{
			Words(page, Run2Room.State, 0f, 60f, 1400f, 80f, 40, TextAnchor.MiddleCenter, Color.white);
			Press(page, "CANCEL", 0f, -80f, 320f, 86f, Run2Menu.Grey, Color.white, () => { Run2Room.Leave(); Build(); });
		}
		else
		{
			var make = Run2Menu.Round("make", page, Mid, Mid, new Vector2(-400f, 90f), new Vector2(760f, 620f), Mid, Card);
			Words(make, "MAKE A ROOM", 0f, 240f, 700f, 60f, 40, TextAnchor.MiddleCenter, Color.white).fontStyle = FontStyle.Bold;
			Words(make, "You get a code to give to your friends,\nand you pick the maps.", 0f, 140f, 700f, 100f, 28, TextAnchor.MiddleCenter, Run2Menu.Sub);
			own = Field(make, 20f, "Password (optional)", 24, o);
			Press(make, "MAKE ROOM", 0f, -210f, 560f, 96f, Color.white, Run2Menu.Ink, () => { Run2Room.Create(own.text.Trim()); Build(); });

			var join = Run2Menu.Round("join", page, Mid, Mid, new Vector2(400f, 90f), new Vector2(760f, 620f), Mid, Card);
			Words(join, "JOIN A FRIEND", 0f, 240f, 700f, 60f, 40, TextAnchor.MiddleCenter, Color.white).fontStyle = FontStyle.Bold;
			code = Field(join, 120f, "Room code", 8, c);
			code.onValidateInput = (t, i, ch) => char.IsLetterOrDigit(ch) ? char.ToUpperInvariant(ch) : '\0';
			password = Field(join, 10f, "Password, if it has one", 24, p);
			Press(join, "JOIN", 0f, -210f, 560f, 96f, Color.white, Run2Menu.Ink, () => { Run2Room.Enter(code.text, password.text.Trim()); Build(); });
			if (Run2Room.Last != "") Words(page, Run2Room.Last, 0f, -270f, 1500f, 50f, 32, TextAnchor.MiddleCenter, Color.white);
		}
		Press(page, "BACK", 0f, -510f, 420f, 86f, Color.white, Run2Menu.Ink, Hide);
	}

	void Inside()
	{
		bool host = Run2Room.IsHost;
		var left = Run2Menu.Round("room", page, Mid, Mid, new Vector2(-400f, 60f), new Vector2(760f, 760f), Mid, Card);
		Words(left, "ROOM CODE", 0f, 320f, 700f, 40f, 28, TextAnchor.MiddleCenter, Run2Menu.Sub);
		Words(left, Run2Room.Code, 0f, 245f, 700f, 100f, 86, TextAnchor.MiddleCenter, Color.white).fontStyle = FontStyle.Bold;
		Press(left, "COPY CODE", 0f, 155f, 320f, 66f, Run2Menu.Grey, Color.white, () => { GUIUtility.systemCopyBuffer = Run2Room.Code; Run2Settings.Say("Code copied"); });
		Words(left, Run2Room.Password != "" ? "Password: " + Run2Room.Password : "No password", 0f, 90f, 700f, 40f, 28, TextAnchor.MiddleCenter, Run2Menu.Sub);
		Words(left, Run2Room.MapName != "" ? "Map: " + Run2Room.MapName : host ? "Pick any map, and everyone goes there" : "Waiting for the host to pick a map", 0f, 20f, 700f, 50f, 32, TextAnchor.MiddleCenter, Color.white);
		float y = -50f;
		if (host)
		{
			Press(left, "PICK A MAP", 0f, y, 560f, 68f, Color.white, Run2Menu.Ink, PickMap); y -= 78f;
			Press(left, "RACE: SPEEDRUN", -143f, y, 274f, 68f, Color.white, Run2Menu.Ink, () => { Hide(); Run2Race.StartWithFriends(0); }).fontSize = 25;
			Press(left, "RACE: SURF", 143f, y, 274f, 68f, Color.white, Run2Menu.Ink, () => { Hide(); Run2Race.StartWithFriends(2); }).fontSize = 25; y -= 78f;
		}
		if (Run2Room.MapName != "" && !Run2Room.Here) { Press(left, "GO TO THE MAP", 0f, y, 560f, 68f, host ? Run2Menu.Grey : Color.white, host ? Color.white : Run2Menu.Ink, Run2Room.GoThere); y -= 73f; }
		if (host) { Press(left, "Own capes and pictures: " + (Run2Room.Pictures ? "ON" : "OFF"), 0f, y, 560f, 58f, Run2Menu.Grey, Color.white, () => Run2Room.SetPictures(!Run2Room.Pictures)); }
		Press(left, host ? "CLOSE ROOM" : "LEAVE ROOM", 0f, -345f, 560f, 58f, new Color(1f, 1f, 1f, .08f), Color.white, () => { Hide(); Run2Room.Leave(); });

		var right = Run2Menu.Round("people", page, Mid, Mid, new Vector2(400f, 60f), new Vector2(760f, 760f), Mid, Card);
		Words(right, "PLAYERS  " + Run2Room.Seats.Count + " / " + Run2Room.Most, 0f, 335f, 700f, 50f, 32, TextAnchor.MiddleLeft, Color.white).fontStyle = FontStyle.Bold;
		for (int i = 0; i < Run2Room.Seats.Count; i++)
		{
			var s = Run2Room.Seats[i];
			var row = Run2Menu.Round("player " + s.nick, right, Mid, Mid, new Vector2(0f, 275f - i * 56f), new Vector2(720f, 50f), Mid, new Color(1f, 1f, 1f, .07f));
			Run2Menu.Words(Run2Menu.Rect("name", row, Left, Left, new Vector2(20f, 0f), new Vector2(380f, 50f), Left), s.nick, 28, TextAnchor.MiddleLeft, Color.white);
			Run2Menu.Words(Run2Menu.Rect("ping", row, Right, Right, new Vector2(-150f, 0f), new Vector2(140f, 50f), Right), s.id == 1 ? "HOST" : s.ping < 0 ? "-" : s.ping + " ms", 24, TextAnchor.MiddleRight, Run2Menu.Sub);
			if (host && s.id != 1) { int id = s.id; Press(row, "KICK", 290f, 0f, 120f, 38f, Run2Menu.Grey, Color.white, () => Run2Room.KickId(id)).fontSize = 20; }
		}
	}

	static void PickMap()
	{
		Hide();
		wantMaps = true;
		if (SceneManager.GetActiveScene().name != "MenuScene") SceneManager.LoadScene("MenuScene");
	}

	public static void Chip()
	{
		bool menu = SceneManager.GetActiveScene().name == "MenuScene";
		if (menu && wantMaps && Run2MapPage.Open()) wantMaps = false;
		bool want = menu && (Run2Room.In || Run2Room.Trying) && !On;
		if (!want) { if (chip != null) Destroy(chip.gameObject); chip = null; return; }
		string words = Run2Room.In ? "ROOM " + Run2Room.Code + "    " + Run2Room.Seats.Count + (Run2Room.Seats.Count == 1 ? " PLAYER" : " PLAYERS") : "JOINING ROOM...";
		if (chip != null && chip.name == words) return;
		if (chip != null) Destroy(chip.gameObject);
		chip = Run2Menu.NewCanvas(words, 40);
		var b = Run2Menu.Round("chip", chip, new Vector2(.5f, 0f), new Vector2(.5f, 0f), new Vector2(0f, 18f), new Vector2(560f, 70f), new Vector2(.5f, 0f), Color.white);
		Run2Menu.Words(b, words, 30, TextAnchor.MiddleCenter, Run2Menu.Ink).fontStyle = FontStyle.Bold;
		Run2Menu.Click(b.gameObject.AddComponent<Button>(), Show);
	}

	static Text Words(Transform on, string s, float x, float y, float w, float h, int size, TextAnchor side, Color c)
	{
		return Run2Menu.Words(Run2Menu.Rect("words", on, Mid, Mid, new Vector2(x, y), new Vector2(w, h), Mid), s, size, side, c);
	}

	static Text Press(Transform on, string s, float x, float y, float w, float h, Color back, Color ink, Action click)
	{
		var b = Run2Menu.Round("press " + s, on, Mid, Mid, new Vector2(x, y), new Vector2(w, h), Mid, back);
		var t = Run2Menu.Words(b, s, h > 75f ? 34 : 28, TextAnchor.MiddleCenter, ink);
		t.fontStyle = FontStyle.Bold;
		Run2Menu.Click(b.gameObject.AddComponent<Button>(), click);
		return t;
	}

	static InputField Field(Transform on, float y, string hint, int most, string now)
	{
		var b = Run2Menu.Round("field " + hint, on, Mid, Mid, new Vector2(0f, y), new Vector2(560f, 84f), Mid, new Color(.2f, .2f, .2f, 1f));
		var t = Run2Menu.Words(Run2Menu.Rect("in", b, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-48f, -10f), Mid), "", 36, TextAnchor.MiddleLeft, Color.white);
		var h = Run2Menu.Words(Run2Menu.Rect("hint", b, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-48f, -10f), Mid), hint, 30, TextAnchor.MiddleLeft, Run2Menu.Sub);
		((Run2Text)t).Raw = true;
		t.supportRichText = false;
		var f = b.gameObject.AddComponent<InputField>();
		f.textComponent = t;
		f.placeholder = h;
		f.characterLimit = most;
		f.navigation = new Navigation { mode = Navigation.Mode.None };
		f.text = now;
		return f;
	}
}
