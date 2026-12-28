using System.Collections.Generic;
using System.IO;
using System.Linq;
using runpro.SO;
using UnityEngine;
using UnityEngine.SceneManagement;

// Your best run on each map, as a ghost to race. Kept on this PC only, never sent anywhere.
[DefaultExecutionOrder(90)]
public class Run2Ghost : MonoBehaviour
{
	struct Spot { public Vector3 at; public float yaw; }

	const int Magic = 0x4b4d4731, MaxSpots = 7500; // 25 a second: five minutes

	public static GhostPlayer Mine;

	static Run2Ghost me;

	readonly List<Spot> run = new List<Spot>();
	List<Spot> best = new List<Spot>();
	int steps, bestMs;
	bool running, broken;
	string key = "";
	float stepTime;
	FirstPersonController fpc;
	InputManager input;
	Vector3 last;

	public static string BestText { get { return me == null || me.bestMs == 0 ? "" : Run2Maps.Clock(me.bestMs); } }

	public static int BestMs { get { return me == null ? 0 : me.bestMs; } }

	static string Folder { get { return Path.Combine(Application.persistentDataPath, "run2_ghosts"); } }

	void Awake()
	{
		me = this;
		Mine = null;
		SceneManager.sceneLoaded += OnScene;
	}

	void OnDestroy() { SceneManager.sceneLoaded -= OnScene; }

	void OnScene(Scene s, LoadSceneMode mode)
	{
		if (mode == LoadSceneMode.Additive) return;
		fpc = null;
		input = null;
		key = "";
		running = false;
		best.Clear();
		bestMs = 0;
	}

	// back at the start line
	public static void RunReset(InputManager gameInput)
	{
		if (me == null) return;
		me.input = gameInput;
		me.running = me.broken = false;
		me.steps = 0;
		me.run.Clear();
		string k = Key();
		if (k != me.key) { me.key = k; me.Read(); }
	}

	// carrying on from a checkpoint is not a whole run
	public static void Checkpoint() { if (me != null) me.broken = true; }

	static string Key()
	{
		string how = Run2Maps.Active ? "b_" : "r_", id;
		if (Run2Maps.Active) id = "bhop_" + Run2Maps.Current;
		else
		{
			var m = Resources.FindObjectsOfTypeAll<LastMapSO>().FirstOrDefault();
			id = m == null ? "" : "" + m.LastMapId;
		}
		return how + new string(id.Where(c => char.IsLetterOrDigit(c) || c == '-' || c == '_').Take(48).ToArray());
	}

	// Called just before each movement step.
	public static void Step(FirstPersonController f)
	{
		if (me == null || me.input == null || !me.input.firstInput) return;
		me.fpc = f;
		if (!me.running)
		{
			me.running = true;
		}
		if (me.steps % 2 == 0 && me.run.Count < MaxSpots) me.run.Add(new Spot { at = f.transform.position, yaw = f.transform.eulerAngles.y });
		me.steps++;
		me.stepTime = Time.fixedTime;
	}

	// The run reached the finish: keep it if it is the fastest here.
	public static void Finished()
	{
		if (me == null || !me.running) return;
		me.running = false;
		int ms = me.steps * 20;
		if (me.broken || me.run.Count < 10 || me.run.Count >= MaxSpots || me.key.Length < 3 || me.bestMs > 0 && ms >= me.bestMs) return;
		me.best = new List<Spot>(me.run);
		me.bestMs = ms;
		me.Write();
	}

	// the best run here, to watch
	public static Run2Replay Best()
	{
		if (me == null || me.best.Count < 11) return null;
		var r = new Run2Replay();
		for (int i = 0; i < me.best.Count; i++) r.spots.Add(new Run2Replay.Spot { t = i * .04f, at = me.best[i].at, yaw = me.best[i].yaw });
		return r;
	}

	void Write()
	{
		try
		{
			Directory.CreateDirectory(Folder);
			using (var w = new BinaryWriter(File.Create(Path.Combine(Folder, key + ".kmg"))))
			{
				w.Write(Magic); w.Write(best.Count); w.Write(bestMs);
				foreach (var s in best) { w.Write(s.at.x); w.Write(s.at.y); w.Write(s.at.z); w.Write(s.yaw); }
			}
		}
		catch (IOException e) { Debug.LogWarning("[RUN2] ghost not saved: " + e.Message); }
	}

	void Read()
	{
		best = new List<Spot>();
		bestMs = 0;
		string file = Path.Combine(Folder, key + ".kmg");
		if (!File.Exists(file)) return;
		try
		{
			using (var r = new BinaryReader(File.OpenRead(file)))
			{
				if (r.ReadInt32() != Magic) return;
				int n = r.ReadInt32(), ms = r.ReadInt32();
				if (n <= 0 || n > MaxSpots || ms <= 0) return;
				var l = new List<Spot>(n);
				for (int i = 0; i < n; i++) l.Add(new Spot { at = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()), yaw = r.ReadSingle() });
				best = l;
				bestMs = ms;
			}
		}
		catch (IOException e) { Debug.LogWarning("[RUN2] ghost not read: " + e.Message); }
	}

	bool Make()
	{
		var spawner = FindObjectOfType<GhostSpawner>();
		if (spawner == null || spawner.ghostPlayer == null) return false;
		bool was = spawner.ghostPlayer.activeSelf;
		spawner.ghostPlayer.SetActive(false);
		var go = Instantiate(spawner.ghostPlayer);
		spawner.ghostPlayer.SetActive(was && !Run2Maps.Active);
		go.name = "Run2 own ghost";
		Mine = go.GetComponent<GhostPlayer>();
		Mine.playing = false;
		Mine.nick = "you";
		foreach (var c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false; // you can run through it
		foreach (var b in go.GetComponentsInChildren<Rigidbody>(true)) b.isKinematic = true;
		if (Mine.ghostLevelText != null) Mine.ghostLevelText.gameObject.SetActive(false);
		if (Mine.ghostLevelImage != null) Mine.ghostLevelImage.gameObject.SetActive(false);
		return true;
	}

	void Update()
	{
		bool want = Run2Look.RaceGhost && running && best.Count > 10 && fpc != null;
		if (Mine == null && (!want || !Make())) return;
		float t = (Mathf.Max(0, steps - 1) + Mathf.Clamp01((Time.time - stepTime) / Time.fixedDeltaTime)) * .5f;
		int i = (int)t;
		Vector3 p = Vector3.zero;
		Quaternion q = Quaternion.identity;
		if (want && i < best.Count - 1)
		{
			Spot a = best[i], b = best[i + 1];
			float f = (new Vector2(b.at.x - a.at.x, b.at.z - a.at.z)).sqrMagnitude > 16f ? 0f : t - i; // it went through a portal
			p = Vector3.Lerp(a.at, b.at, f);
			q = Quaternion.Euler(0f, Mathf.LerpAngle(a.yaw, b.yaw, f), 0f);
			if ((p - fpc.transform.position).sqrMagnitude < 3.2f) want = false; // not inside your own head
		}
		else want = false;
		if (want != Mine.gameObject.activeSelf)
		{
			Mine.gameObject.SetActive(want);
			last = p;
		}
		if (!want) return;
		Mine.transform.SetPositionAndRotation(p, q);
		Mine.targetPos = Mine.lastPos = p; // its own movement code stays idle
		Mine.d_position = p - last;
		last = p;
	}
}
