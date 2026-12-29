using UnityEngine;

[DefaultExecutionOrder(100)]
public class Run2View : MonoBehaviour
{
	static readonly string[] Holders = { "A0", "M9", "M9Y", "M9B", "KAR", "BFA" };
	static readonly string[] FingerNames = { "Index", "Middle", "Ring", "Pinky", "Thumb" };
	static readonly string[] LegBones =
	{
		"", "mixamorig:Hips", "mixamorig:Hips/mixamorig:LeftUpLeg", "mixamorig:Hips/mixamorig:LeftUpLeg/mixamorig:LeftLeg",
		"mixamorig:Hips/mixamorig:LeftUpLeg/mixamorig:LeftLeg/mixamorig:LeftFoot",
		"mixamorig:Hips/mixamorig:LeftUpLeg/mixamorig:LeftLeg/mixamorig:LeftFoot/mixamorig:LeftToeBase",
		"mixamorig:Hips/mixamorig:RightUpLeg", "mixamorig:Hips/mixamorig:RightUpLeg/mixamorig:RightLeg",
		"mixamorig:Hips/mixamorig:RightUpLeg/mixamorig:RightLeg/mixamorig:RightFoot",
		"mixamorig:Hips/mixamorig:RightUpLeg/mixamorig:RightLeg/mixamorig:RightFoot/mixamorig:RightToeBase"
	};
	static readonly Vector3 LegsAt = new Vector3(0f, -.7f, -.3f);

	static Run2View me;

	FirstPersonController fpc;
	CharacterController cc;
	Camera cam;
	Transform torso, camOffset, hand, left, legs, knife, blade, handleB;
	readonly Transform[] fingers = new Transform[15], from = new Transform[10], to = new Transform[10];
	int shownKnife = -1;
	SkinnedMeshRenderer[] runProArms;
	Run2Arms arms;
	Run2Gun gun;
	float look, baseFov, sx, svx, sy, svy, sz, svz, dip, dipSpeed, amount, step, air, fallSpeed, breath, next = 5f, clipTime;
	int clip = -1;
	Vector3 before;
	float beforeTime = -1f, lookDown;
	bool smoothing;

	void Awake()
	{
		me = this;
		UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnScene;
	}

	void OnDestroy() { UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnScene; }

	void OnScene(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) { look = 0f; if (m == UnityEngine.SceneManagement.LoadSceneMode.Single) Run2Look.Swapped = false; }

	public static void InspectNow()
	{
		if (me == null || me.hand == null) return;
		Run2Look.ShowHands = true;
		if (me.HasGun) { me.gun.Inspect(); return; }
		if (Run2Look.Gloves && me.arms != null) { me.arms.Inspect(me.turn++); return; }
		me.clip = Pick((me.clip < 0 ? Random.Range(0, 3) : me.clip + 1) % 3);
		me.clipTime = 0f;
	}

	bool HasGun { get { return gun != null && gun.root.gameObject.activeInHierarchy; } }

	public static void SwingNow()
	{
		if (me == null || me.HasGun || me.arms == null || !me.arms.root.gameObject.activeInHierarchy || Run2Fight.On && !Run2Fight.CanStab) return;
		me.arms.Swing();
		if (Run2Fight.On) Run2Fight.Stab(me.cam.transform);
	}

	public static void SwapNow(int which = -1)
	{
		if (!Run2Look.CanSwap || Run2Fight.Down) return;
		Run2Look.Swapped = which < 0 ? !Run2Look.Swapped : which == 1;
	}

	public static bool Aiming { get { return me != null && me.HasGun && me.gun.Aimed > .5f; } }

	public static int Rounds { get { return me != null && me.gun != null ? me.gun.Rounds : Run2Gun.Magazine; } }

	public static bool Armed { get { return me != null && me.HasGun; } }

	public static bool Reloading { get { return me != null && me.HasGun && me.gun.Reloading; } }

