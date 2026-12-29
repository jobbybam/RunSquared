using System;
using System.Linq;
using UnityEngine;

public enum Run2Bind { Forward, Back, Left, Right, Jump, Restart, Reload, Inspect, Third, Freecam, Spectate, WatchTop, Emotes, AutoJump, AutoWalk, Players, Bots, Chat, Radio, Mouse, Swap }

public static class Run2Keys
{
	public static readonly string[] Labels =
	{
		"Forward", "Back", "Left", "Right", "Jump", "Restart", "Reload the M4A1-S", "Inspect", "Third person", "Freecam", "Spectate", "Watch the top run",
		"Emotes  (hold)", "Auto jump", "Auto walk", "Player list  (hold)", "Bots on Industrial", "Chat", "Radio", "Free the mouse  (hold)", "Swap weapon"
	};

	static readonly KeyCode[] Normal =
	{
		KeyCode.W, KeyCode.S, KeyCode.A, KeyCode.D, KeyCode.Space, KeyCode.R, KeyCode.X, KeyCode.F, KeyCode.B, KeyCode.V, KeyCode.T, KeyCode.L,
		KeyCode.G, KeyCode.J, KeyCode.H, KeyCode.Tab, KeyCode.K, KeyCode.C, KeyCode.M, KeyCode.LeftAlt, KeyCode.Q
	};

	static readonly KeyCode[] All = ((KeyCode[])Enum.GetValues(typeof(KeyCode))).Distinct().Where(k => k != KeyCode.None && k != KeyCode.Escape && k != KeyCode.F1 && k != KeyCode.Mouse0 && k != KeyCode.Mouse1 && k < KeyCode.JoystickButton0).ToArray();

	static KeyCode[] now;
	static int waiting = -1, quiet = -9;

	public static int Version { get; private set; }
	public static int Waiting { get { return waiting; } }

	public static bool Busy { get { return waiting >= 0 || Time.frameCount <= quiet + 1; } }

	static void Load()
	{
		now = Normal.Select((k, i) => (KeyCode)PlayerPrefs.GetInt("run2_key_" + (Run2Bind)i, (int)k)).ToArray();
		for (int i = 0; i < now.Length; i++) if (!All.Contains(now[i])) now[i] = Normal[i];
		int s = (int)Run2Bind.Swap;
		if (!PlayerPrefs.HasKey("run2_key_Swap")) now[s] = new[] { KeyCode.Q, KeyCode.Z, KeyCode.N, KeyCode.Y, KeyCode.U }.FirstOrDefault(k => !now.Take(s).Contains(k));
		if (now[s] == KeyCode.None) now[s] = KeyCode.Q;
	}

	public static bool Free(KeyCode k) { if (now == null) Load(); return !now.Contains(k); }

	public static KeyCode Get(Run2Bind b) { if (now == null) Load(); return now[(int)b]; }

	public static bool Down(Run2Bind b) { return Input.GetKeyDown(Get(b)); }

	public static bool Held(Run2Bind b) { return Input.GetKey(Get(b)); }

	public static void Wait(int i) { waiting = waiting == i ? -1 : i; Version++; }

	public static void Stop() { if (waiting < 0) return; waiting = -1; quiet = Time.frameCount; Version++; }

	public static void Reset()
	{
		now = (KeyCode[])Normal.Clone();
		waiting = -1;
		Save();
	}

	static void Save()
	{
		for (int i = 0; i < now.Length; i++) PlayerPrefs.SetInt("run2_key_" + (Run2Bind)i, (int)now[i]);
		PlayerPrefs.Save();
		Version++;
	}

	public static void Listen()
	{
		if (waiting < 0) return;
		if (Input.GetKeyDown(KeyCode.Escape)) { Stop(); return; }
		foreach (var k in All)
		{
			if (!Input.GetKeyDown(k)) continue;
			if (now == null) Load();
			int other = Array.IndexOf(now, k);
			if (other >= 0) now[other] = now[waiting];
			now[waiting] = k;
			waiting = -1;
			quiet = Time.frameCount;
			Save();
			return;
		}
	}

	public static bool OldKeys
	{
		get
		{
			bool same = true;
			for (int i = 0; i < 4; i++) same &= Get((Run2Bind)i) == Normal[i];
			if (same) return false;
			return Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.D)
				|| Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.RightArrow);
		}
	}

	public static string Name(Run2Bind b)
	{
		var k = Get(b);
		string s = k.ToString();
		if (s.StartsWith("Alpha")) return s.Substring(5);
		if (s.StartsWith("Keypad")) return "NUM " + s.Substring(6).ToUpperInvariant();
		if (s.StartsWith("Mouse")) return "MOUSE " + (int.Parse(s.Substring(5)) + 1);
		switch (k)
		{
			case KeyCode.LeftAlt: return "ALT";
			case KeyCode.RightAlt: return "R ALT";
			case KeyCode.LeftShift: return "SHIFT";
			case KeyCode.RightShift: return "R SHIFT";
			case KeyCode.LeftControl: return "CTRL";
			case KeyCode.RightControl: return "R CTRL";
			case KeyCode.UpArrow: return "UP";
			case KeyCode.DownArrow: return "DOWN";
			case KeyCode.LeftArrow: return "LEFT";
			case KeyCode.RightArrow: return "RIGHT";
			case KeyCode.Return: return "ENTER";
			case KeyCode.BackQuote: return "`";
			case KeyCode.Comma: return ",";
			case KeyCode.Period: return ".";
			case KeyCode.Slash: return "/";
			case KeyCode.Semicolon: return ";";
			case KeyCode.Quote: return "'";
			case KeyCode.LeftBracket: return "[";
			case KeyCode.RightBracket: return "]";
			case KeyCode.Minus: return "-";
			case KeyCode.Equals: return "=";
		}
		return s.ToUpperInvariant();
	}
}
