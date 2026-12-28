using System.Collections.Generic;
using System.Linq;
using runpro.SO;
using UnityEngine;
using UnityEngine.SceneManagement;

// Sky choice, frame limit, and the Bhop Pro music.
public class Run2World : MonoBehaviour
{
	static readonly string[] RadioExtras = { "Menu", "Helena", "Dancin", "Mood", "Beyond Space", "Ether", "Ambient Two" };

	static Run2World me;

	string[] skies = new string[0];
	Color[] skyLight = new Color[0];
	Material mapSky, mine;
	Color mapLight;
	UnityEngine.Rendering.AmbientMode mapMode;
	int limitSet = -1;
	AudioSource player;
	PrefsSO prefs;
	Dictionary<string, string> tracks;
	bool playing, skipped;
	float wait;

	public static string Playing { get { return me != null && me.playing && me.player.clip != null ? me.player.clip.name : ""; } }

	void Awake()
	{
		me = this;
		player = gameObject.AddComponent<AudioSource>();
		player.loop = true;
		player.playOnAwake = false;
		player.spatialBlend = 0f;
		SceneManager.sceneLoaded += OnScene;
	}

	void OnDestroy() { SceneManager.sceneLoaded -= OnScene; }

	void OnScene(Scene s, LoadSceneMode mode)
	{
		if (mode == LoadSceneMode.Additive) return;
		mapSky = mine = null;
		var changer = Resources.FindObjectsOfTypeAll<SkyboxChanger>().FirstOrDefault(c => c.gameObject.scene == s); // before it is removed
		if (changer != null) { skies = changer.skyboxNames; skyLight = changer.ambientColors.Select(l => new Color(l.r * changer.colorMultiplier, l.g * changer.colorMultiplier, l.b * changer.colorMultiplier, l.a)).ToArray(); }
		skipped = false;
		wait = 0f;
		AddSongs();
	}

	public static string[] SkyNames()
	{
		if (me == null) return new string[0];
		return me.skies.Select(n => n.Replace('_', ' ').Replace("Sunless BlueSky 01", "Blue Sky").Replace("Day Sun ", "").Replace("Night Moon Mid", "Night")).ToArray();
	}

	void Update()
	{
		if (SceneManager.GetActiveScene().name == "GameScene") Sky();
		Limit();
		if ((wait -= Time.unscaledDeltaTime) > 0f) return;
		wait = .5f;
		MapMusic();
	}

	void Sky()
	{
		int want = Run2Look.Sky;
		if (want < 0 || want >= skies.Length)
		{
			if (mine != null && RenderSettings.skybox == mine) Set(mapSky, mapMode, mapLight); // back to the map's own
			mine = null;
			return;
		}
		var m = Resources.Load<Material>("Skyboxes/" + skies[want]);
		if (m == null || m == mine && RenderSettings.skybox == mine) return;
		if (RenderSettings.skybox != mine || mine == null) { mapSky = RenderSettings.skybox; mapMode = RenderSettings.ambientMode; mapLight = RenderSettings.ambientLight; }
		mine = m;
		Set(m, UnityEngine.Rendering.AmbientMode.Flat, want < skyLight.Length ? skyLight[want] : mapLight);
	}

	static void Set(Material sky, UnityEngine.Rendering.AmbientMode mode, Color light)
	{
		RenderSettings.skybox = sky;
		RenderSettings.ambientMode = mode;
		RenderSettings.ambientLight = light;
		Run2Lights.Ambient(); // a Bhop Pro map keeps its own light under any sky
		RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Skybox;
		if (!Run2Lights.Has) DynamicGI.UpdateEnvironment();
	}

	void Limit()
	{
		int want = Run2Look.FpsLimits[Run2Look.Fps];
		if (want == 0)
		{
			if (limitSet != 0) { Application.targetFrameRate = -1; QualitySettings.vSyncCount = 1; }
			limitSet = 0;
			return;
		}
		if (Application.targetFrameRate != want) Application.targetFrameRate = want;
		if (QualitySettings.vSyncCount != 0) QualitySettings.vSyncCount = 0; // otherwise the limit is ignored
		limitSet = want;
	}

	// ---- music: each Bhop Pro map plays its own track, the radio carries on afterwards

	static void AddSongs()
	{
		var r = RadioSystem.i;
		if (r == null || r.listSounds == null || r.listSounds.Any(s => s.soundName.StartsWith("Bhop Pro "))) return;
		var more = new List<Sound>(r.listSounds);
		foreach (var n in RadioExtras)
		{
			var c = Resources.Load<AudioClip>("Run2/music/" + n);
			if (c != null) more.Add(new Sound { soundName = "Bhop Pro " + n, soundClip = c, soundVolume = 1f, soundPitch = 1f });
		}
		r.listSounds = more.ToArray();
		Run2Songs.Join();
	}

	AudioClip Track()
	{
		if (!Run2Maps.Active) return null;
		if (tracks == null)
		{
			tracks = new Dictionary<string, string>();
			var t = Resources.Load<TextAsset>("Run2/music");
			if (t != null) foreach (var l in t.text.Split('\n')) { var p = l.Trim().Split('='); if (p.Length == 2) tracks[p[0]] = p[1]; }
		}
		string name;
		return tracks.TryGetValue(Run2Maps.Current, out name) ? Resources.Load<AudioClip>("Run2/music/" + name) : null;
	}

	public static void MusicChanged() { if (me != null) { me.skipped = false; me.wait = 0f; } }

	void MapMusic()
	{
		if (prefs == null) prefs = Resources.FindObjectsOfTypeAll<PrefsSO>().FirstOrDefault();
		var r = RadioSystem.i;
		// the player picked a radio song: leave them to it on this map
		if (playing && r != null && r.activeSource != null && r.activeSource.isPlaying)
		{
			if (r.pauseManual) skipped = true;
			else r.ManualPause(true);
		}
		var c = Run2Look.Music && !skipped && prefs != null && prefs.isMusicActive ? Track() : null;
		if (c == null)
		{
			if (!playing) return;
			playing = false;
			player.Stop();
			if (r == null) return;
			if (skipped) r.pauseManual = false;
			else r.ManualPause(false);
			return;
		}
		if (playing && player.clip == c) return;
		if (r != null)
		{
			if (!playing && r.pauseManual) return; // they paused the radio themselves
			r.ManualPause(true);
		}
		player.clip = c;
		player.Play();
		playing = true;
	}
}
