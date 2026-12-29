using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

public class Run2Gun
{
	class Clip { public string name; public int fps, frames; public float[] v; public float Length { get { return (frames - 1) / (float)fps; } } }

	const int Stride = 10;
	const float Wide = 54f;
	public static Vector3 Eye = new Vector3(0f, 1.78f, -.05f);
	const float ShotFrom = .05f, AutoFrom = 3.7f, AutoTo = 6.1f, AutoSpeed = 4f / 3f, AutoEnd = 6.73f, ShotEnd = 1.93f;
	const float Between = .1f;
	public const int Magazine = 40;
	static readonly Vector3 SightBack = new Vector3(.0876f, 1.7575f, .395f), SightFront = new Vector3(.0839f, 1.7475f, .958f), SightUp = new Vector3(-.044f, .999f, 0f);
	const float SightFar = .3f, AimTime = .16f;

	public readonly Transform root;
	readonly Transform hold;
	readonly Transform[] bones;
	readonly Matrix4x4[] binds;
	readonly Run2GunArms arms;
	readonly Clip[] clips;
	readonly Camera eye;
	readonly AudioSource sound;
	readonly AudioClip equipSound, shootSound, reloadSound;
	readonly Vector3[] fromAt;
	readonly Quaternion[] fromTurn;
	readonly Transform flash, tubeBone;
	readonly Vector3 muzzle;
	readonly Material flashPaint;
	Clip clip;
	float time, end, speed = 1f, blend, blendFor, since = 9f, lit;
	bool auto, held, aiming;
	float aim;
	int left = Magazine;

	public bool Busy { get { return clip != clips[2]; } }

	public int Rounds { get { return left; } }

	public float Aimed { get { return Mathf.SmoothStep(0f, 1f, aim); } }

	public void Fill() { left = Magazine; }

	public void Away()
	{
		aim = lit = 0f;
		aiming = auto = held = false;
		sound.Stop();
		flash.gameObject.SetActive(false);
	}

	public void Aim(bool down)
	{
		aiming = down && !Reloading && clip != Named("Equip");
		if (aiming && clip == Named("Inspect")) { Play(2, 0f, .12f); end = 1e9f; }
	}

	public bool Reloading { get { return clip == Named("Reload"); } }

