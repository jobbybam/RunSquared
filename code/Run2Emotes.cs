using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class Run2Emotes : MonoBehaviour
{
	public const int Wave = 1, Point = 2, Clap = 3, Sit = 4, Show = 5, Dance = 6;
	public const int Dances = 8, Last = Dance + Dances - 1;

	static readonly string[] Names = { "WAVE", "POINT", "CLAP", "SIT", "SHOW KNIFE" };
	static readonly Vector2 Mid = new Vector2(.5f, .5f);
	static Run2Emotes me;

	Transform wheel;
	readonly List<Image> spots = new List<Image>();
	readonly List<Text> words = new List<Text>();
	int pointed;
	float began;
	FirstPersonController fpc;
	CharacterController cc;

	public static int Mine { get; private set; }
	public static float Yaw { get; private set; }

	public static bool Wheel { get { return me != null && me.wheel != null; } }

	public static string Title(int n) { return n >= Dance ? "DANCE " + (n - Dance + 1) : Names[n - 1]; }

	void Awake()
	{
		me = this;
		Mine = 0;
		SceneManager.sceneLoaded += OnScene;
	}

	void OnDestroy() { SceneManager.sceneLoaded -= OnScene; }

	void OnScene(Scene s, LoadSceneMode m)
	{
		if (m == LoadSceneMode.Additive) return;
		Mine = 0;
		Shut();
		fpc = null;
	}

	static bool Free { get { return SceneManager.GetActiveScene().name == "GameScene" && !Run2Settings.Open && !Run2Settings.Typing && !Run2Board.On && !Run2Spectate.On && !Run2Race.Busy && !Run2Fight.On; } }

	void Update()
	{
		if (wheel == null && Run2Keys.Down(Run2Bind.Emotes) && Free && FindObjectOfType<SettingsCanvas>() == null) Open();
		if (wheel != null)
		{
			if (!Free) Shut();
			else
			{
				Aim();
				if (!Run2Keys.Held(Run2Bind.Emotes) || Input.GetMouseButtonDown(0))
				{
					int n = pointed;
					Shut();
					if (n > 0) Do(n);
				}
			}
		}
		if (Mine > 0 && (!Free || Time.time > began + .15f && Moving)) Do(0);
	}

	bool Moving
	{
		get
		{
			if (fpc == null) return true;
			var d = fpc.input.direction;
			return new Vector2(d.x, d.z).magnitude > .2f || fpc.input.jump || cc != null && fpc.enabled && Mathf.Abs(cc.velocity.y) > 1.5f;
		}
	}

	public static void Do(int n)
	{
		if (me == null || n == Mine) return;
		if (n > 0)
		{
			if (!Free) return;
			if (me.fpc == null) { me.fpc = FindObjectOfType<FirstPersonController>(); if (me.fpc == null) return; me.cc = me.fpc.GetComponent<CharacterController>(); }
			Yaw = me.fpc.transform.eulerAngles.y;
			me.began = Time.time;
		}
		Mine = n;
		Run2Online.SendEmote(n);
	}

	void Open()
	{
		wheel = Run2Menu.NewCanvas("Run2 emotes", 64);
		Run2Menu.Box("dim", wheel, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Mid, new Color(0f, 0f, 0f, .35f)).GetComponent<Image>().raycastTarget = false;
		spots.Clear();
		words.Clear();
		for (int i = 0; i < Names.Length; i++) Spot(Names[i], i * 360f / Names.Length, 215f, 150f);
		for (int i = 0; i < Dances; i++) Spot("DANCE\n" + (i + 1), i * 360f / Dances, 440f, 160f);
		var c = Run2Menu.Words(Run2Menu.Rect("middle", wheel, Mid, Mid, Vector2.zero, new Vector2(200f, 60f), Mid), "EMOTES", 30, TextAnchor.MiddleCenter, Color.white);
		c.fontStyle = FontStyle.Bold;
		c.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2f, -2f);
		pointed = 0;
	}

	void Spot(string name, float turn, float far, float size)
	{
		var at = Quaternion.Euler(0f, 0f, -turn) * Vector3.up * far;
		var b = Run2Menu.Box("emote " + name, wheel, Mid, Mid, at, new Vector2(size, size), Mid, Color.white).GetComponent<Image>();
		b.sprite = Run2BhopHud.Circle;
		b.raycastTarget = false;
		spots.Add(b);
		var t = Run2Menu.Words(b.transform, name.Replace("SHOW ", "SHOW\n"), 26, TextAnchor.MiddleCenter, Color.white);
		t.fontStyle = FontStyle.Bold;
		words.Add(t);
	}

	void Aim()
	{
		Vector2 at;
		RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)wheel, Input.mousePosition, null, out at);
		pointed = 0;
		float near = 120f;
		for (int i = 0; i < spots.Count; i++)
		{
			float d = Vector2.Distance(at, spots[i].rectTransform.anchoredPosition);
			if (d < near) { near = d; pointed = i + 1; }
		}
		for (int i = 0; i < spots.Count; i++)
		{
			bool on = i + 1 == pointed;
			spots[i].color = on ? Color.white : new Color(.07f, .07f, .07f, .86f);
			words[i].color = on ? Run2Menu.Ink : Color.white;
			spots[i].transform.localScale = Vector3.one * (on ? 1.1f : 1f);
		}
	}

	void Shut()
	{
		if (wheel != null) Destroy(wheel.gameObject);
		wheel = null;
	}
}

