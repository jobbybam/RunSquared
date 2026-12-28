using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

public static class Run2Stars
{
	static Dictionary<string, float[]> times;
	static Dictionary<string, string> rooms;

	public static Dictionary<string, string> Rooms { get { Read(); return rooms; } }

	static void Read()
	{
		if (rooms != null) return;
		rooms = new Dictionary<string, string>();
		times = new Dictionary<string, float[]>();
		string file = Path.Combine(Application.streamingAssetsPath, "bhop", "stars.txt");
		if (!File.Exists(file)) return;
		foreach (var l in File.ReadAllLines(file))
		{
			var p = l.Split('\t');
			if (p.Length < 4) continue;
			times[p[0]] = new[] { float.Parse(p[1], CultureInfo.InvariantCulture), float.Parse(p[2], CultureInfo.InvariantCulture) };
			rooms[p[0]] = p[3];
		}
	}

	static Sprite star;

	static Sprite Star
	{
		get
		{
			if (star != null) return star;
			return star = Run2BhopHud.Draw((x, y) =>
			{
				const float Part = Mathf.PI * 2f / 5f, Out = .96f, In = .42f;
				y += .06f;
				float a = Mathf.Abs(Mathf.Repeat(Mathf.Atan2(x, y) + Part / 2f, Part) - Part / 2f), r = Mathf.Sqrt(x * x + y * y);
				var p = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
				Vector2 tip = new Vector2(Out, 0f), dent = new Vector2(Mathf.Cos(Part / 2f), Mathf.Sin(Part / 2f)) * In, edge = dent - tip;
				return (edge.x * (p.y - tip.y) - edge.y * (p.x - tip.x)) / edge.magnitude * 64f;
			});
		}
	}

	public static readonly Color Lit = new Color(1f, .8f, .2f), Unlit = new Color(1f, 1f, 1f, .16f);

	public static RectTransform Row(Transform on, Vector2 anchor, Vector2 at, float size, int lit)
	{
		var mid = new Vector2(.5f, .5f);
		var row = Run2Menu.Rect("stars", on, anchor, anchor, at, new Vector2(size * 3.4f, size), mid);
		for (int i = 0; i < 3; i++)
		{
			var s = Run2Menu.Box("star " + i, row, mid, mid, new Vector2((i - 1) * size * 1.15f, 0f), new Vector2(size, size), mid, i < lit ? Lit : Unlit).GetComponent<Image>();
			s.sprite = Star;
			s.raycastTarget = false;
		}
		return row;
	}

	public static int Count(string map, int ms)
	{
		Read();
		float[] t;
		if (ms <= 0 || !times.TryGetValue(map, out t)) return 0;
		float s = ms / 1000f;
		return s <= t[0] ? 3 : s <= t[1] ? 2 : 1;
	}
}
