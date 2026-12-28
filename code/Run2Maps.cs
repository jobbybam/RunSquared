using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using runpro.SO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// What a solid part of a Bhop Pro map does when touched:
// N nothing, J jump pad, Z death, F finish, W speed-limit wall, S slowing wall, P portal
public class Run2Zone : MonoBehaviour
{
	public char kind = 'N';
	public int value;
	public float points = 1f; // some blocks are worth more
}

// Bhop Pro maps, read from StreamingAssets/bhop and built inside the normal GameScene.
// They never touch Run Pro's servers. Rooms and chat on Bhop Pro's own servers are in Run2Online, see Run2Settings.
public static class Run2Maps
{
	class Portal { public BoxCollider gate; public Vector3 to; public Quaternion look; }

	static string pending, current;
	static readonly List<Portal> portals = new List<Portal>();
	static GameScene game;
	static InputManager input;
	static float kill, runTime;
	static bool dead, finished;
	static int portalWait;

	public static int Profile { get; private set; }

	// where this map sits here, next to where it sits in Bhop Pro
	public static Vector3 Offset { get; private set; }

	public static string Current { get { return current; } }

	public static int RunMs { get { return Mathf.RoundToInt(runTime * 1000f); } }

	public static bool Active { get { return current != null; } }

	static string Folder { get { return Path.Combine(Application.streamingAssetsPath, "bhop"); } }

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	static void Init()
	{
		pending = current = null;
		portals.Clear();
		SceneManager.sceneLoaded -= OnScene;
		SceneManager.sceneLoaded += OnScene;
	}

	static void OnScene(Scene s, LoadSceneMode mode)
	{
		if (mode == LoadSceneMode.Additive) return;
		current = s.name == "GameScene" ? pending : null; // before any Start() in the new scene
		pending = null;
		if (current == null) Run2Lights.Leave();
	}

	public static readonly string[] Kinds = { "SpeedRun", "Kz", "Surf", "Parkour", "Deathrun", "Casual" };

	// maps.txt: one "kind name" per line, in the order of Bhop Pro's own menu
	public static string[] List(int kind)
	{
		string file = Path.Combine(Folder, "maps.txt");
		if (!File.Exists(file)) return new string[0];
		return File.ReadAllLines(file).Select(l => l.Split(' ')).Where(l => l.Length == 2 && l[0] == Kinds[kind]).Select(l => l[1]).ToArray();
	}

	public static string Best(string map)
	{
		int ms = PlayerPrefs.GetInt("run2_best_" + map, 0);
		return ms > 0 ? Clock(ms) : "";
	}

	public static void Play(string name)
	{
		pending = current = name; // set now, so nothing in the new scene connects while it wakes up
		foreach (var m in Resources.FindObjectsOfTypeAll<ActiveMapSO>()) m.activeMapData = null;
		foreach (var g in Resources.FindObjectsOfTypeAll<GameStateSO>()) g.GameMode = GameMode.Normal;
		InviteUI.ServerName = InviteUI.RoomName = "";
		Time.timeScale = 1f;
		Run2Loading.Go(name);
	}

	// ---- building

	static Vector3 V(MapPickle.Array a, int row, Vector3 off)
	{
		return new Vector3((float)a[row, 0] + off.x, (float)a[row, 1] + off.y, (float)a[row, 2] + off.z);
	}

	static Vector3 V(MapPickle.Array a) { return new Vector3((float)a.Data[0], (float)a.Data[1], (float)a.Data[2]); }

	static Vector3 Column(MapPickle.Array m, int c) { return new Vector3((float)m[0, c], (float)m[1, c], (float)m[2, c]); }

	static Quaternion Turn(MapPickle.Array r) { return Quaternion.LookRotation(Column(r, 2), Column(r, 1)); }

