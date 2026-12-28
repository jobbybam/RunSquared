using UnityEngine;

// Run2's saved looks and display choices (the mod menu changes them).
public static class Run2Look
{
	public static int Knife, Sky, Names, NameColour, Fps, Fov, Cape, Effect, ProLevel, BhopRank; // the levels you chose to show, 0 = your own (Bhop Pro ranks count from 1)
	public static bool ShowHands, Sway, Inspect, Gloves, Legs, RaceGhost, Music, Smooth, FpsCounter, BhopCamera, QuickRespawn, Keystrokes, MotionBlur, Ping, ShareRun2 = true;

	public static string[] Knives { get { return Run2Knives.Names; } }
	public static readonly int[] FpsLimits = { 0, 60, 90, 120, 144, 165, 240, -1 }; // 0 = match the screen, -1 = no limit
	public static readonly float[] Fovs = { 0f, 90f, 100f, 110f, 60f };

	static int Get(string k, int def, int max) { int v = PlayerPrefs.GetInt("run2_" + k, def); return v < (k == "sky" ? -1 : 0) || v > max ? def : v; }

	static void Set(string k, int v) { PlayerPrefs.SetInt("run2_" + k, v); }

	static void Set(string k, bool v) { PlayerPrefs.SetInt("run2_" + k, v ? 1 : 0); }

	static bool ready;

	static readonly string[] Keys = { "knife", "sky", "names", "namecolour", "others", "ghostbody", "fps", "fov", "hands", "sway", "inspect", "gloves", "legs", "soldierlegs", "raceghost", "music", "smooth", "fpscounter" };

	// new code arriving in the middle of a game once blanked every choice and saved it: put the normal ones back, one time
	static void Repair()
	{
		if (PlayerPrefs.GetInt("run2_repaired", 0) == 1) return;
		PlayerPrefs.SetInt("run2_repaired", 1);
		foreach (var k in Keys) if (PlayerPrefs.GetInt("run2_" + k, -9) != 0) return;
		foreach (var k in Keys) PlayerPrefs.DeleteKey("run2_" + k);
		PlayerPrefs.Save();
		Debug.Log("[RUN2] look settings had been wiped, normal ones restored");
	}

	// the phone version's own defaults
	public static void Load()
	{
		Repair();
		if (PlayerPrefs.GetInt("run2_legs_off", 0) == 0) { Set("legs", 0); Set("legs_off", 1); } // off unless you turn them on
		ready = true;
		Knife = Get("knife", 6, 52); Sky = Get("sky", -1, 99); Names = Get("names", 0, 3); NameColour = Get("namecolour", 4, 8);
		Fps = Get("fps", 0, FpsLimits.Length - 1); Fov = Get("fov", 0, Fovs.Length - 1);
		Cape = Get("cape", 0, 17); Effect = Get("effect", 0, 6); ProLevel = Get("prolevel", 0, 999); BhopRank = Get("bhoprank", 0, 19);
		ShowHands = Get("hands", 1, 1) == 1; Sway = Get("sway", 1, 1) == 1; Inspect = Get("inspect", 1, 1) == 1; Gloves = true;
		Legs = Get("legs", 0, 1) == 1;
		RaceGhost = Get("raceghost", 1, 1) == 1;
		Music = Get("music", 1, 1) == 1; Smooth = Get("smooth", 1, 1) == 1; FpsCounter = Get("fpscounter", 0, 1) == 1; BhopCamera = Get("bhopcamera", 0, 1) == 1; QuickRespawn = Get("quickrespawn", 0, 1) == 1;
		Keystrokes = Get("keystrokes", 1, 1) == 1; MotionBlur = Get("motionblur", 0, 1) == 1; Ping = Get("ping", 1, 1) == 1; ShareRun2 = Get("sharerun2", 1, 1) == 1;
	}

	public static void Save()
	{
		if (!ready) return; // nothing loaded yet: saving now would blank everything
		Set("knife", Knife); Set("sky", Sky); Set("names", Names); Set("namecolour", NameColour);
		Set("fps", Fps); Set("fov", Fov);
		Set("cape", Cape); Set("effect", Effect); Set("prolevel", ProLevel); Set("bhoprank", BhopRank);
		Set("hands", ShowHands); Set("sway", Sway); Set("inspect", Inspect); Set("gloves", Gloves);
		Set("legs", Legs); Set("raceghost", RaceGhost);
		Set("music", Music); Set("smooth", Smooth); Set("fpscounter", FpsCounter); Set("bhopcamera", BhopCamera); Set("quickrespawn", QuickRespawn);
		Set("keystrokes", Keystrokes); Set("motionblur", MotionBlur); Set("ping", Ping); Set("sharerun2", ShareRun2);
	}
}