	static string Word(BinaryReader r) { return Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32())); }

	public static Run2Gun Make(Transform camera)
	{
		var data = Resources.Load<TextAsset>("Run2/m4/m4");
		return data == null ? null : new Run2Gun(camera, data.bytes);
	}

	Run2Gun(Transform camera, byte[] data)
	{
		hold = new GameObject("Run2 gun hold").transform;
		hold.SetParent(camera, false);
		root = new GameObject("Run2 gun").transform;
		root.SetParent(hold, false);
		eye = camera.GetComponent<Camera>();
		int layer = 0;
		using (var r = new BinaryReader(new MemoryStream(data)))
		{
			Word(r);
			int n = r.ReadInt32();
			bones = new Transform[n];
			fromAt = new Vector3[n];
			fromTurn = new Quaternion[n];
			binds = new Matrix4x4[n];
			for (int i = 0; i < n; i++)
			{
				bones[i] = new GameObject(Word(r)).transform;
				bones[i].SetParent(root, false);
				var b = new Matrix4x4();
				for (int k = 0; k < 16; k++) b[k] = r.ReadSingle();
				b[0, 1] = -b[0, 1]; b[0, 2] = -b[0, 2]; b[0, 3] = -b[0, 3]; b[1, 0] = -b[1, 0]; b[2, 0] = -b[2, 0];
				binds[i] = b;
			}
			int meshes = r.ReadInt32();
			for (int m = 0; m < meshes; m++)
			{
				string name = Word(r);
				int count = r.ReadInt32();
				var at = new Vector3[count]; var face = new Vector3[count]; var uv = new Vector2[count]; var on = new BoneWeight[count];
				for (int i = 0; i < count; i++)
				{
					at[i] = new Vector3(-r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
					face[i] = new Vector3(-r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
					uv[i] = new Vector2(r.ReadSingle(), 1f - r.ReadSingle());
					var w = new BoneWeight();
					w.boneIndex0 = r.ReadByte(); w.weight0 = r.ReadSingle();
					w.boneIndex1 = r.ReadByte(); w.weight1 = r.ReadSingle();
					w.boneIndex2 = r.ReadByte(); w.weight2 = r.ReadSingle();
					w.boneIndex3 = r.ReadByte(); w.weight3 = r.ReadSingle();
					on[i] = w;
				}
				var tris = new int[r.ReadInt32()];
				for (int i = 0; i < tris.Length; i += 3) { tris[i] = r.ReadInt32(); tris[i + 2] = r.ReadInt32(); tris[i + 1] = r.ReadInt32(); }
				var mesh = new Mesh { name = name };
				mesh.vertices = at; mesh.normals = face; mesh.uv = uv; mesh.boneWeights = on; mesh.triangles = tris; mesh.bindposes = binds;
				mesh.RecalculateTangents();
				bool gun = name.StartsWith("m4a1");
				var paint = new Material(Shader.Find("Run2/Gun"));
				paint.mainTexture = Resources.Load<Texture2D>("Run2/m4/color");
				paint.SetFloat("_Flat", gun ? 0f : 1f);
				if (gun)
				{
					int tube = System.Array.FindIndex(bones, b => b != null && b.name == "v_weapon_silencer");
					Vector3 mid = Vector3.zero, tip = Vector3.zero;
					foreach (var q in at) mid += q / count;
					float far = 0f;
					for (int i = 0; i < count; i++) if (on[i].boneIndex0 == tube && Mathf.Abs(at[i].z - mid.z) > far) { far = Mathf.Abs(at[i].z - mid.z); tip = at[i]; }
					Vector3 sum = Vector3.zero; int ends = 0;
					for (int i = 0; i < count; i++) if (on[i].boneIndex0 == tube && Mathf.Abs(at[i].z - tip.z) < .01f) { sum += at[i]; ends++; }
					if (ends > 0) { muzzle = binds[tube].MultiplyPoint3x4(sum / ends); tubeBone = bones[tube]; }
					paint.SetTexture("_Bump", Resources.Load<Texture2D>("Run2/m4/normal"));
					paint.SetTexture("_Orm", Resources.Load<Texture2D>("Run2/m4/orm"));
				}
				var go = new GameObject(gun ? "gun" : "arms") { layer = layer };
				go.transform.SetParent(root, false);
				var skin = go.AddComponent<SkinnedMeshRenderer>();
				skin.sharedMesh = mesh;
				skin.bones = bones;
				skin.rootBone = root;
				skin.sharedMaterial = paint;
				skin.quality = SkinQuality.Bone4;
				skin.updateWhenOffscreen = true;
				skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
				skin.receiveShadows = false;
				if (gun) Skin = skin;
			}
			clips = new Clip[r.ReadInt32()];
			for (int i = 0; i < clips.Length; i++)
			{
				var c = clips[i] = new Clip { name = Word(r), fps = r.ReadInt32(), frames = r.ReadInt32() };
				c.v = new float[c.frames * n * Stride];
				for (int k = 0; k < c.v.Length; k++) c.v[k] = r.ReadSingle();
			}
		}
		sound = hold.gameObject.AddComponent<AudioSource>();
		sound.playOnAwake = false;
		sound.spatialBlend = 0f;
		equipSound = Resources.Load<AudioClip>("Run2/m4/equip");
		shootSound = Resources.Load<AudioClip>("Run2/m4/shoot");
		reloadSound = Resources.Load<AudioClip>("Run2/m4/reload");

		arms = Run2GunArms.Make(root, bones, binds);

		flash = GameObject.CreatePrimitive(PrimitiveType.Quad).transform;
		Object.Destroy(flash.GetComponent<Collider>());
		flash.name = "flash";
		flash.SetParent(hold, false);
		flashPaint = new Material(Shader.Find("Legacy Shaders/Particles/Additive")) { mainTexture = Resources.Load<Texture2D>("Run2/portals/glow") };
		flash.GetComponent<MeshRenderer>().sharedMaterial = flashPaint;
		flash.gameObject.SetActive(false);
		Play(0, 0f, 0f);
	}

	Clip Named(string name) { return System.Array.Find(clips, c => c.name == name); }

	void Play(int which, float from, float soft) { Play(clips[which], from, clips[which].Length, 1f, soft); }

	void Play(Clip c, float from, float to, float pace, float soft)
	{
		for (int i = 0; i < bones.Length; i++) { fromAt[i] = bones[i].localPosition; fromTurn[i] = bones[i].localRotation; }
		clip = c; time = from; end = to; speed = pace; blend = blendFor = soft;
	}

	public SkinnedMeshRenderer Skin { get; private set; }

	public void Rest() { Play(2, 0f, 0f); Pose(0f); }

	public Vector3 Bone(string name, string side = ".R") { return System.Array.Find(bones, b => b.name == "DEF-" + name + side).position; }

	public void Wear(int glove) { if (arms != null) arms.Wear(glove); }

	void Say(AudioClip c, float loud) { if (c != null) sound.PlayOneShot(c, loud); }

	public void Equip()
	{
		auto = held = false;
		Play(Named("Equip"), 0f, Named("Equip").Length, 1.6f, 0f);
		sound.Stop();
		Say(equipSound, .7f);
	}

	public void Inspect()
	{
		if (clip == Named("Reload") || clip == Named("Equip") || aiming) return;
		Play(Named("Inspect"), 0f, Named("Inspect").Length, 1f, .15f);
	}

	public void Reload()
	{
		if (clip == Named("Reload") || clip == Named("Equip") || left == Magazine) return;
		auto = false;
		Play(Named("Reload"), 0f, Named("Reload").Length, 1.4f, .12f);
		Say(reloadSound, .7f);
	}

	public void Trigger(bool down)
	{
		var shots = Named("Shots");
		bool first = down && !held;
		held = down;
		if (!down)
		{
			if (auto) { auto = false; Play(shots, AutoEnd, shots.Length, 1f, .08f); }
			return;
		}
		if (clip == Named("Equip") || clip == Named("Reload") || since < Between) return;
		if (left == 0) { Reload(); return; }
		since = since < Between * 2f ? since - Between : 0f;
		left--;
		if (eye != null) Run2Fight.Shot(eye.transform, Muzzle);
		Say(shootSound, .55f);
		lit = .035f;
		if (first) Play(shots, ShotFrom, ShotEnd, 1f, .03f);
		else if (!auto) { auto = true; Play(shots, AutoFrom, AutoTo, AutoSpeed, .06f); }
	}

	public void Step(float dt, Vector3 move, Quaternion turn)
	{
		since += dt;
		time += dt * speed;
		if (time >= end)
		{
			if (auto) time = AutoFrom + Mathf.Repeat(time - AutoFrom, AutoTo - AutoFrom);
			else
			{
				if (clip == Named("Reload")) left = Magazine;
				Play(2, 0f, 0f);
				end = 1e9f;
			}
		}
		hold.localScale = Vector3.one;
		Pose(dt);

		var pivot = new Vector3(0f, -.2f, .45f);
		var half = Quaternion.Slerp(Quaternion.identity, turn, .6f);
		root.localPosition = pivot + half * (-Eye - pivot) + move * .7f;
		root.localRotation = half;
		aim = Mathf.MoveTowards(aim, aiming ? 1f : 0f, dt / AimTime);
		if (aim > 0f)
		{
			var level = Quaternion.Slerp(Quaternion.identity, turn, .1f) * Quaternion.Inverse(Quaternion.LookRotation(SightFront - SightBack, SightUp));
			root.localPosition = Vector3.Lerp(root.localPosition, Vector3.forward * SightFar - level * SightBack + move * .08f, Aimed);
			root.localRotation = Quaternion.Slerp(half, level, Aimed);
		}
		if (arms != null) arms.Follow();
		if (eye != null) hold.localScale = new Vector3(1f, 1f, Mathf.Tan(Wide * .5f * Mathf.Deg2Rad) / Mathf.Tan(eye.fieldOfView * .5f * Mathf.Deg2Rad));

		lit -= dt;
		if (flash.gameObject.activeSelf != lit > 0f)
		{
			flash.gameObject.SetActive(lit > 0f);
			flash.localScale = Vector3.one * Random.Range(.05f, .09f);
		}
		if (lit > 0f)
		{
			flash.position = Muzzle;
			if (eye != null) flash.rotation = eye.transform.rotation * Quaternion.Euler(0f, 0f, Random.value * 360f);
			flashPaint.SetColor("_TintColor", new Color(1f, .75f, .4f, .35f));
		}
	}

	Vector3 Muzzle { get { return tubeBone != null ? tubeBone.TransformPoint(muzzle) : root.position; } }

	void Pose(float dt)
	{
		float f = Mathf.Min(time, clip.Length) * clip.fps, soft = 1f;
		int n = bones.Length, a = Mathf.Clamp((int)f, 0, clip.frames - 1), b = Mathf.Min(a + 1, clip.frames - 1);
		float u = f - a;
		if (blend > 0f) { blend -= dt; soft = Mathf.SmoothStep(0f, 1f, 1f - Mathf.Max(0f, blend) / blendFor); }
		var v = clip.v;
		for (int i = 0; i < n; i++)
		{
			int p = (a * n + i) * Stride, q = (b * n + i) * Stride;
			var at = Vector3.Lerp(At(v, p), At(v, q), u);
			var turn = Quaternion.Slerp(Turn(v, p), Turn(v, q), u);
			if (soft < 1f) { at = Vector3.Lerp(fromAt[i], at, soft); turn = Quaternion.Slerp(fromTurn[i], turn, soft); }
			bones[i].localPosition = at;
			bones[i].localRotation = turn;
			bones[i].localScale = new Vector3(v[p + 7], v[p + 8], v[p + 9]);
		}
	}

	static Vector3 At(float[] v, int p) { return new Vector3(-v[p], v[p + 1], v[p + 2]); }

	static Quaternion Turn(float[] v, int p) { return new Quaternion(v[p + 3], -v[p + 4], -v[p + 5], v[p + 6]); }
}
public class Run2GunArms
{
	class Part { public Transform from, to; public Quaternion fix; }

	class Side
	{
		public Transform fromShoulder, fromElbow, fromHand, shoulder, elbow, roll, hand;
		public Matrix4x4 shoulderBind, elbowBind, rollBind, handBind;
		public Quaternion fix;
		public float upper, lower;
		public Transform[] fromKnuckles, knuckles;
		public Vector3 middle;
		public readonly List<Part> fingers = new List<Part>();
	}

	static readonly string[] Theirs = { "f_index", "f_middle", "f_ring", "f_pinky", "thumb" }, Ours = { "Index", "Middle", "Ring", "Pinky", "Thumb" };

	readonly Run2Arms arms;
	readonly Side[] sides = new Side[2];
	public static float Longer = 2.2f;

	public static Run2GunArms Make(Transform root, Transform[] bones, Matrix4x4[] binds)
	{
		var arms = Run2Arms.Make(root);
		if (arms == null) return null;
		foreach (var r in arms.root.GetComponentsInChildren<MeshRenderer>(true)) if (r.name.StartsWith("knife")) r.gameObject.SetActive(false);
		var made = new Run2GunArms(arms);
		if (made.Learn(bones, binds)) return made;
		Object.Destroy(arms.root.gameObject);
		return null;
	}

	Run2GunArms(Run2Arms a) { arms = a; }

	public void Wear(int glove) { arms.Wear(glove); }

	static Quaternion Frame(Vector3 ahead, Vector3 across) { return Quaternion.LookRotation(ahead, Vector3.Cross(ahead, across)); }

	bool Learn(Transform[] bones, Matrix4x4[] binds)
	{
		var theirs = new Dictionary<string, int>();
		for (int i = 0; i < bones.Length; i++) theirs[bones[i].name] = i;
		var all = new Dictionary<string, Transform>();
		foreach (var t in arms.root.GetComponentsInChildren<Transform>(true)) all[t.name] = t;
		SkinnedMeshRenderer skin = null;
		foreach (var r in arms.root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (all.ContainsKey("fpArms_RightHand") && System.Array.IndexOf(r.bones, all["fpArms_RightHand"]) >= 0) skin = r;
		if (skin == null) return false;
		skin.updateWhenOffscreen = true;
		var ours = new Dictionary<Transform, Matrix4x4>();
		var poses = skin.sharedMesh.bindposes;
		for (int i = 0; i < skin.bones.Length; i++) if (skin.bones[i] != null) ours[skin.bones[i]] = poses[i].inverse;
		float theirSize = 0f, ourSize = 0f;
		for (int s = 0; s < 2; s++)
		{
			string end = s == 0 ? ".R" : ".L", name = "fpArms_" + (s == 0 ? "Right" : "Left");
			var side = sides[s] = new Side();
			System.Func<string, Transform> F = n => bones[theirs["DEF-" + n + end]];
			System.Func<string, Matrix4x4> A = n => binds[theirs["DEF-" + n + end]].inverse;
			System.Func<string, Transform> T = n => all[name + n];
			foreach (var n in new[] { "Arm", "ForeArm", "Hand", "HandIndex1", "HandMiddle1", "HandPinky1" }) if (!all.ContainsKey(name + n) || n.StartsWith("Hand") && !ours.ContainsKey(all[name + n])) { Debug.LogWarning("[RUN2] gun arms: no " + name + n); return false; }
			side.fromShoulder = F("upper_arm"); side.fromElbow = F("forearm"); side.fromHand = F("hand");
			side.shoulder = T("Arm"); side.elbow = T("ForeArm"); side.hand = T("Hand");
			all.TryGetValue(name + "ForeArmRoll", out side.roll);
			if (!ours.ContainsKey(side.shoulder) || !ours.ContainsKey(side.elbow)) { Debug.LogWarning("[RUN2] gun arms: the sleeve has no upper bones"); return false; }
			side.shoulderBind = ours[side.shoulder]; side.elbowBind = ours[side.elbow]; side.handBind = ours[side.hand];
			if (side.roll != null && !ours.TryGetValue(side.roll, out side.rollBind)) side.roll = null;
			side.upper = Vector3.Distance(side.shoulder.position, side.elbow.position);
			side.lower = Vector3.Distance(side.elbow.position, side.hand.position);
			side.fromKnuckles = new[] { F("f_index.01"), F("f_middle.01"), F("f_pinky.01") };
			side.knuckles = new[] { T("HandIndex1"), T("HandMiddle1"), T("HandPinky1") };
			Vector3 a0 = Place(A("hand")), b0 = Place(ours[side.hand]);
			Vector3 aAcross = Place(A("f_pinky.01")) - Place(A("f_index.01")), bAcross = Place(ours[side.knuckles[2]]) - Place(ours[side.knuckles[0]]);
			Vector3 aAhead = Place(A("f_middle.01")) - a0, bAhead = Place(ours[side.knuckles[1]]) - b0;
			theirSize += aAhead.magnitude; ourSize += Vector3.Distance(side.knuckles[1].position, side.hand.position);
			side.fix = Fix(A("hand"), Frame(aAhead, aAcross), ours[side.hand], Frame(bAhead, bAcross));
			foreach (var k in side.knuckles) side.middle += side.hand.InverseTransformPoint(k.position) / 3f;
			for (int f = 0; f < 5; f++)
			{
				Vector3 aWay = aAhead, bWay = bAhead;
				for (int j = 1; j <= 3; j++)
				{
					Transform to;
					string from = Theirs[f] + ".0" + j;
					if (!all.TryGetValue(name + "Hand" + Ours[f] + j, out to) || !ours.ContainsKey(to) || !theirs.ContainsKey("DEF-" + from + end)) continue;
					if (j < 3)
					{
						Transform next;
						aWay = Place(A(Theirs[f] + ".0" + (j + 1))) - Place(A(from));
						if (all.TryGetValue(name + "Hand" + Ours[f] + (j + 1), out next) && ours.ContainsKey(next)) bWay = Place(ours[next]) - Place(ours[to]);
					}
					side.fingers.Add(new Part { from = F(from), to = to, fix = Fix(A(from), Frame(aWay, aAcross), ours[to], Frame(bWay, bAcross)) });
				}
			}
		}
		float grow = theirSize / ourSize;
		arms.root.localScale *= grow;
		foreach (var side in sides) { side.upper *= grow; side.lower *= grow; }
		return true;
	}

	static Vector3 Place(Matrix4x4 m) { return m.GetColumn(3); }

	static Quaternion Fix(Matrix4x4 a, Quaternion aFrame, Matrix4x4 b, Quaternion bFrame) { return Quaternion.Inverse(a.rotation) * aFrame * Quaternion.Inverse(bFrame) * b.rotation; }

	static Quaternion Along(Quaternion next, Matrix4x4 nextBind, Matrix4x4 bind, Matrix4x4 endBind, Vector3 way)
	{
		var q = next * (Quaternion.Inverse(nextBind.rotation) * bind.rotation);
		return Quaternion.FromToRotation(q * (Quaternion.Inverse(bind.rotation) * (Place(endBind) - Place(bind))), way) * q;
	}

	public void Follow()
	{
		foreach (var s in sides)
		{
			var turn = s.fromHand.rotation * s.fix;
			Vector3 middle = Vector3.zero;
			foreach (var k in s.fromKnuckles) middle += k.position / 3f;
			Vector3 wrist = middle - turn * Vector3.Scale(s.hand.lossyScale, s.middle);
			Vector3 elbow = wrist + (s.fromElbow.position - s.fromHand.position).normalized * s.lower;
			Vector3 shoulder = elbow + (s.fromShoulder.position - s.fromElbow.position).normalized * s.upper * Longer;

			var low = Along(turn, s.handBind, s.elbowBind, s.handBind, wrist - elbow);
			var up = Along(low, s.elbowBind, s.shoulderBind, s.elbowBind, elbow - shoulder);
			s.shoulder.SetPositionAndRotation(shoulder, up);
			s.elbow.SetPositionAndRotation(elbow, low);
			if (s.roll != null)
			{
				var back = Quaternion.Inverse(s.elbowBind.rotation);
				float size = s.lower / Vector3.Distance(Place(s.elbowBind), Place(s.handBind));
				s.roll.SetPositionAndRotation(elbow + low * (back * (Place(s.rollBind) - Place(s.elbowBind))) * size, low * (back * s.rollBind.rotation));
			}
			s.hand.SetPositionAndRotation(wrist, turn);
			foreach (var f in s.fingers) f.to.rotation = f.from.rotation * f.fix;
		}
	}
}
