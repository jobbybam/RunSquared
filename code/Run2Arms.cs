using System.Collections.Generic;
using System.IO;
using UnityEngine;

// Bhop Pro's own first-person arms: its skeleton, knife holds and inspect animations.
public class Run2Arms
{
	class Clip
	{
		public int frames, stride;
		public int[] bone, kind, at; // kind: 1 place, 2 turn, 3 size
		public float[] v;
	}

	const float Rate = 60f, Blend = .15f;

	// clip numbers in arms.bytes: hold, then the two inspects
	static readonly int[][] Family = { new[] { 0, 3, 4 }, new[] { 1, 5, 6 }, new[] { 2, 7, 8 }, new[] { 9, 9, 9 }, new[] { 1, 1, 1 } };
	static string[] paths;
	static Clip[] clips;

	public readonly Transform root;
	readonly Transform[] bones;
	readonly Vector3[] restAt, restSize, fromAt, fromSize, atNow, sizeNow;
	readonly Quaternion[] restTurn, fromTurn, turnNow;
	readonly List<KeyValuePair<int, GameObject>> knives = new List<KeyValuePair<int, GameObject>>();
	static readonly int[] Models = { 1, 4, 5, 7, 8 }; // the plain M9, karambit, butterfly, spinner and sword that the skins go on
	static readonly string[] Blades = { "arm_m9b", "arm_karb", "arm_bfl" };
	readonly Dictionary<MeshRenderer, Material[]> plain = new Dictionary<MeshRenderer, Material[]>();
	readonly Vector3 homeAt;
	readonly Quaternion homeTurn;
	int shown = -1, clip, family;
	float time, blend, swing = -1f, side = 1f;
	int shoulder, elbow;
	readonly Run2Sword sword;
	readonly Transform hold;
	readonly Camera eye;

	static bool Load()
	{
		if (clips != null) return true;
		var data = Resources.Load<TextAsset>("Run2/arms");
		if (data == null) return false;
		using (var r = new BinaryReader(new MemoryStream(data.bytes)))
		{
			paths = new string[r.ReadInt32()];
			for (int i = 0; i < paths.Length; i++) paths[i] = r.ReadString();
			var all = new Clip[r.ReadInt32()];
			for (int i = 0; i < all.Length; i++)
			{
				r.ReadString();
				var c = all[i] = new Clip { frames = r.ReadInt32() };
				int n = r.ReadInt32();
				c.bone = new int[n]; c.kind = new int[n]; c.at = new int[n];
				for (int k = 0; k < n; k++)
				{
					c.bone[k] = r.ReadInt32();
					c.kind[k] = r.ReadInt32();
					c.at[k] = c.stride;
					c.stride += c.kind[k] == 2 ? 4 : 3;
				}
				c.v = new float[c.frames * c.stride];
				for (int k = 0; k < c.v.Length; k++) c.v[k] = r.ReadSingle();
			}
			clips = all;
		}
		return true;
	}

	public static Run2Arms Make(Transform camera)
	{
		var prefab = Resources.Load<GameObject>("Run2/Run2Arms");
		return prefab == null || !Load() ? null : new Run2Arms(Object.Instantiate(prefab, camera, false).transform);
	}