	public static void ReloadNow() { if (me != null && me.HasGun) me.gun.Reload(); }

	public static void FreshGun()
	{
		Run2Look.Swapped = false;
		if (me == null || me.gun == null) return;
		me.gun.Fill();
		if (me.HasGun) me.gun.Equip();
	}

	int turn;
	Run2Blur blur;

	static int Pick(int n) { return n == 0 && Run2Look.InHand >= 1 && Run2Look.InHand <= 3 ? 1 : n; }

	bool Bind()
	{
		fpc = FindObjectOfType<FirstPersonController>();
		if (fpc == null) return false;
		cam = fpc.GetComponentInChildren<Camera>();
		var handPrefab = Resources.Load<GameObject>("Run2/Run2Hand");
		if (cam == null || handPrefab == null) { fpc = null; return false; }
		cc = fpc.GetComponent<CharacterController>();
		camOffset = fpc.transform.Find("CamOffset");
		baseFov = cam.fieldOfView;
		lookDown = fpc.m_MouseLook.MaximumX;
		blur = cam.gameObject.AddComponent<Run2Blur>();
		blur.enabled = false;
		hand = Instantiate(handPrefab, cam.transform, false).transform;
		left = Instantiate(Resources.Load<GameObject>("Run2/Run2Left"), cam.transform, false).transform;
		left.localPosition = Run2Poses.LeftAt;
		left.localRotation = Run2Poses.LeftTurn;
		arms = Run2Arms.Make(cam.transform);
		gun = null;
		knife = hand.Find("Knife");
		blade = knife.Find("Blade");
		handleB = blade.Find("HandleB");
		for (int f = 0; f < 5; f++)
		{
			var t = hand;
			for (int i = 0; i < 3; i++) fingers[f * 3 + i] = t = t.Find("mixamorig:RightHand" + FingerNames[f] + (i + 1));
		}
		legs = null;
		runProArms = new SkinnedMeshRenderer[0];
		var ybot = cam.transform.Find("ybotArm");
		if (ybot != null)
		{
			runProArms = ybot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
			var a = ybot.GetComponent<Animator>();
			if (a != null) a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
			legs = Instantiate(Resources.Load<GameObject>("Run2/Run2Legs"), fpc.transform, false).transform;
			Transform sa = ybot.Find("Armature"), da = legs.Find("Armature");
			for (int i = 0; i < 10 && legs != null; i++)
			{
				from[i] = i == 0 ? sa : sa.Find(LegBones[i]);
				to[i] = i == 0 ? da : da.Find(LegBones[i]);
				if (from[i] == null || to[i] == null) { Destroy(legs.gameObject); legs = null; }
			}
			if (legs != null) foreach (var r in runProArms)
			{
				var part = r.name.StartsWith("Alpha_Surface") ? legs.Find("Robot0") : r.name.StartsWith("Alpha_Joints") ? legs.Find("Robot1") : null;
				if (part != null) part.GetComponent<Renderer>().sharedMaterial = r.sharedMaterial;
			}
			if (legs != null) torso = Run2Body.Fill(legs, to);
		}
		shownKnife = clip = -1;
		sx = svx = sy = svy = sz = svz = dip = dipSpeed = 0f;
		beforeTime = -1f;
		return true;
	}

	public static bool Has(string what) { return me != null && (what == "hand" ? me.hand != null : me.legs != null); }

