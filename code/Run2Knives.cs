using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Every Bhop Pro knife and hand spinner.
public static class Run2Knives
{
	public class Knife
	{
		public int id, kind; // 0 M9, 1 karambit, 2 butterfly, 3 hand spinner, 4 sword
		public string name;
		public string[] mats; // blade, handle, third part (spinners); empty for the ones built into the arms
	}

	const int Columns = 8, Rows = 7; // of the picture sheet

	static Knife[] all;

	public static Knife[] All
	{
		get
		{
			if (all != null) return all;
			var t = Resources.Load<TextAsset>("Run2/knives/list");
			if (t == null) return new Knife[0];
			return all = t.text.Split('\n').Select(l => l.Trim().Split('|')).Where(p => p.Length == 6).Select(p => new Knife { id = int.Parse(p[0]), kind = int.Parse(p[1]), name = p[2], mats = p.Skip(3).Where(m => m != "").ToArray() }).OrderBy(k => k.id).ToArray();
		}
	}

	public static string[] Names { get { return All.Select(k => k.name).ToArray(); } }

	public static Knife Get(int id) { return All.FirstOrDefault(k => k.id == id); }

	public static Rect Picture(int id) { return new Rect(id % Columns / (float)Columns, 1f - (id / Columns + 1f) / Rows, 1f / Columns, 1f / Rows); }

	static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

	public static Material Mat(string name)
	{
		Material m;
		if (!mats.TryGetValue(name, out m) || m == null) mats[name] = m = Resources.Load<Material>("Run2/knives/" + name) ?? Resources.Load<Material>("Run2/mat/" + name);
		return m;
	}
}