	static float HalfHeight(MapPickle.Array r, Vector3 s)
	{
		return (Mathf.Abs((float)r[1, 0]) * s.x + Mathf.Abs((float)r[1, 1]) * s.y + Mathf.Abs((float)r[1, 2]) * s.z) / 2f;
	}

	// Called by MapLoadSave in place of Run Pro's own map building. Returns the height below which you have fallen.
	public static void Build(GameObject spawnCube)
	{
		portals.Clear();
		textures.Clear();
		dead = finished = false;
		portalWait = 0;
		game = UnityEngine.Object.FindObjectOfType<GameScene>();
		input = null; // SpawnChar passes the game's own

		var d = (Dictionary<object, object>)MapPickle.Load(File.ReadAllBytes(Path.Combine(Folder, current + ".m")));
		var fizik = (Dictionary<object, object>)MapPickle.Load(File.ReadAllBytes(Path.Combine(Folder, "fizik.pkl")));
		object phys;
		Profile = 0;
		if (fizik.TryGetValue(current, out phys))
			Profile = Mathf.Max(0, Array.IndexOf(new[] { "1SpeedrunFizik", "7KzFizik", "3SurfFizik", "4ParkourFizik", "6ParkourCustomFizik" }, (string)((List<object>)phys)[0]));
		else if (List(4).Contains(current)) Profile = 5;
		else if (List(5).Contains(current)) Profile = 6;
		else if (List(3).Contains(current)) Profile = 3;
		Run2Level.Worth = Profile == 6 && current.EndsWith("Easy") ? .35f : 1f;

		var spawn = (MapPickle.Array)d["spawn"];
		Vector3 off = new Vector3(0f, 10f, 0f) - Column(spawn, 3);
		Vector3 ahead = Column(spawn, 2);
		Offset = off;
		var root = new GameObject("Bhop map " + current).transform;

		Looks(d, off, root);
		float low = Solids(d, off, root);
		kill = Mathf.Clamp(low - 12f, -6000f, -6f);
		Movers(d, off, root);
		Portals(d, off, root);
		FinishPad((MapPickle.Tuple)d["finish"], off, Column(spawn, 3), root);

		var start = UnityEngine.Object.Instantiate(spawnCube, new Vector3(0f, 10f, 0f), Quaternion.Euler(0f, Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg, 0f), null);
		foreach (var c in start.GetComponentsInChildren<Collider>()) c.enabled = false; // only the map itself is solid
		Run2Lights.Build(Folder, current, off, root);
		Physics.SyncTransforms();
		Debug.Log("[RUN2] built " + current + " mode " + Profile + " kill " + kill);
	}

	class Part
	{
		public List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
		public List<Vector2> uv = new List<Vector2>(), lm = new List<Vector2>();
		public List<int> t = new List<int>();
		public List<Color> c = new List<Color>(); // only for mixed pictures
	}

	static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>(); // of the map being built

	static float Real(double x) { return double.IsNaN(x) || double.IsInfinity(x) ? 0f : (float)x; }