	void Show()
	{
		bool own = Run2Look.Gloves && arms != null, bhop = Run2Maps.Active, third = Run2Third.On;
		if (blur != null && blur.enabled != Run2Look.MotionBlur) blur.enabled = Run2Look.MotionBlur;
		foreach (var r in runProArms) if (r != null) r.enabled = !bhop && Run2Look.ShowHands && !Run2Spectate.On && !third;
		if (arms != null)
		{
			var eyes = Run2Maps.Active ? Run2Spectate.Eyes1 : null;
			int knifeNow = eyes != null ? eyes.knife : Run2Fight.Holds, gloveNow = eyes != null ? eyes.glove : Run2Look.Glove;
			var held = Run2Knives.Get(knifeNow);
			bool shoots = held != null && held.kind == Run2Knives.Gun, seen = bhop && (Run2Look.ShowHands && own || Run2Fight.On) && !Run2Spectate.Behind && !third && !Run2Fight.Down;
			if (shoots && gun == null && seen) gun = Run2Gun.Make(cam.transform);
			if (gun != null && gun.root.gameObject.activeSelf != (seen && shoots))
			{
				gun.root.gameObject.SetActive(seen && shoots);
				if (seen && shoots) gun.Equip(); else gun.Away();
			}
			arms.root.gameObject.SetActive(seen && !(shoots && gun != null));
			arms.Wear(gloveNow);
			if (HasGun) gun.Wear(gloveNow);
			arms.Hold(knifeNow);
		}
		hand.gameObject.SetActive(bhop && Run2Look.ShowHands && !own && !third && !Run2Fight.On);
		left.gameObject.SetActive(bhop && Run2Look.ShowHands && !own && !third && !Run2Fight.On);
		if (legs != null)
		{
			legs.gameObject.SetActive(Run2Look.Legs && !Run2Spectate.On && !third);
			fpc.m_MouseLook.MaximumX = Run2Look.Legs ? Mathf.Max(lookDown, 72f) : lookDown;
			legs.Find("Soldier").gameObject.SetActive(bhop);
			legs.Find("Robot0").gameObject.SetActive(!bhop);
			legs.Find("Robot1").gameObject.SetActive(!bhop);
		}
		foreach (var h in new[] { hand, left })
		{
			h.Find("Glove").gameObject.SetActive(Run2Look.Gloves);
			h.Find("Robot_surf").gameObject.SetActive(!Run2Look.Gloves);
			h.Find("Robot_joint").gameObject.SetActive(!Run2Look.Gloves);
		}
		if (shownKnife == Run2Look.InHand) return;
		shownKnife = Run2Look.InHand;
		clip = -1;
		for (int i = 0; i < Holders.Length; i++) knife.Find(Holders[i]).gameObject.SetActive(i == (shownKnife == 6 ? 4 : shownKnife));
		blade.Find("L0").gameObject.SetActive(shownKnife == 0);
		blade.Find("L1").gameObject.SetActive(shownKnife == 5);
		handleB.Find("B0").gameObject.SetActive(shownKnife == 0);
		handleB.Find("B1").gameObject.SetActive(shownKnife == 5);
	}

	static void Spring(ref float x, ref float v, float target, float w, float z, float dt)
	{
		v += ((target - x) * w * w - 2f * z * w * v) * dt;
		x += v * dt;
	}

	static Quaternion Turn(float x, float y, float z)
	{
		var v = new Vector3(x, y, z);
		return Quaternion.AngleAxis(v.magnitude, v);
	}

	static float Slope(float[] k, int a, int b, int c, int col)
	{
		float d0 = (k[b + col] - k[a + col]) / (k[b] - k[a]), d1 = (k[c + col] - k[b + col]) / (k[c] - k[b]);
		return d0 * d1 <= 0f ? 0f : 2f * d0 * d1 / (d0 + d1);
	}

	public static void Sample(float[] k, float t, float[] o)
	{
		const int C = Run2Poses.Columns;
		int n = k.Length / C, i = 0;
		while (i < n - 2 && t >= k[(i + 1) * C]) i++;
		int a = i * C, b = a + C;
		float h = k[b] - k[a], u = Mathf.Clamp01((t - k[a]) / h), u2 = u * u, u3 = u2 * u;
		for (int c = 1; c < C; c++)
		{
			float m0 = i > 0 ? Slope(k, a - C, a, b, c) : 0f, m1 = i < n - 2 ? Slope(k, a, b, b + C, c) : 0f;
			o[c] = (2 * u3 - 3 * u2 + 1) * k[a + c] + (u3 - 2 * u2 + u) * h * m0 + (3 * u2 - 2 * u3) * k[b + c] + (u3 - u2) * h * m1;
		}
	}

