using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

public static class Run2Words
{
	public const int English = 0, Russian = 2;

	static int on = -1;
	static Dictionary<string, string> table;
	static readonly List<KeyValuePair<Regex, string>> shapes = new List<KeyValuePair<Regex, string>>();
	static readonly Dictionary<string, string> asked = new Dictionary<string, string>();
	static readonly List<KeyValuePair<Text, string>> labels = new List<KeyValuePair<Text, string>>();
	static readonly Regex tail = new Regex(@"^(.+?)(  \(.*\)|  <size=\d+>.*</size>)$");

	public static bool On { get { if (on < 0) on = PlayerPrefs.GetString("GameLang", "") == "ru" ? 1 : 0; return on == 1; } }

	public static void Changed()
	{
		on = -1;
		foreach (var t in Resources.FindObjectsOfTypeAll<Run2Text>()) t.Again();
		labels.RemoveAll(l => l.Key == null);
		foreach (var l in labels) l.Key.text = T(l.Value);
	}

	public static void Pick(bool russian)
	{
		if (russian == On && PlayerPrefs.GetString("GameLang", "") == (russian ? "ru" : "en")) return;
		var all = Resources.Load<runpro.SO.TranslateSO>("TranslateSO");
		if (all == null) return;
		all.Load();
		all.ChangeLang(russian ? Russian : English);
		PlayerPrefs.Save();
		var here = Object.FindObjectOfType<TranslateSystem>(true);
		if (here != null) here.Run2Again();
		Changed();
	}

	public static void Label(Text t, string words)
	{
		labels.RemoveAll(l => l.Key == null || l.Key == t);
		labels.Add(new KeyValuePair<Text, string>(t, words));
		t.text = T(words);
	}

	static void Load()
	{
		table = new Dictionary<string, string>();
		var file = Resources.Load<TextAsset>("Run2/russian");
		if (file == null) return;
		foreach (var line in file.text.Replace("\r", "").Split('\n'))
		{
			int at = line.IndexOf(" => ");
			if (at < 1) continue;
			string from = line.Substring(0, at), to = line.Substring(at + 4).Replace("\\n", "\n");
			if (from[0] == '~') shapes.Add(new KeyValuePair<Regex, string>(new Regex(from.Substring(1), RegexOptions.Singleline), to));
			else table[from.Replace("\\n", "\n")] = to;
		}
	}

	public static string T(string s)
	{
		if (!On || string.IsNullOrEmpty(s)) return s;
		if (table == null) Load();
		string to;
		if (table.TryGetValue(s, out to) || asked.TryGetValue(s, out to)) return to;
		bool letters = false;
		foreach (char c in s) if (c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z') { letters = true; break; }
		if (!letters) return s;
		to = s;
		bool found = false;
		foreach (var p in shapes)
		{
			if (!p.Key.IsMatch(s)) continue;
			to = p.Key.Replace(s, p.Value);
			found = true;
			break;
		}
		if (!found)
		{
			var m = tail.Match(s);
			string first;
			if (m.Success && table.TryGetValue(m.Groups[1].Value, out first)) to = first + m.Groups[2].Value;
		}
		if (asked.Count > 500) asked.Clear();
		asked[s] = to;
		return to;
	}
}

public class Run2Text : Text
{
	string said = "";
	int full, small;
	bool look;

	[System.NonSerialized] public bool Raw;

	public override string text
	{
		get { return base.text; }
		set
		{
			if (value == null) value = "";
			if (said == value && base.text.Length > 0) return;
			said = value;
			base.text = Raw ? value : Run2Words.T(value);
			look = true;
		}
	}

	public void Again()
	{
		if (Raw) return;
		base.text = Run2Words.T(said);
		look = true;
	}

	void LateUpdate()
	{
		if (fontSize != small) { full = fontSize; look = true; }
		if (!look) return;
		look = false;
		if (small != 0 && fontSize != full) fontSize = full;
		small = full;
		if (!Run2Words.On || Raw || said == base.text || horizontalOverflow != HorizontalWrapMode.Overflow) return;
		float room = rectTransform.rect.width - 12f, need = preferredWidth;
		if (room < 40f || need <= room) return;
		fontSize = small = Mathf.Max(Mathf.CeilToInt(full * .55f), Mathf.FloorToInt(full * room / need));
	}
}