	Run2Arms(Transform t)
	{
		root = t;
		hold = new GameObject("Run2 hold").transform; // stays at the camera, only squeezed for the sword
		hold.SetParent(t.parent, false);
		t.SetParent(hold, false);
		eye = hold.GetComponentInParent<Camera>();
		homeAt = t.localPosition;
		homeTurn = t.localRotation;
		int n = paths.Length;
		bones = new Transform[n];
		restAt = new Vector3[n]; restSize = new Vector3[n]; fromAt = new Vector3[n]; fromSize = new Vector3[n]; atNow = new Vector3[n]; sizeNow = new Vector3[n];
		restTurn = new Quaternion[n]; fromTurn = new Quaternion[n]; turnNow = new Quaternion[n];
		for (int i = 1; i < n; i++)
		{
			var b = bones[i] = t.Find(paths[i]);
			if (paths[i].EndsWith("fpArms_RightArm")) shoulder = i;
			if (paths[i].EndsWith("fpArms_RightForeArm")) elbow = i;
			if (b == null) continue;
			restAt[i] = b.localPosition; restTurn[i] = b.localRotation; restSize[i] = b.localScale;
		}
		foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true))
			if (r.name.StartsWith("knife")) knives.Add(new KeyValuePair<int, GameObject>(r.name[5] - '0', r.gameObject));
		sword = Run2Sword.Make(t);
	}

	public bool Inspecting { get { return clip > 0 || family == 4 && sword.Busy; } }

	public void Hold(int knife)
	{
		if (knife == shown) return;
		shown = knife;
		var skin = Run2Knives.Get(knife);
		bool painted = skin != null && skin.mats.Length > 0;
		int kind = skin != null ? skin.kind : 0, model = painted ? Models[kind] : knife;
		foreach (var k in knives)
		{
			k.Value.SetActive(k.Key == model);
			if (k.Key != model) continue;
			var r = k.Value.GetComponent<MeshRenderer>();
			Material[] own;
			if (!plain.TryGetValue(r, out own)) plain[r] = own = r.sharedMaterials;
			if (!painted) { r.sharedMaterials = own; continue; }
			var now = (Material[])own.Clone();
			var shape = k.Value.GetComponent<MeshFilter>().sharedMesh;
			bool isBlade = shape != null && System.Array.IndexOf(Blades, shape.name) >= 0;
			for (int i = 0; i < now.Length; i++)
			{
				int part = kind >= 3 ? i : isBlade ? 0 : 1;
				var m = part < skin.mats.Length ? Run2Knives.Mat(skin.mats[part]) : null;
				if (m != null) now[i] = m;
			}
			r.sharedMaterials = now;
		}
		family = kind == 2 ? 0 : kind == 1 ? 2 : kind == 3 && clips.Length > 9 ? 3 : kind == 4 && sword != null ? 4 : 1;
		clip = 0;
		time = blend = 0f;
	}

	public void Inspect(int which)
	{
		if (family == 3) return; // a spinner just spins
		if (family == 4) { sword.Start(2 + which % 2); return; }
		clip = 1 + which % 2;
		time = 0f;
		StartBlend();
	}

	// one slash; the next one comes from the other side
	public void Swing()
	{
		if (family == 4) { sword.Swing(); return; }
		if (swing >= 0f && swing < .2f) return;
		side = swing >= 0f ? -side : 1f;
		swing = 0f;
		if (clip == 0) return;
		clip = 0;
		time = 0f;
		StartBlend();
	}

	static readonly float[] SwingAt = { 0f, .07f, .19f, .27f, .46f }; // still, wound up, through, held, back
	static readonly Vector3[] SwingTurn = { Vector3.zero, new Vector3(-9f, 9f, -10f), new Vector3(3f, -24f, 24f), new Vector3(5f, -27f, 27f), Vector3.zero }; // down, right, roll
	static readonly float[] SwingBend = { 0f, 8f, -12f, -14f, 0f };

	void Slash(float dt)
	{
		if (swing < 0f) return;
		swing += dt;
		int n = SwingAt.Length - 1, i = 0;
		if (swing >= SwingAt[n]) { swing = -1f; return; }
		while (swing >= SwingAt[i + 1]) i++;
		float s = Mathf.SmoothStep(0f, 1f, (swing - SwingAt[i]) / (SwingAt[i + 1] - SwingAt[i]));
		var t = Vector3.Lerp(SwingTurn[i], SwingTurn[i + 1], s);
		if (side < 0f) t = new Vector3(t.x * 1.2f, t.y * .75f, -t.z);
		var view = root.parent.rotation;
		var back = Quaternion.Inverse(view);
		if (bones[shoulder] != null) bones[shoulder].rotation = view * Quaternion.Euler(t) * back * bones[shoulder].rotation;
		if (bones[elbow] != null) bones[elbow].rotation = view * Quaternion.Euler(0f, Mathf.Lerp(SwingBend[i], SwingBend[i + 1], s), 0f) * back * bones[elbow].rotation;
	}

	void StartBlend()
	{
		System.Array.Copy(atNow, fromAt, atNow.Length);
		System.Array.Copy(turnNow, fromTurn, turnNow.Length);
		System.Array.Copy(sizeNow, fromSize, sizeNow.Length);
		blend = Blend;
	}

	public void Step(float dt, Vector3 move, Quaternion turn)
	{
		hold.localScale = Vector3.one;
		var c = clips[Family[family][clip]];
		time += dt;
		float length = (c.frames - 1) / Rate;
		if (time >= length)
		{
			if (clip > 0) { clip = 0; time = 0f; StartBlend(); c = clips[Family[family][0]]; }
			else time %= length;
		}
		System.Array.Copy(restAt, atNow, atNow.Length);
		System.Array.Copy(restTurn, turnNow, turnNow.Length);
		System.Array.Copy(restSize, sizeNow, sizeNow.Length);
		float f = time * Rate;
		int i0 = Mathf.Min((int)f, c.frames - 1), i1 = Mathf.Min(i0 + 1, c.frames - 1);
		float u = f - i0;
		for (int k = 0; k < c.bone.Length; k++)
		{
			int b = c.bone[k], p = i0 * c.stride + c.at[k], q = i1 * c.stride + c.at[k];
			if (b < 0) continue;
			var v = c.v;
			if (c.kind[k] == 2) turnNow[b] = Quaternion.Slerp(new Quaternion(v[p], v[p + 1], v[p + 2], v[p + 3]), new Quaternion(v[q], v[q + 1], v[q + 2], v[q + 3]), u);
			else
			{
				var x = Vector3.Lerp(new Vector3(v[p], v[p + 1], v[p + 2]), new Vector3(v[q], v[q + 1], v[q + 2]), u);
				if (c.kind[k] == 1) atNow[b] = x; else sizeNow[b] = x;
			}
		}
		if (blend > 0f)
		{
			float s = Mathf.SmoothStep(0f, 1f, 1f - blend / Blend);
			blend -= dt;
			for (int i = 1; i < bones.Length; i++)
			{
				atNow[i] = Vector3.Lerp(fromAt[i], atNow[i], s);
				turnNow[i] = Quaternion.Slerp(fromTurn[i], turnNow[i], s);
				sizeNow[i] = Vector3.Lerp(fromSize[i], sizeNow[i], s);
			}
		}
		for (int i = 1; i < bones.Length; i++)
		{
			if (bones[i] == null) continue;
			bones[i].localPosition = atNow[i];
			bones[i].localRotation = turnNow[i];
			bones[i].localScale = sizeNow[i];
		}
		var pivot = new Vector3(0f, -.2f, .45f);
		root.localPosition = pivot + turn * (homeAt - pivot) + move;
		root.localRotation = turn * homeTurn;
		if (family == 4)
		{
			sword.Step(dt, move, turn);
			// squeezed in depth, a wide view shows the very same picture as a 60 degree one: no long stretched arms
			if (eye != null) hold.localScale = new Vector3(1f, 1f, Mathf.Tan(30f * Mathf.Deg2Rad) / Mathf.Tan(eye.fieldOfView * .5f * Mathf.Deg2Rad));
		}
		else Slash(dt);
	}
}