	readonly float[] pose = new float[Run2Poses.Columns];

	void LateUpdate()
	{
		if (hand == null || fpc == null)
		{
			look -= Time.unscaledDeltaTime;
			if (look > 0f) return;
			look = .5f;
			if (!Bind()) return;
		}
		Show();
		SmoothView();
		if (legs != null && Run2Look.Legs) Legs();
		float fov = Run2Look.Fov > 0 ? Run2Look.Fovs[Run2Look.Fov] : 0f;
		float aimed = HasGun ? gun.Aimed : 0f;
		if (aimed > 0f) cam.fieldOfView = 2f * Mathf.Rad2Deg * Mathf.Atan(Mathf.Tan((fov > 0f ? fov : baseFov) * .5f * Mathf.Deg2Rad) / Mathf.Lerp(1f, Zoom, aimed));
		else if (fov > 0f) cam.fieldOfView = fov;
		else if (fovSet) cam.fieldOfView = baseFov;
		fovSet = fov > 0f || aimed > 0f;

		float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, .05f);
		if (dt <= 0f || !Run2Look.ShowHands && !Run2Fight.On || !Run2Maps.Active) return;
		if (!Run2Settings.Open && !Run2Settings.Typing && !Run2Board.On && !Run2Spectate.On)
		{
			if (Run2Keys.Down(Run2Bind.Inspect)) InspectNow();
			if (Run2Keys.Down(Run2Bind.Reload)) ReloadNow();
			if (Run2Keys.Down(Run2Bind.Swap)) SwapNow();
			else if (Input.GetKeyDown(KeyCode.Alpha1) && Run2Keys.Free(KeyCode.Alpha1)) SwapNow(0);
			else if (Input.GetKeyDown(KeyCode.Alpha2) && Run2Keys.Free(KeyCode.Alpha2)) SwapNow(1);
			else if (Input.GetMouseButtonDown(0) && Cursor.lockState == CursorLockMode.Locked && !Run2Settings.FreeMouse) SwingNow();
		}
		if (HasGun)
		{
			bool free = Cursor.lockState == CursorLockMode.Locked && !Run2Settings.Open && !Run2Settings.Typing && !Run2Board.On && !Run2Spectate.On && !Run2Settings.FreeMouse;
			gun.Aim(free && Input.GetMouseButton(1));
			gun.Trigger(free && Input.GetMouseButton(0));
		}
		Hands(dt);
	}

	const float Zoom = 1.35f;
	bool fovSet;

	void Hands(float dt)
	{
		breath += dt;
		bool grounded = cc != null && cc.isGrounded;
		Vector3 v = cc != null ? cc.velocity : Vector3.zero;
		float speed = new Vector2(v.x, v.z).magnitude, on = Run2Look.Sway ? 1f : 0f;
		var ml = fpc.m_MouseLook;
		float yaw = Mathf.Clamp(ml.mouse_x * ml.XSensitivity / dt, -500f, 500f), pitch = Mathf.Clamp(ml.mouse_y * ml.YSensitivity / dt, -400f, 400f);
		amount += ((grounded ? Mathf.Clamp01(speed / 9f) : 0f) - amount) * Mathf.Clamp01(dt * 7f);
		step = Mathf.Repeat(step + dt * (7f + Mathf.Clamp(speed, 0f, 14f) * .45f), 2f * Mathf.PI);
		if (grounded)
		{
			if (air > .22f) dipSpeed -= Mathf.Clamp(-fallSpeed, 0f, 14f) * .03f * on + .05f * on;
			air = 0f;
		}
		else { air += dt; fallSpeed = v.y; }
		for (int k = 0; k < 4; k++)
		{
			float h = dt * .25f;
			Spring(ref sx, ref svx, -yaw * .016f * on, 13f, .62f, h);
			Spring(ref sy, ref svy, pitch * .014f * on, 13f, .62f, h);
			Spring(ref sz, ref svz, -yaw * .02f * on, 9f, .55f, h);
			Spring(ref dip, ref dipSpeed, grounded ? 0f : Mathf.Clamp(-v.y * .0022f, -.022f, .022f) * on, 11f, .5f, h);
		}
		int g = Run2Look.InHand == 4 || Run2Look.InHand == 6 ? 1 : 0;
		float a = amount * on, s1 = Mathf.Sin(step), c2 = Mathf.Sin(2f * step + .6f), br = Mathf.Sin(breath * 1.5f) * on;
		Vector3 p = Run2Poses.HandAt[g] + new Vector3(sx * .0032f + s1 * .0085f * a, -sy * .0026f + dip + c2 * .006f * a + br * .0016f - .006f * a, Mathf.Abs(s1) * .004f * a);
		Quaternion r = Turn(-sy * .9f - dip * 160f + c2 * 1.4f * a + br * .35f, sx * .9f + s1 * 1.6f * a, sz * .9f - s1 * 2.2f * a);

		if (HasGun) { gun.Step(dt, p - Run2Poses.HandAt[g], r); return; }
		if (Run2Look.Gloves && arms != null)
		{
			if (!arms.Inspecting && Run2Look.Inspect && (next -= dt) <= 0f)
			{
				arms.Inspect(turn++);
				next = 12f + Random.value * 16f;
			}
			arms.Step(dt, p - Run2Poses.HandAt[g], r);
			return;
		}

		System.Array.Copy(Run2Poses.Rest, pose, pose.Length);
		if (clip < 0 && Run2Look.Inspect && (next -= dt) <= 0f)
		{
			clip = Pick(Random.Range(0, 3));
			clipTime = 0f;
		}
		if (clip >= 0)
		{
			var k = Run2Poses.Clips[clip + 3 * g];
			clipTime += dt;
			if (clipTime >= k[k.Length - Run2Poses.Columns]) { clip = -1; next = 8f + Random.value * 16f; }
			else Sample(k, clipTime, pose);
		}
		hand.localPosition = p + new Vector3(pose[1], pose[2], pose[3]);
		hand.localRotation = r * Run2Poses.HandTurn[g] * Turn(pose[4], pose[5], pose[6]);
		Quaternion spin = Turn(pose[7], 0f, 0f);
		Vector3 ring = Run2Poses.Ring[g];
		knife.localPosition = Run2Poses.KnifeAt[g] + Run2Poses.KnifeTurn[g] * (ring - spin * ring) - Vector3.up * pose[8];
		knife.localRotation = Run2Poses.KnifeTurn[g] * spin;
		blade.localRotation = Turn(-pose[12], 0f, 0f);
		handleB.localRotation = Turn(-pose[13], 0f, 0f);
		for (int i = 0; i < 15; i++) fingers[i].localRotation = Quaternion.LerpUnclamped(Run2Poses.Opened[i], Run2Poses.Closed[i], i < 3 ? pose[10] : i < 12 ? pose[9] : pose[11]);
	}

	void Legs()
	{
		Quaternion lean = Quaternion.identity;
		for (int i = 0; i < 10; i++)
		{
			Quaternion q = from[i].localRotation;
			if (i == 0) q = lean = Quaternion.Lerp(Quaternion.identity, q, .3f);
			to[i].localRotation = q;
		}
		Vector3 h = lean * new Vector3(0f, .998f, 0f);
		to[0].localPosition = new Vector3(-h.x, Mathf.Clamp(from[0].localPosition.y, -.65f, .3f), -h.z);
		if (torso != null)
		{
			torso.localPosition = to[1].localPosition;
			torso.localRotation = Quaternion.Slerp(Quaternion.identity, to[1].localRotation, .4f);
		}
		legs.localPosition = LegsAt + (camOffset != null ? camOffset.localPosition - Vector3.up * BhopMotor.EyeOffset : Vector3.zero);
	}

	public static void StepStarts(FirstPersonController f)
	{
		if (me == null || me.fpc != f) return;
		me.before = f.transform.position;
		me.beforeTime = Time.fixedTime;
	}

	void SmoothView()
	{
		if (camOffset == null || BhopMotor.Active) { smoothing = false; return; }
		bool want = Run2Look.Smooth && beforeTime >= 0f && Time.fixedTime - beforeTime < .03f;
		if (!want)
		{
			if (smoothing) camOffset.localPosition = Vector3.zero;
			smoothing = false;
			return;
		}
		Vector3 behind = before - fpc.transform.position;
		if (behind.sqrMagnitude > 9f) behind = Vector3.zero;
		camOffset.localPosition = fpc.transform.InverseTransformVector(behind * (1f - Mathf.Clamp01((Time.time - beforeTime) / Time.fixedDeltaTime)));
		smoothing = true;
	}
}