	static void Looks(Dictionary<object, object> d, Vector3 off, Transform root)
	{
		var mats = (Dictionary<object, object>)d["mats"];
		var baked = (List<object>)d["lmf"];
		Vector3 spawn = Column((MapPickle.Array)d["spawn"], 3);
		foreach (var e in (Dictionary<object, object>)d["rend"])
		{
			var m = (Dictionary<object, object>)mats[((MapPickle.Tuple)e.Key)[0]];
			var col = (IList<object>)m["col"];
			var st = ((IList<object>)m["st"]).Select(x => Convert.ToSingle(x)).ToArray();
			var tint = new Color(Convert.ToSingle(col[0]), Convert.ToSingle(col[1]), Convert.ToSingle(col[2]), Convert.ToSingle(col[3]));
			bool painted = (bool)m["vcol"], blend = m.ContainsKey("texs");
			bool flat = m.ContainsKey("sh") && m["sh"] is string && ((string)m["sh"]).StartsWith("Mobile/Unlit"); // shown at full brightness
			int li = Convert.ToInt32(((MapPickle.Tuple)e.Key)[1]);
			var lightFile = li >= 0 && li < baked.Count ? baked[li] as string : null;
			var parts = new Dictionary<Color, Part>();

			foreach (MapPickle.Tuple p in (List<object>)e.Value)
			{
				var pv = (MapPickle.Array)p[0]; var pn = (MapPickle.Array)p[1]; var pu = (MapPickle.Array)p[2];
				var pl = lightFile != null ? p[3] as MapPickle.Array : null; var pc = p[4] as MapPickle.Array; var pi = (MapPickle.Array)p[5];
				if (StartCube(pv, spawn)) continue;
				bool useColour = painted && pc != null;
				var remap = new Dictionary<Color, Dictionary<int, int>>();
				for (int f = 0; f < pi.Rows; f++)
				{
					Color c = tint;
					if (useColour) // painted corners: one flat colour per triangle
						for (int k = 0; k < 3; k++)
						{
							double sum = 0;
							for (int q = 0; q < 3; q++) sum += pc[(int)pi[f, q], k];
							c[k] = tint[k] * Mathf.Round((float)(sum / 3) * 7f) / 7f;
						}
					Part part; Dictionary<int, int> map;
					if (!parts.TryGetValue(c, out part)) parts[c] = part = new Part();
					if (!remap.TryGetValue(c, out map)) remap[c] = map = new Dictionary<int, int>();
					for (int q = 0; q < 3; q++)
					{
						int i = (int)pi[f, q], at;
						if (!map.TryGetValue(i, out at))
						{
							map[i] = at = part.v.Count;
							part.v.Add(V(pv, i, off));
							part.n.Add(new Vector3(Real(pn[i, 0]), Real(pn[i, 1]), Real(pn[i, 2])));
							part.uv.Add(new Vector2(Real(pu[i, 0]) * st[0] + st[2], Real(pu[i, 1]) * st[1] + st[3]));
							if (blend) part.c.Add(pc == null ? new Color(1f, 0f, 0f, 0f) : new Color((float)pc[i, 0], (float)pc[i, 1], (float)pc[i, 2], (float)pc[i, 3]));
							if (lightFile != null) part.lm.Add(pl == null ? Vector2.zero : new Vector2(Real(pl[i, 0]), Real(pl[i, 1])));
						}
						part.t.Add(at);
					}
				}
			}

			Texture2D tex = null, light = null;
			if (lightFile != null && !textures.TryGetValue(lightFile, out light)) textures[lightFile] = light = LoadTexture(lightFile);
			var file = m["tex"] as string;
			if (file != null && !textures.TryGetValue(file, out tex)) textures[file] = tex = LoadTexture(file);
			foreach (var kv in parts)
			{
				var c = kv.Key;
				var mat = Paint((string)m["kind"] == "t", light != null, new Color(Mathf.Min(1f, c.r), Mathf.Min(1f, c.g), Mathf.Min(1f, c.b), Mathf.Min(1f, c.a)));
				if (blend)
				{
					mat.shader = Shader.Find("Run2/Blend");
					var four = (List<object>)m["texs"];
					var spread = ((List<object>)m["tst"]).Select(x => Convert.ToSingle(x)).ToArray();
					for (int q = 0; q < 4; q++)
					{
						Texture2D one = null;
						var name = four[q] as string;
						if (name != null && !textures.TryGetValue(name, out one)) textures[name] = one = LoadTexture(name);
						mat.SetTexture("_T" + (q + 1), one);
						mat.SetTextureScale("_T" + (q + 1), new Vector2(spread[q * 4], spread[q * 4 + 1]));
						mat.SetTextureOffset("_T" + (q + 1), new Vector2(spread[q * 4 + 2], spread[q * 4 + 3]));
					}
				}
				else
				{
					if (flat && light == null) mat.shader = Shader.Find("Run2/Flat");
					mat.mainTexture = tex;
				}
				if (light != null) mat.SetTexture("_Light", light);
				var mesh = new Mesh { name = "bhop", indexFormat = kv.Value.v.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
				mesh.SetVertices(kv.Value.v);
				mesh.SetNormals(kv.Value.n);
				mesh.SetUVs(0, kv.Value.uv);
				if (light != null) mesh.SetUVs(1, kv.Value.lm);
				if (blend) mesh.SetColors(kv.Value.c);
				mesh.SetTriangles(kv.Value.t, 0);
				var go = Child("look", root);
				go.layer = Run2Lights.Layer;
				go.AddComponent<MeshFilter>().sharedMesh = mesh;
				var r = go.AddComponent<MeshRenderer>();
				r.sharedMaterial = mat;
				r.shadowCastingMode = ShadowCastingMode.Off;
			}
		}
	}

	// Bhop Pro marks the start with a cube that it hides when the map starts
	static bool StartCube(MapPickle.Array v, Vector3 spawn)
	{
		if (v.Rows > 36) return false;
		Vector3 min = Vector3.one * 1e9f, max = -min;
		for (int i = 0; i < v.Rows; i++) { var p = V(v, i, Vector3.zero); min = Vector3.Min(min, p); max = Vector3.Max(max, p); }
		var size = max - min;
		return ((min + max) / 2f - spawn).magnitude < .05f && Mathf.Max(size.x, size.y, size.z) < 3f;
	}

	static Material Paint(bool seeThrough, bool baked, Color c)
	{
		return new Material(Shader.Find(baked ? (seeThrough ? "Run2/BakedSeeThrough" : "Run2/Baked") : seeThrough ? "Legacy Shaders/Transparent/Diffuse" : "Legacy Shaders/Diffuse")) { color = c };
	}

	static Texture2D LoadTexture(string file)
	{
		var x = (Dictionary<object, object>)MapPickle.Load(File.ReadAllBytes(Path.Combine(Folder, "tex", Path.GetFileName(file))));
		if (x.ContainsKey("img"))
		{
			var pic = new Texture2D(2, 2, TextureFormat.RGBA32, true);
			pic.LoadImage((byte[])x["img"]);
			return Finish(pic, x);
		}
		int w = Convert.ToInt32(x["w"]), h = Convert.ToInt32(x["h"]);
		Texture2D t = null;
		try
		{
			// phone format (ASTC). PC graphics cards cannot use it, so it is unpacked once here.
			var packed = new Texture2D(w, h, TextureFormat.ASTC_6x6, Convert.ToInt32(x["mips"]) > 1);
			packed.LoadRawTextureData((byte[])x["data"]);
			var px = packed.GetPixels32();
			UnityEngine.Object.Destroy(packed);
			t = new Texture2D(w, h, TextureFormat.RGBA32, true);
			t.SetPixels32(px);
		}
		catch (Exception e)
		{
			Debug.LogWarning("[RUN2] small preview used for " + file + ": " + e.Message);
			var p = (MapPickle.Array)x["prev"]; // height, width, 3; top row first
			int ph = p.Shape[0], pw = p.Shape[1];
			var px = new Color32[pw * ph];
			for (int r = 0; r < ph; r++) for (int c = 0; c < pw; c++)
			{
				int at = (r * pw + c) * 3;
				px[(ph - 1 - r) * pw + c] = new Color32((byte)p.Data[at], (byte)p.Data[at + 1], (byte)p.Data[at + 2], 255);
			}
			t = new Texture2D(pw, ph, TextureFormat.RGBA32, true);
			t.SetPixels32(px);
		}
		return Finish(t, x);
	}

	static Texture2D Finish(Texture2D t, Dictionary<object, object> x)
	{
		var ts = (Dictionary<object, object>)x["ts"];
		t.filterMode = (FilterMode)Convert.ToInt32(ts["m_FilterMode"]);
		t.anisoLevel = Mathf.Max(4, Convert.ToInt32(ts["m_Aniso"]));
		t.wrapModeU = (TextureWrapMode)Convert.ToInt32(ts["m_WrapU"]);
		t.wrapModeV = (TextureWrapMode)Convert.ToInt32(ts["m_WrapV"]);
		t.Apply(true, true);
		return t;
	}

	static GameObject Child(string name, Transform root)
	{
		var go = new GameObject(name);
		go.transform.SetParent(root, false);
		return go;
	}

	static void Mark(GameObject go, string kind)
	{
		var z = go.AddComponent<Run2Zone>();
		z.kind = kind[0];
		var parts = kind.Substring(1).Split('*'); // J40*2 = pad of 40, double points
		int.TryParse(parts[0], out z.value);
		if (parts.Length > 1) z.points = float.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture);
	}

