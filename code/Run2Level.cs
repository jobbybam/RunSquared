using UnityEngine;

// Bhop Pro's own levels. Every new block you touch gives points, more the faster you are going;
// your total points and the number of runs you have played decide the rank.
public static class Run2Level
{
	static readonly string[] Names =
	{
		"Unranked", "Silver I", "Silver II", "Silver III", "Silver IV", "Silver Bhoper", "Silver Bhoper Master", "Gold Bhoper I", "Gold Bhoper II", "Gold Bhoper III", "Gold Bhoper Master",
		"Master Bhoper 1", "Master Bhoper 2", "Master Bhoper Elite", "Distinguished Master Bhoper", "Legendary Bhoper", "Legendary Bhop Master", "Supreme Bhoper First Class", "The Bhop Pro"
	};
	static readonly int[] NeedPoints = { 0, 250, 1500, 2000, 4000, 7000, 11000, 18000, 29000, 46000, 65000, 95000, 126000, 156000, 198000, 248000, 316000, 398000, 500000 };
	static readonly int[] NeedRuns = { 0, 0, 0, 0, 10, 20, 40, 80, 160, 200, 250, 300, 450, 500, 550, 600, 700, 750, 800 };

	static Run2Zone last;

	public static int RunPoints { get; private set; }

	public static int LastPoints { get; private set; } // of the run that just ended

	public static int Points { get { return PlayerPrefs.GetInt("run2_level_points", 0); } }

	public static int Runs { get { return PlayerPrefs.GetInt("run2_level_runs", 0); } }

	public static int Rank
	{
		get
		{
			int r = 0, points = Points, runs = Runs;
			while (r + 1 < Names.Length && points >= NeedPoints[r + 1] && runs >= NeedRuns[r + 1]) r++;
			return r;
		}
	}

	public static string Name(int rank) { return Names[Mathf.Clamp(rank, 0, Names.Length - 1)]; }

	public static string Next()
	{
		int r = Rank + 1;
		if (r >= Names.Length) return Points.ToString("N0") + " points";
		string s = "Next: " + Names[r] + "   " + Points.ToString("N0") + " / " + NeedPoints[r].ToString("N0") + " points";
		return NeedRuns[r] > 0 ? s + "   " + Runs + " / " + NeedRuns[r] + " runs" : s;
	}

	public static void RunReset()
	{
		RunPoints = 0;
		last = null;
	}

	public static float Worth = 1f; // casual on Easy counts for less

	public static void Land(Run2Zone block, float speed)
	{
		if (block == last) return;
		last = block;
		RunPoints += Mathf.RoundToInt(Mathf.RoundToInt(speed) * block.points * Worth);
	}

	// a run is over, by a fall or at the finish
	public static void Ended()
	{
		int before = Rank;
		LastPoints = RunPoints;
		PlayerPrefs.SetInt("run2_level_points", Points + RunPoints);
		PlayerPrefs.SetInt("run2_level_runs", Runs + 1);
		PlayerPrefs.Save();
		int now = Rank;
		if (now <= before) return;
		Run2Settings.Say("New rank: " + Names[now]);
		Run2Online.RankChanged();
	}

	// ---- Bhop Pro's pictures

	static readonly Sprite[] badges = new Sprite[19], faces = new Sprite[35];

	static Sprite Cut(Sprite[] kept, int i, string sheet, int columns, int rows)
	{
		if (i < 0 || i >= kept.Length) return null;
		if (kept[i] != null) return kept[i];
		var t = Resources.Load<Texture2D>("Run2/" + sheet);
		if (t == null) return null;
		float w = (float)t.width / columns, h = (float)t.height / rows;
		return kept[i] = Sprite.Create(t, new Rect(i % columns * w, t.height - (i / columns + 1) * h, w, h), new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect);
	}

	public static Sprite Badge(int rank) { return Cut(badges, rank, "ranks", 4, 5); }

	public static Sprite Face(int avatar) { return Cut(faces, avatar, "avatars", 7, 5); }
}