// A two-handed sword: the sword is moved, and both arms reach for its grip.
public class Run2Sword
{
	class Side
	{
		public Transform shoulder, elbow, roll, hand;
		public Vector3 grip, blade, back; // seen from the hand: middle of the fist, which way the blade leaves it, where the forearm is
		public float out_;
	}

	// place, then lean in degrees (forward, sideways, right is minus), then the turn about its own length
	struct Key
	{
		public float t;
		public Vector3 at, lean;
		public float spin, loose; // loose: 0 holding still, 1 swinging, when the arms follow from below
		public Key(float t, float x, float y, float z, float forward, float yaw, float roll, float spin = 0f) { this.t = t; at = new Vector3(x, y, z); lean = new Vector3(forward, yaw, roll); this.spin = spin; loose = 1f; }
	}

	public static Vector3 RightArm = new Vector3(.25f, -.6f, -.8f), LeftArm = new Vector3(-.35f, -.65f, -.7f); // from the fist to the elbow
	public static Vector3 RightSide = new Vector3(.94f, 0f, -.34f), LeftSide = new Vector3(-.8f, 0f, .5f); // where each wrist sits around the grip, seen along the sword, so a hand never slips round it
	public static float Bend = 55f; // the most a wrist bends, in degrees

	public static float HighFist = .045f, LowFist = -.055f; // along the grip, from the sword's own middle point