[DefaultExecutionOrder(105)]
public class Run2Poser : MonoBehaviour
{
	class Moves { public int frames; public float[] all; public Vector3 middle; }

	const int Columns = 102;
	static Moves[] dances;
	static Dictionary<string, int> muscles;

	Animator body;
	HumanPoseHandler handler;
	HumanPose rest, pose;
	Transform hips;
	int emote, was;
	float since, weight;
	GameObject shown;
	Transform[] held;
	int knife;

	public int Emote { get { return emote; } }

	public static void Play(Transform ybot, int n, int knife = 0)
	{
		if (ybot == null) return;
		var p = ybot.GetComponent<Run2Poser>();
		if (p == null) { if (n == 0) return; p = ybot.gameObject.AddComponent<Run2Poser>(); }
		if (n < 0 || n > Run2Emotes.Last) n = 0;
		if (p.emote == n) return;
		p.emote = n;
		p.knife = knife;
		if (n == 0) { p.Hold(false, false); return; }
		p.was = n;
		p.since = 0f;
		p.Hold(n < Run2Emotes.Dance, n == Run2Emotes.Show);
	}

	void Awake()
	{
		body = GetComponent<Animator>();
		if (body == null || body.avatar == null || !body.avatar.isHuman) { enabled = false; return; }
		body.cullingMode = AnimatorCullingMode.AlwaysAnimate;
		handler = new HumanPoseHandler(body.avatar, transform);
		hips = body.GetBoneTransform(HumanBodyBones.Hips);
		if (muscles == null)
		{
			muscles = new Dictionary<string, int>();
			for (int i = 0; i < HumanTrait.MuscleCount; i++) muscles[HumanTrait.MuscleName[i]] = i;
		}
		Read();
	}

	void OnDestroy()
	{
		if (handler != null) handler.Dispose();
		if (shown != null) Destroy(shown);
	}

	static void Read()
	{
		if (dances != null) return;
		dances = new Moves[Run2Emotes.Dances];
		var file = Resources.Load<TextAsset>("Run2/emotes");
		if (file == null) return;
		using (var r = new BinaryReader(new MemoryStream(file.bytes)))
		{
			int n = r.ReadInt32();
			for (int i = 0; i < n && i < dances.Length; i++)
			{
				var m = dances[i] = new Moves { frames = r.ReadInt32() };
				m.all = new float[m.frames * Columns];
				for (int k = 0; k < m.all.Length; k++) m.all[k] = r.ReadInt16() / 6000f;
				for (int k = 0; k < m.frames; k++) m.middle += new Vector3(m.all[k * Columns], 0f, m.all[k * Columns + 2]) / m.frames;
			}
		}
	}

	void LateUpdate()
	{
		weight = Mathf.MoveTowards(weight, emote > 0 ? 1f : 0f, Time.deltaTime * 5f);
		since += Time.deltaTime;
		if (weight <= 0f) { was = 0; return; }
		if (was == 0) return;

		Vector3 at = transform.position;
		Quaternion turn = transform.rotation;
		transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
		Vector3 hipsAt = hips.localPosition;
		Quaternion hipsTurn = hips.localRotation;
		handler.GetHumanPose(ref rest);
		handler.GetHumanPose(ref pose);
		float w = Mathf.SmoothStep(0f, 1f, weight);
		if (was >= Run2Emotes.Dance) Dancing(dances[was - Run2Emotes.Dance]);
		else Made(was, since);
		for (int i = 0; i < pose.muscles.Length; i++) pose.muscles[i] = Mathf.Lerp(rest.muscles[i], pose.muscles[i], w);
		handler.SetHumanPose(ref pose);
		float own = was >= Run2Emotes.Dance ? w : 0f;
		hips.localPosition = Vector3.Lerp(hipsAt, hips.localPosition, own);
		hips.localRotation = Quaternion.Slerp(hipsTurn, hips.localRotation, own);
		if (was < Run2Emotes.Dance) Place(was, since, w);
		transform.SetPositionAndRotation(at, turn);
		if (shown != null) Turn();
	}