	static float Solids(Dictionary<object, object> d, Vector3 off, Transform root)
	{
		float low = 1e9f;
		Vector3 fin = V((MapPickle.Array)((MapPickle.Tuple)d["finish"])[0]);
		foreach (MapPickle.Tuple b in (List<object>)d["box"])
		{
			Vector3 c = V((MapPickle.Array)b[1]), s = V((MapPickle.Array)b[3]);
			var r = (MapPickle.Array)b[2];
			string kind = (c - fin).magnitude < 1e-3f ? "F" : (string)b[0];
			if ((kind[0] == 'N' || kind[0] == 'J') && Mathf.Abs((float)r[1, 1]) > .99f && s.y <= Mathf.Max(s.x, s.z) && root.parent == null && root.name[0] == 'B') s += new Vector3(.5f, 0f, .5f); // as on the phone
			var go = Child("solid " + kind, root);
			go.transform.SetPositionAndRotation(c + off, Turn(r));
			go.AddComponent<BoxCollider>().size = s;
			Mark(go, kind);
			if (kind[0] != 'Z') low = Mathf.Min(low, c.y + off.y - HalfHeight(r, s));
		}
		foreach (MapPickle.Tuple b in (List<object>)d["mc"])
		{
			var pv = (MapPickle.Array)b[1]; var pt = (MapPickle.Array)b[2];
			if (pv.Rows == 0 || pt.Rows == 0) continue;
			var v = new Vector3[pv.Rows];
			Vector3 min = Vector3.one * 1e9f, max = -min;
			for (int i = 0; i < v.Length; i++) { v[i] = V(pv, i, off); min = Vector3.Min(min, v[i]); max = Vector3.Max(max, v[i]); }
			string kind = ((min + max) / 2f - off - fin).magnitude < 1e-3f ? "F" : (string)b[0];
			var t = new List<int>();
			for (int f = 0; f < pt.Rows; f++)
			{
				int i = (int)pt[f, 0], j = (int)pt[f, 1], k = (int)pt[f, 2];
				if (Vector3.Cross(v[j] - v[i], v[k] - v[i]).sqrMagnitude > 1e-18f) { t.Add(i); t.Add(j); t.Add(k); }
			}
			if (t.Count == 0) continue;
			var mesh = new Mesh { name = "solid", indexFormat = v.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
			mesh.vertices = v;
			mesh.SetTriangles(t, 0);
			var go = Child("solid " + kind, root);
			var mc = go.AddComponent<MeshCollider>();
			Vector3 size = max - min;
			mc.convex = (bool)b[3] && Mathf.Min(size.x, size.y, size.z) > .001f;
			mc.sharedMesh = mesh;
			Mark(go, kind);
			if (kind[0] != 'Z') low = Mathf.Min(low, min.y);
		}
		return low;
	}

	// each moving part gets its own looks and solids, then hangs where the map puts it
	static void Movers(Dictionary<object, object> d, Vector3 off, Transform root)
	{
		object all;
		if (!d.TryGetValue("movers", out all)) return;
		foreach (MapPickle.Tuple m in (List<object>)all)
		{
			var home = (MapPickle.Array)m[0];
			var holder = Child("mover", root);
			holder.SetActive(false);
			var list = (List<object>)m[1];
			var parts = new Transform[list.Count];
			var carry = new bool[list.Count];
			for (int i = 0; i < parts.Length; i++)
			{
				var n = (MapPickle.Tuple)list[i];
				int parent = Convert.ToInt32(n[0]);
				var go = new GameObject("part " + i);
				parts[i] = go.transform;
				carry[i] = (bool)n[5] || parent >= 0 && carry[parent];
				var own = new Dictionary<object, object>((Dictionary<object, object>)n[6]) { { "mats", d["mats"] }, { "lmf", new List<object>() }, { "spawn", d["spawn"] }, { "finish", d["finish"] } };
				Looks(own, Vector3.zero, go.transform);
				Solids(own, Vector3.zero, go.transform);
				if (((List<object>)own["box"]).Count + ((List<object>)own["mc"]).Count > 0)
				{
					go.AddComponent<Rigidbody>().isKinematic = true;
					if (carry[i]) go.AddComponent<Run2Carry>();
				}
				go.transform.SetParent(parent < 0 ? holder.transform : parts[parent], false);
				go.transform.localPosition = V((MapPickle.Array)n[1]);
				var q = ((MapPickle.Array)n[2]).Data;
				go.transform.localRotation = new Quaternion((float)q[0], (float)q[1], (float)q[2], (float)q[3]);
				go.transform.localScale = V((MapPickle.Array)n[3]);
				go.SetActive((bool)n[4]);
			}
			holder.transform.SetPositionAndRotation(Column(home, 3) + off, Turn(home));
			holder.transform.localScale = new Vector3(Column(home, 0).magnitude, Column(home, 1).magnitude, Column(home, 2).magnitude);
			var mover = holder.AddComponent<Run2Mover>();
			mover.parts = parts;
			foreach (MapPickle.Tuple c in (List<object>)m[2])
			{
				var data = (MapPickle.Array)c[2];
				mover.clips.Add(new Run2Mover.Clip { length = Convert.ToSingle(c[0]), frames = data.Rows, columns = data.Cols, data = data.Data, tracks = ((List<object>)c[1]).SelectMany(t => ((MapPickle.Tuple)t).Select(x => Convert.ToInt32(x))).ToArray() });
			}
			holder.SetActive(true);
		}
	}

	static void Portals(Dictionary<object, object> d, Vector3 off, Transform root)
	{
		foreach (MapPickle.Tuple p in (List<object>)d["portals"])
		{
			var from = (MapPickle.Array)p[0]; var to = (MapPickle.Array)p[1];
			var go = Child("portal", root);
			go.transform.SetPositionAndRotation(Column(from, 3) + off, Quaternion.LookRotation(Column(from, 2), Column(from, 1)));
			var box = go.AddComponent<BoxCollider>();
			box.isTrigger = true;
			box.size = new Vector3(Column(from, 0).magnitude, Column(from, 1).magnitude, Column(from, 2).magnitude);
			Vector3 f = Column(to, 2).normalized;
			f.y = 0f;
			portals.Add(new Portal { gate = box, to = Column(to, 3) + off, look = f.magnitude > .1f ? Quaternion.LookRotation(f) : Quaternion.identity });
		}
	}

	static void FinishPad(MapPickle.Tuple fin, Vector3 off, Vector3 spawn, Transform root)
	{
		Vector3 c = V((MapPickle.Array)fin[0]), s = V((MapPickle.Array)fin[2]), size = Vector3.zero, up = Vector3.zero;
		var r = (MapPickle.Array)fin[1];
		for (int k = 0; k < 3; k++) size[k] = Mathf.Abs((float)r[k, 0]) * s.x + Mathf.Abs((float)r[k, 1]) * s.y + Mathf.Abs((float)r[k, 2]) * s.z;
		int thin = size.x <= size.y && size.x <= size.z ? 0 : size.y <= size.z ? 1 : 2;
		if (size.y <= 1.5f * Mathf.Min(size.x, size.z)) thin = 1; // lies flat; otherwise it is a wall facing the start
		up[thin] = thin == 1 || spawn[thin] >= c[thin] ? 1f : -1f;
		float wide = Mathf.Min(size[(thin + 1) % 3], size[(thin + 2) % 3]);
		wide = Mathf.Clamp(wide * .9f, 2f, 10f);
		var pad = Child("finish", root).transform;
		pad.SetPositionAndRotation(c + off + up * size[thin] / 2f, Quaternion.FromToRotation(Vector3.up, up));
		Disc(pad, new Vector3(0f, .02f, 0f), new Vector3(wide, .1f, wide), false, new Color(1f, .62f, .1f));
		Disc(pad, new Vector3(0f, .05f, 0f), new Vector3(wide * .5f, .12f, wide * .5f), false, Color.white);
		float tall = thin == 1 ? 80f : 3f;
		Disc(pad, new Vector3(0f, tall / 2f, 0f), new Vector3(wide * .12f, tall / 2f, wide * .12f), true, new Color(1f, .78f, .25f, .3f));
	}

	static void Disc(Transform pad, Vector3 at, Vector3 size, bool seeThrough, Color c)
	{
		var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
		UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
		go.transform.SetParent(pad, false);
		go.transform.localPosition = at;
		go.transform.localScale = size;
		var r = go.GetComponent<MeshRenderer>();
		r.sharedMaterial = Paint(seeThrough, false, c);
		r.shadowCastingMode = ShadowCastingMode.Off;
	}

	// ---- playing

	public static void RunReset(InputManager gameInput)
	{
		input = gameInput;
		runTime = 0f;
		Run2Level.RunReset();
		dead = finished = false;
	}

	public static void Touch(char kind)
	{
		if (kind == 'Z') dead = true;
		else if (kind == 'F') finished = true;
	}

	// Start of a movement step. True = you were just sent back to the start.
	public static bool StepStart(Vector3 player)
	{
		if (portalWait > 0) portalWait--;
		if (finished) Finish(player);
		if (finished || dead || player.y < kill)
		{
			bool fell = !finished;
			dead = finished = false;
			if (fell)
			{
				Run2Level.Ended();
				Run2Board.Died(RunMs);
			}
			game.SpawnChar();
			return true;
		}
		if (input != null && input.firstInput) runTime += Time.fixedDeltaTime;
		return false;
	}

	public static string Clock(int ms) { return (ms / 60000) + ":" + (ms / 1000 % 60).ToString("00") + "." + (ms % 1000).ToString("000"); }

	static void Finish(Vector3 player)
	{
		Run2Ghost.Finished();
		int ms = RunMs, best = PlayerPrefs.GetInt("run2_best_" + current, 0);
		if (best == 0 || ms < best)
		{
			PlayerPrefs.SetInt("run2_best_" + current, ms);
			PlayerPrefs.Save();
		}
		Run2Online.SendFinish(ms, Run2Level.RunPoints, player - Offset);
		Run2Level.Ended();
		Run2Board.Finished(ms, best);
	}

	public static bool InPortal(Vector3 centre, out Vector3 to, out Quaternion look)
	{
		to = Vector3.zero;
		look = Quaternion.identity;
		if (portalWait > 0) return false;
		foreach (var p in portals)
		{
			if ((p.gate.ClosestPoint(centre) - centre).sqrMagnitude >= .64f) continue;
			to = p.to;
			look = p.look;
			portalWait = 15;
			return true;
		}
		return false;
	}
}