	static readonly Vector3 Still = new Vector3(.15f, -.245f, .58f), StillLean = new Vector3(38f, 0f, -32f);
	const float Edge = 74f; // at rest the edge points forward with some of the flat showing; a cut turns the flat up so the edge leads
	static Key Rest(float t, float spin = Edge) { return new Key(t, Still.x, Still.y, Still.z, StillLean.x, StillLean.y, StillLean.z, spin) { loose = 0f }; }

	static readonly Key[][] Moves =
	{
		new[] { Rest(0f), new Key(.1f, .2f, -.2f, .46f, 0f, 10f, -48f, 40f), new Key(.22f, -.06f, -.2f, .56f, 68f, -20f, 45f), new Key(.3f, -.1f, -.22f, .54f, 76f, -30f, 58f), Rest(.6f) },
		new[] { Rest(0f), new Key(.1f, -.08f, -.2f, .46f, 0f, -10f, 42f, 40f), new Key(.22f, .14f, -.2f, .56f, 68f, 20f, -48f), new Key(.3f, .18f, -.22f, .54f, 76f, 30f, -60f), Rest(.6f) },
		new[] { Rest(0f), new Key(.5f, .02f, -.3f, .55f, 8f, 0f, -8f, Edge), new Key(1.5f, .02f, -.3f, .55f, 8f, 0f, -4f, 180f + Edge), new Key(2.4f, .02f, -.3f, .55f, 8f, 0f, -8f, 360f + Edge), Rest(3f, 360f + Edge) },
		new[] { Rest(0f), new Key(.5f, .1f, -.2f, .55f, 10f, 0f, 62f), new Key(1.3f, .12f, -.18f, .55f, 10f, 0f, 68f, 50f), new Key(2.1f, .1f, -.2f, .55f, 10f, 0f, 62f, -40f), Rest(2.7f) }
	};

	Transform root, sword;
	Side right, left;
	Transform[] fingers, others; // right, left
	Quaternion[] tuned;
	Quaternion handTuned;
	int move = -1;
	bool other;
	float time;

	public bool Busy { get { return move >= 0; } }

	public void Start(int which) { move = which; time = 0f; }

	public void Swing()
	{
		if (move >= 0 && move < 2 && time < .24f) return;
		other = move >= 0 && move < 2 && !other;
		Start(other ? 1 : 0);
	}

	static Quaternion Flip(Quaternion q) { return new Quaternion(q.x, -q.y, -q.z, q.w); }
	static Vector3 Flip(Vector3 v) { return new Vector3(-v.x, v.y, v.z); }

	public static Run2Sword Make(Transform root)
	{
		var all = root.GetComponentsInChildren<Transform>(true);
		var s = new Run2Sword { root = root, sword = System.Array.Find(all, t => t.name == "knife8") };
		return s.sword != null && s.Learn(all) ? s : null;
	}