public static class Run2Body
{
	struct Point { public Vector3 at, face; public Vector2 uv; public BoneWeight on; }

	public static Transform Fill(Transform legs, Transform[] bones)
	{
		var torso = new GameObject("torso").transform;
		torso.SetParent(bones[0], false);
		torso.localPosition = bones[1].localPosition;

		var body = Resources.Load<Mesh>("Run2/mesh/body_Soldier");
		var list = Resources.Load<TextAsset>("Run2/bones");
		if (body != null && list != null)
		{
			string line = null;
			foreach (var l in list.text.Split('\n')) if (l.StartsWith("body_Soldier=")) line = l.Trim().Substring(13);
			var names = line.Split(',');
			var own = new Transform[names.Length];
			for (int i = 0; i < own.Length; i++)
				for (int k = 1; k < 10; k++) if (bones[k].name == names[i]) own[i] = bones[k];
			Put(legs.Find("Soldier").GetComponent<SkinnedMeshRenderer>(), body, own, System.Array.IndexOf(names, "mixamorig:Hips"), torso, -1f, 1.36f, .2f);
		}

		var net = Object.FindObjectOfType<GameNetwork>();
		if (net != null && net.playerPrefab != null)
			foreach (var r in net.playerPrefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
			{
				var under = r.name.StartsWith("Alpha_Surface") ? legs.Find("Robot0") : r.name.StartsWith("Alpha_Joints") ? legs.Find("Robot1") : null;
				if (under == null) continue;
				int hips = System.Array.FindIndex(r.bones, b => b != null && b.name == "mixamorig:Hips");
				if (hips < 0) continue;
				var on = new GameObject("body") { layer = under.gameObject.layer }.AddComponent<SkinnedMeshRenderer>();
				on.transform.SetParent(under, false);
				on.sharedMaterial = under.GetComponent<Renderer>().sharedMaterial;
				Put(on, r.sharedMesh, new Transform[r.bones.Length], hips, torso, 1.04f, 1.47f, .17f);
			}
		return torso;
	}

	static void Put(SkinnedMeshRenderer on, Mesh from, Transform[] own, int hips, Transform torso, float low, float high, float side)
	{
		var poses = from.bindposes;
		for (int i = 0; i < own.Length; i++) if (own[i] == null) { own[i] = torso; poses[i] = poses[hips]; }
		on.sharedMesh = Cut(from, poses, low, high, side);
		on.bones = own;
		on.rootBone = torso;
		on.localBounds = new Bounds(Vector3.zero, Vector3.one * 3f);
		on.quality = SkinQuality.Bone4;
	}

	static Mesh Cut(Mesh from, Matrix4x4[] poses, float low, float high, float side)
	{
		var at = from.vertices;
		var face = from.normals;
		var uv = from.uv;
		var on = from.boneWeights;
		var tris = from.triangles;
		var all = new System.Collections.Generic.List<Point>();
		var legs = new System.Collections.Generic.List<Point>();
		for (int i = 0; i < tris.Length; i += 3)
		{
			bool below = at[tris[i]].y < 1.15f && at[tris[i + 1]].y < 1.15f && at[tris[i + 2]].y < 1.15f;
			for (int k = 0; k < 3; k++)
			{
				int v = tris[i + k];
				(below ? legs : all).Add(new Point { at = at[v], face = face[v], uv = v < uv.Length ? uv[v] : Vector2.zero, on = on[v] });
			}
		}
		Slice(ref all, Vector3.left, -side);
		Slice(ref all, Vector3.right, -side);
		if (low < 0f) all.AddRange(legs);
		else Slice(ref all, Vector3.up, low);
		Slice(ref all, Vector3.down, -high);

		int n = all.Count;
		var a = new Vector3[n]; var f = new Vector3[n]; var u = new Vector2[n]; var w = new BoneWeight[n]; var t = new int[n];
		for (int i = 0; i < n; i++) { a[i] = all[i].at; f[i] = all[i].face; u[i] = all[i].uv; w[i] = all[i].on; t[i] = i; }
		var m = new Mesh { name = from.name + " cut" };
		m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
		m.vertices = a; m.normals = f; m.uv = u; m.boneWeights = w; m.triangles = t; m.bindposes = poses;
		m.RecalculateBounds();
		return m;
	}

	static Point Between(Point a, Point b, float s)
	{
		return new Point { at = Vector3.Lerp(a.at, b.at, s), face = Vector3.Lerp(a.face, b.face, s).normalized, uv = Vector2.Lerp(a.uv, b.uv, s), on = s < .5f ? a.on : b.on };
	}

	static void Slice(ref System.Collections.Generic.List<Point> all, Vector3 way, float limit)
	{
		var keep = new System.Collections.Generic.List<Point>();
		var rim = new System.Collections.Generic.List<Point>();
		var shape = new System.Collections.Generic.List<Point>();
		for (int i = 0; i < all.Count; i += 3)
		{
			shape.Clear();
			int cuts = 0;
			for (int k = 0; k < 3; k++)
			{
				Point p = all[i + k], q = all[i + (k + 1) % 3];
				float a = Vector3.Dot(p.at, way) - limit, b = Vector3.Dot(q.at, way) - limit;
				if (a >= 0f) shape.Add(p);
				if (a >= 0f != b >= 0f)
				{
					var x = Between(p, q, a / (a - b));
					shape.Add(x);
					rim.Add(x);
					cuts++;
				}
			}
			if (cuts == 1) rim.RemoveAt(rim.Count - 1);
			for (int k = 1; k + 1 < shape.Count; k++) { keep.Add(shape[0]); keep.Add(shape[k]); keep.Add(shape[k + 1]); }
		}
		if (rim.Count > 5)
		{
			var mid = new Point { on = rim[0].on, uv = rim[0].uv };
			mid.uv = Vector2.zero;
			foreach (var p in rim) { mid.at += p.at / rim.Count; mid.uv += p.uv / rim.Count; }
			float wide = 0f;
			foreach (var p in rim) wide = Mathf.Max(wide, (p.at - mid.at).magnitude);
			Vector3 centre = mid.at;
			mid.at -= way * wide * .3f;
			mid.face = -way;
			for (int i = 0; i + 1 < rim.Count; i += 2)
			{
				Point p = rim[i], q = rim[i + 1], c = mid;
				p.face = ((p.at - centre).normalized - way).normalized;
				q.face = ((q.at - centre).normalized - way).normalized;
				bool turned = Vector3.Dot(Vector3.Cross(p.at - mid.at, q.at - mid.at), way) > 0f;
				keep.Add(c); keep.Add(turned ? q : p); keep.Add(turned ? p : q);
			}
		}
		all = keep;
	}
}