	void Dancing(Moves m)
	{
		if (m == null) return;
		float f = Mathf.Repeat(since * 30f, m.frames - 1);
		int a = (int)f * Columns, b = a + Columns;
		float k = f - (int)f;
		Func<int, float> V = c => Mathf.Lerp(m.all[a + c], m.all[b + c], k);
		pose.bodyPosition = new Vector3(V(0), V(1), V(2)) - m.middle;
		pose.bodyRotation = Quaternion.Slerp(new Quaternion(m.all[a + 3], m.all[a + 4], m.all[a + 5], m.all[a + 6]).normalized, new Quaternion(m.all[b + 3], m.all[b + 4], m.all[b + 5], m.all[b + 6]).normalized, k);
		for (int i = 0; i < 95 && i < pose.muscles.Length; i++) pose.muscles[i] = V(7 + i);
	}

	void Set(string muscle, float v) { int i; if (muscles.TryGetValue(muscle, out i)) pose.muscles[i] = v; }

	void Fingers(string side, float open, float thumb)
	{
		foreach (var f in new[] { "Index", "Middle", "Ring", "Little" })
			for (int i = 1; i <= 3; i++) Set(side + " " + f + " " + i + " Stretched", open);
		for (int i = 1; i <= 3; i++) Set(side + " Thumb " + i + " Stretched", thumb);
	}

	void Made(int n, float t)
	{
		switch (n)
		{
			case Run2Emotes.Wave:
				Fingers("Right", .7f, .5f);
				break;
			case Run2Emotes.Point:
				Fingers("Right", -.8f, -.6f);
				for (int i = 1; i <= 3; i++) Set("Right Index " + i + " Stretched", .8f);
				break;
			case Run2Emotes.Clap:
				Fingers("Left", .7f, .4f);
				Fingers("Right", .7f, .4f);
				break;
			case Run2Emotes.Sit:
				Fingers("Left", .3f, .2f);
				Fingers("Right", .3f, .2f);
				break;
			case Run2Emotes.Show:
				Fingers("Right", .55f, .6f);
				Set("Head Nod Down-Up", -.2f);
				break;
		}
	}

	Transform Bone(HumanBodyBones b) { return body.GetBoneTransform(b); }