	bool Learn(Transform[] all)
	{
		var by = new Dictionary<string, Transform>();
		foreach (var t in all) by[t.name] = t;
		right = Limb(by, "Right");
		left = Limb(by, "Left");
		SkinnedMeshRenderer skin = null;
		foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (System.Array.IndexOf(r.bones, right.hand) >= 0) skin = r;
		if (skin == null || right.hand == null || left.hand == null) return false;

		// the arms were made in a pose that is the same on both sides, which tells how the left bones sit against the right ones
		var rest = new Dictionary<Transform, Quaternion>();
		var binds = skin.sharedMesh.bindposes;
		for (int i = 0; i < skin.bones.Length; i++) if (skin.bones[i] != null) rest[skin.bones[i]] = binds[i].inverse.rotation;
		if (!rest.ContainsKey(right.hand) || !rest.ContainsKey(left.hand)) return false;
		handTuned = Quaternion.Inverse(Flip(rest[right.hand])) * rest[left.hand];
		var a = new List<Transform>(); var b = new List<Transform>(); var c = new List<Quaternion>();
		foreach (var f in right.hand.GetComponentsInChildren<Transform>(true))
		{
			Transform o;
			if (!f.name.StartsWith("fpArms_Right") || !by.TryGetValue(f.name.Replace("Right", "Left"), out o) || f == right.hand || !rest.ContainsKey(f) || !rest.ContainsKey(o)) continue;
			a.Add(f); b.Add(o); c.Add(Quaternion.Inverse(Flip(rest[f])) * rest[o]);
		}
		fingers = a.ToArray(); others = b.ToArray(); tuned = c.ToArray();
		return true;
	}

	static Side Limb(Dictionary<string, Transform> by, string side)
	{
		var s = new Side { out_ = side == "Right" ? 1f : -1f };
		by.TryGetValue("fpArms_" + side + "Arm", out s.shoulder);
		by.TryGetValue("fpArms_" + side + "ForeArm", out s.elbow);
		by.TryGetValue("fpArms_" + side + "ForeArmRoll", out s.roll);
		by.TryGetValue("fpArms_" + side + "Hand", out s.hand);
		return s;
	}

	// how the fist holds the M9 it was animated with
	bool Fist()
	{
		Vector3 blade = Vector3.zero, handle = Vector3.zero;
		bool b = false, h = false;
		foreach (var f in root.GetComponentsInChildren<MeshFilter>(true))
		{
			if (f.name != "knife1" || f.sharedMesh == null) continue;
			var mid = f.transform.TransformPoint(f.sharedMesh.bounds.center);
			if (f.sharedMesh.name == "arm_m9b") { blade = mid; b = true; } else { handle = mid; h = true; }
		}
		if (!b || !h) return false;
		var hand = right.hand;
		var unturn = Quaternion.Inverse(hand.rotation);
		right.grip = unturn * (handle - hand.position);
		right.blade = (unturn * (blade - handle)).normalized;
		Transform index = null, pinky = null;
		foreach (var f in fingers) { if (f.name.EndsWith("HandIndex1")) index = f; if (f.name.EndsWith("HandPinky1")) pinky = f; }
		if (index != null && pinky != null && Vector3.Dot(unturn * (index.position - pinky.position), right.blade) < 0f) right.blade = -right.blade; // a sword comes out at the thumb
		right.back = unturn * (right.elbow.position - hand.position);
		var over = Quaternion.Inverse(handTuned);
		left.grip = over * Flip(right.grip);
		left.blade = over * Flip(right.blade);
		left.back = over * Flip(right.back);
		return true;
	}

	public void Step(float dt, Vector3 shift, Quaternion turn)
	{
		if (!Fist()) return;
		for (int i = 0; i < fingers.Length; i++) // the left hand closes just as the right one does
			others[i].rotation = left.hand.rotation * Quaternion.Inverse(handTuned) * Flip(Quaternion.Inverse(right.hand.rotation) * fingers[i].rotation) * tuned[i];

		var now = Rest(0f);
		if (move >= 0)
		{
			time += dt;
			var k = Moves[move];
			if (time >= k[k.Length - 1].t) move = -1;
			else
			{
				int i = 0;
				while (time >= k[i + 1].t) i++;
				float s = Mathf.SmoothStep(0f, 1f, (time - k[i].t) / (k[i + 1].t - k[i].t));
				now.at = Vector3.Lerp(k[i].at, k[i + 1].at, s);
				now.lean = Vector3.Lerp(k[i].lean, k[i + 1].lean, s);
				now.spin = Mathf.Lerp(k[i].spin, k[i + 1].spin, s); now.loose = Mathf.Lerp(k[i].loose, k[i + 1].loose, s);
			}
		}
		var view = root.parent;
		var pivot = new Vector3(0f, -.2f, .45f);
		var at = view.TransformPoint(pivot + turn * (now.at - pivot) + shift);
		var pose = view.rotation * turn * Quaternion.Euler(now.lean);
		var along = pose * Vector3.up;
		sword.SetPositionAndRotation(at, pose * Quaternion.Euler(0f, now.spin, 0f));
		Reach(right, at + along * HighFist, along, pose, view, now.loose);
		Reach(left, at + along * LowFist, along, pose, view, now.loose);
	}

	// The fist goes on the grip, the forearm leaves it nearly straight, and the shoulder follows: it is out of sight.
	static void Reach(Side s, Vector3 grip, Vector3 along, Quaternion pose, Transform view, float loose)
	{
		Vector3 want = view.TransformDirection(s.out_ > 0f ? RightArm : LeftArm).normalized;
		var still = pose * (s.out_ > 0f ? RightSide : LeftSide);
		var side = Quaternion.AngleAxis(Vector3.SignedAngle(still, Vector3.ProjectOnPlane(want, along), along) * loose, along) * still;
		var turn = Quaternion.LookRotation(side, along) * Quaternion.Inverse(Quaternion.LookRotation(Vector3.ProjectOnPlane(s.back, s.blade), s.blade));
		Vector3 wrist = grip - turn * s.grip;
		float upper = Vector3.Distance(s.shoulder.position, s.elbow.position), lower = Vector3.Distance(s.elbow.position, s.hand.position);
		var straight = (turn * s.back).normalized;
		var elbow = wrist + Vector3.Slerp(Vector3.RotateTowards(straight, want, Bend * Mathf.Deg2Rad, 0f), Vector3.Slerp(straight, want, .4f), loose).normalized * lower;
		var shoulder = elbow + view.TransformDirection(new Vector3(.1f * s.out_, -.55f, -.8f)).normalized * upper;
		s.shoulder.rotation = Quaternion.FromToRotation(s.elbow.position - s.shoulder.position, elbow - shoulder) * s.shoulder.rotation;
		s.shoulder.position = shoulder;
		s.elbow.rotation = Quaternion.FromToRotation(s.hand.position - s.elbow.position, wrist - s.elbow.position) * s.elbow.rotation;

		// share the twist of the wrist out along the forearm
		var axis = (wrist - s.elbow.position).normalized;
		var d = turn * Quaternion.Inverse(s.hand.rotation);
		float twist = Mathf.DeltaAngle(0f, 2f * Mathf.Rad2Deg * Mathf.Atan2(Vector3.Dot(new Vector3(d.x, d.y, d.z), axis), d.w));
		s.elbow.rotation = Quaternion.AngleAxis(twist * .5f, axis) * s.elbow.rotation;
		if (s.roll != null) s.roll.rotation = Quaternion.AngleAxis(twist * .35f, axis) * s.roll.rotation;
		s.hand.SetPositionAndRotation(wrist, turn);
	}
}