	void Place(int n, float t, float w)
	{
		Transform arm = Bone(HumanBodyBones.RightUpperArm), elbow = Bone(HumanBodyBones.RightLowerArm), hand = Bone(HumanBodyBones.RightHand);
		if (arm == null || elbow == null || hand == null) return;
		Vector3 from = arm.position;
		float far = (elbow.position - from).magnitude + (hand.position - elbow.position).magnitude;
		switch (n)
		{
			case Run2Emotes.Wave:
				float side = Mathf.Sin(t * 8f);
				Limb(arm, elbow, hand, from + new Vector3(.36f + side * .17f, .6f, .2f) * far, new Vector3(.8f, -.6f, -.1f), w);
				Palm(true, new Vector3(side * .45f, 1f, .05f), Vector3.forward, w);
				break;
			case Run2Emotes.Point:
				Limb(arm, elbow, hand, from + new Vector3(-.08f, .04f, .97f) * far, new Vector3(.5f, -.8f, 0f), w);
				Palm(true, new Vector3(-.05f, .02f, 1f), new Vector3(-.3f, -1f, 0f), w);
				break;
			case Run2Emotes.Clap:
				float open = 1f - Mathf.Pow(Mathf.Abs(Mathf.Sin(t * 7f)), .6f);
				foreach (bool right in new[] { true, false })
				{
					float x = right ? 1f : -1f;
					Transform a = Bone(right ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm), b = Bone(right ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm), c = Bone(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
					var to = new Vector3(x * (.035f + open * .13f), from.y - far * .2f, from.z + far * .55f);
					Limb(a, b, c, to, new Vector3(x, -.7f, 0f), w);
					Palm(right, new Vector3(-x * .1f, .55f, .8f), new Vector3(-x, 0f, 0f), w);
				}
				break;
			case Run2Emotes.Show:
				Limb(arm, elbow, hand, from + new Vector3(-.12f, -.3f + Mathf.Sin(t * 2f) * .01f, .55f) * far, new Vector3(.45f, -1f, -.2f), w);
				Palm(true, new Vector3(-.25f, .05f, 1f), Vector3.up, w);
				break;
			case Run2Emotes.Sit:
				hips.position = Vector3.Lerp(hips.position, new Vector3(0f, .15f, -.05f), w);
				foreach (bool right in new[] { true, false })
				{
					float x = right ? 1f : -1f;
					Transform a = Bone(right ? HumanBodyBones.RightUpperLeg : HumanBodyBones.LeftUpperLeg), b = Bone(right ? HumanBodyBones.RightLowerLeg : HumanBodyBones.LeftLowerLeg), c = Bone(right ? HumanBodyBones.RightFoot : HumanBodyBones.LeftFoot);
					Limb(a, b, c, new Vector3(-x * .13f, .09f, right ? .36f : .25f), new Vector3(x, .18f, .35f), w);
					var toes = Bone(right ? HumanBodyBones.RightToes : HumanBodyBones.LeftToes);
					if (toes != null) c.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(toes.position - c.position, new Vector3(-x, -.12f, .45f)), w) * c.rotation;
					Transform s = Bone(right ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm), e = Bone(right ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm), h = Bone(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
					Limb(s, e, h, b.position + new Vector3(-x * .02f, .1f, -.09f), new Vector3(x, -.3f, -.8f), w);
					Palm(right, new Vector3(x * .25f, -.35f, 1f), new Vector3(0f, -1f, -.3f), w);
				}
				break;
		}
	}

	static void Limb(Transform a, Transform b, Transform c, Vector3 to, Vector3 bend, float w)
	{
		if (a == null || b == null || c == null) return;
		Quaternion a0 = a.localRotation, b0 = b.localRotation;
		float up = (b.position - a.position).magnitude, low = (c.position - b.position).magnitude;
		Vector3 way = to - a.position;
		float d = Mathf.Clamp(way.magnitude, Mathf.Abs(up - low) + .02f, (up + low) * .998f);
		way = way.normalized;
		to = a.position + way * d;
		float along = (up * up + d * d - low * low) / (2f * d), out1 = Mathf.Sqrt(Mathf.Max(0f, up * up - along * along));
		Vector3 joint = a.position + way * along + Vector3.ProjectOnPlane(bend, way).normalized * out1;
		a.rotation = Quaternion.FromToRotation(b.position - a.position, joint - a.position) * a.rotation;
		b.rotation = Quaternion.FromToRotation(c.position - b.position, to - b.position) * b.rotation;
		a.localRotation = Quaternion.Slerp(a0, a.localRotation, w);
		b.localRotation = Quaternion.Slerp(b0, b.localRotation, w);
	}

	void Palm(bool right, Vector3 fingers, Vector3 palm, float w)
	{
		Transform h = Bone(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand), arm = Bone(right ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
		Transform index = Bone(right ? HumanBodyBones.RightIndexProximal : HumanBodyBones.LeftIndexProximal), middle = Bone(right ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal), little = Bone(right ? HumanBodyBones.RightLittleProximal : HumanBodyBones.LeftLittleProximal);
		if (h == null || arm == null || index == null || middle == null || little == null) return;
		Vector3 ahead = middle.position - h.position, inner = Vector3.Cross(ahead, little.position - index.position) * (right ? -1f : 1f);
		var move = Quaternion.LookRotation(fingers, palm) * Quaternion.Inverse(Quaternion.LookRotation(ahead, inner));
		var end = Quaternion.Slerp(h.rotation, move * h.rotation, w);
		Vector3 bone = (h.position - arm.position).normalized;
		var part = end * Quaternion.Inverse(h.rotation);
		float twist = Mathf.DeltaAngle(0f, 2f * Mathf.Atan2(part.x * bone.x + part.y * bone.y + part.z * bone.z, part.w) * Mathf.Rad2Deg);
		arm.rotation = Quaternion.AngleAxis(twist * .5f, bone) * arm.rotation;
		h.rotation = end;
	}

	void Hold(bool empty, bool show)
	{
		if (shown != null) Destroy(shown);
		shown = null;
		if (held != null) foreach (var h in held) if (h != null) h.gameObject.SetActive(true);
		held = null;
		if (!empty) return;
		if (show) shown = Run2Held.Display(knife, gameObject.layer);
		held = GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("held ")).ToArray();
		foreach (var h in held) h.gameObject.SetActive(false);
	}

	void Turn()
	{
		var hand = body.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
		if (hand == null) hand = body.GetBoneTransform(HumanBodyBones.RightHand);
		shown.transform.SetPositionAndRotation(hand.position + Vector3.up * (.2f + Mathf.Sin(since * 2f) * .02f), Quaternion.Euler(0f, since * 70f, 0f));
		shown.transform.localScale = Vector3.one * Mathf.SmoothStep(0f, 1f, weight);
		if (!shown.activeSelf) shown.SetActive(true);
	}

	void OnDisable() { if (shown != null) shown.SetActive(false); }
}
