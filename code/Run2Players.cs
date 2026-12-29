using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;

public class Run2Players : MonoBehaviour
{
	class Person
	{
		public GhostPlayer ghost;
		public NetworkPlayerMp net;
		public Transform ybot;
		public GameObject[] robot;
		public SkinnedMeshRenderer soldier;
		public string styled;
		public int cape, effect, rank = -1, held = -1;
		public GameObject capeOn, effectOn, heldOn;
		public SpriteRenderer badge, icon;

		public bool hidden, close;

		public Component Self { get { return ghost != null ? (Component)ghost : net; } }
		public TextMeshPro Label { get { return ghost != null ? ghost.txtNick : net.txtNick; } }
		public string Nick { get { return ghost != null ? ghost.nick : net.nick; } }
		public bool Mine { get { return ghost != null && ghost == Run2Ghost.Mine; } }
	}

	public static readonly Color32[] Palette =
	{
		new Color32(255, 82, 82, 255), new Color32(255, 154, 61, 255), new Color32(255, 217, 61, 255), new Color32(61, 220, 107, 255),
		new Color32(23, 224, 237, 255), new Color32(77, 141, 255, 255), new Color32(164, 92, 255, 255), new Color32(255, 92, 200, 255)
	};

	public static string Mark { get { return MarkFor(Run2Look.Effect); } }
	public static string MarkFor(int effect) { return "playereffect-" + (Run2Look.ShareRun2 ? "0" + effect : effect > 0 ? "" + effect : ""); }
	const string LevelSign = "run2lv";
	public static int Shared(bool bhop) { return !Run2Look.ShareRun2 ? 0 : bhop ? Run2Look.BhopRank : Run2Look.ProLevel; }
	public static string CapeFor(int cape, int level) { return "cape-" + (cape > 0 ? "" + cape : level > 0 ? LevelSign + level : ""); }
	public static int ChosenLevel(JSONObject who, int most)
	{
		if (who == null || !who.IsObject) return 0;
		int n = 0;
		var own = who["run2_level"];
		if (own != null && own.IsNumber) n = (int)own.n;
		else
		{
			var cape = who["cape_str"];
			int i = cape != null && cape.IsString && cape.str != null ? cape.str.IndexOf(LevelSign, System.StringComparison.Ordinal) : -1;
			if (i >= 0) int.TryParse(cape.str.Substring(i + LevelSign.Length), out n);
		}
		return n > 0 && n <= most ? n : 0;
	}

	public static bool Marked(string effect)
	{
		if (effect == null) return false;
		int i = effect.LastIndexOf((char)45) + 1;
		return effect.Length - i >= 2 && effect[i] == (char)48 && char.IsDigit(effect[i + 1]);
	}

	static Dictionary<string, string[]> bones;

	readonly List<Person> people = new List<Person>();
	float wait, hue;

	void Update()
	{
		hue -= Time.unscaledDeltaTime * .35f;
		if ((wait -= Time.unscaledDeltaTime) <= 0f)
		{
			wait = .4f;
			people.RemoveAll(p => p.Self == null);
			foreach (var g in FindObjectsOfType<GhostPlayer>()) if (!people.Any(p => p.ghost == g)) Add(new Person { ghost = g });
			foreach (var n in FindObjectsOfType<NetworkPlayerMp>()) if (!people.Any(p => p.net == n)) Add(new Person { net = n });
			foreach (var p in people) { Dress(p); Wear(p); }
			foreach (var p in people) { Icon(p); Hide(p); }

			if (Run2Look.Names != 3) foreach (var p in people) Name(p);
		}
		if (Run2Look.Names == 3) foreach (var p in people) if (p.Self != null) Name(p);
		if (Run2Fight.On) foreach (var p in people) Hide(p);
		if (Run2Room.Here) foreach (var p in people)
		{
			var o = p.net == null ? null : Run2Online.Of(p.net);
			if (o != null && p.ybot != null) Run2Poser.Play(p.ybot, o.emote, o.knife);
		}
	}

	static void Hide(Person p)
	{
		bool hide = (Run2Look.Solo || p.close) && !Run2Fight.On || Run2Race.Alone || Run2Fight.Dead(p.net);
		if (p.net == null || !hide && !p.hidden) return;
		p.hidden = hide;
		foreach (var r in p.net.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = p.hidden;
		foreach (var a in p.net.GetComponentsInChildren<AudioSource>(true)) a.mute = Run2Look.Solo && !Run2Fight.On || Run2Race.Alone;
	}

	void LateUpdate()
	{
		var cam = Camera.main;
		if (cam == null) return;
		Vector3 eye = cam.transform.position;
		foreach (var p in people)
		{
			if (p.net == null || p.ybot == null) continue;
			Vector3 d = eye - p.ybot.position;
			bool close = d.y > -.5f && d.y < 2.4f && d.x * d.x + d.z * d.z < (p.close ? .56f : .42f);
			if (close == p.close) continue;
			p.close = close;
			Hide(p);
		}
	}

	void Add(Person p)
	{
		p.ybot = p.Self.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "ybot_lod");
		if (p.ybot != null) p.robot = p.ybot.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s => s.name.StartsWith("Alpha_")).Select(s => s.gameObject).ToArray();
		people.Add(p);
	}

	static int Sum(string s) { int v = 0; if (s != null) foreach (char c in s) v += c; return v; }

	static void Dress(Person p)
	{
		if (p.ybot == null) return;
		if (!Run2Maps.Active || p.soldier != null) return;
		foreach (var r in p.robot) r.SetActive(false);
		p.soldier = Soldier(p.ybot);
	}

	public static SkinnedMeshRenderer Soldier(Transform ybot)
	{
		if (bones == null)
			bones = Resources.Load<TextAsset>("Run2/bones").text.Split('\n').Select(l => l.Trim().Split('=')).Where(l => l.Length == 2).ToDictionary(l => l[0], l => l[1].Split(','));
		const string name = "body_Soldier";
		var all = new Dictionary<string, Transform>();
		foreach (var t in ybot.Find("Armature").GetComponentsInChildren<Transform>(true)) all[t.name] = t;
		var go = new GameObject(name) { layer = ybot.gameObject.layer };
		go.transform.SetParent(ybot, false);
		var r = go.AddComponent<SkinnedMeshRenderer>();
		r.sharedMesh = Resources.Load<Mesh>("Run2/mesh/" + name);
		r.bones = bones[name].Select(b => all[b]).ToArray();
		r.rootBone = all["mixamorig:Hips"];
		r.quality = SkinQuality.Bone4;
		r.localBounds = new Bounds(Vector3.zero, Vector3.one * 2.6f);
		r.sharedMaterial = Resources.Load<Material>("Run2/mat/soldier");
		var moves = ybot.GetComponent<Animator>();
		if (moves != null) moves.cullingMode = AnimatorCullingMode.AlwaysAnimate;
		return r;
	}

	static void Wear(Person p)
	{
		if (p.net == null && !p.Mine || p.ybot == null || !Run2Maps.Active) return;
		var o = p.Mine ? null : Run2Online.Of(p.net);
		if (o == null && !p.Mine) return;
		Texture2D own = p.Mine ? Run2Custom.Cape : Run2Look.HideCustom ? null : o.ownCape;
		int cape = own != null ? 1000 + own.GetInstanceID() : p.Mine ? Run2Look.Cape : o.cape, effect = p.Mine ? Run2Look.Effect : o.effect;
		var hips = p.ybot.Find("Armature/mixamorig:Hips");
		if (hips == null) return;
		if (cape != p.cape)
		{
			p.cape = cape;
			if (p.capeOn != null) Destroy(p.capeOn);
			p.capeOn = Cloak(hips, cape, own);
		}
		if (effect != p.effect)
		{
			p.effect = effect;
			if (p.effectOn != null) Destroy(p.effectOn);
			p.effectOn = Sparkle(hips, p.effect - 1);
		}
		int holds = p.Mine ? Run2Look.InHand : o.knife;
		if (holds != p.held)
		{
			p.held = holds;
			if (p.heldOn != null) Destroy(p.heldOn);
			p.heldOn = Run2Held.Give(p.ybot, holds);
		}
		if (o != null && o.rank != p.rank && p.net.txtNick != null)
		{
			p.rank = o.rank;
			if (p.badge == null)
			{
				var label = p.net.txtNick.transform;
				p.badge = new GameObject("rank").AddComponent<SpriteRenderer>();
				p.badge.transform.SetParent(label, false);
				if (p.net.mpLevelImage != null) p.net.mpLevelImage.enabled = false;
				if (p.net.mpLevelText != null) p.net.mpLevelText.enabled = false;
			}
			p.badge.sprite = Run2Level.Badge(p.rank);
			float wide = 1f / Mathf.Max(.0001f, p.badge.transform.parent.lossyScale.x);
			if (p.badge.sprite != null) p.badge.transform.localScale = Vector3.one * (.85f * wide / p.badge.sprite.bounds.size.x);
			p.badge.transform.localPosition = new Vector3(0f, .24f * wide, 0f);
		}
	}

	static void Icon(Person p)
	{
		if (p.net == null || p.net.txtNick == null) return;
		if (p.icon == null)
		{
			if (!p.net.run2) return;
			p.icon = new GameObject("run2 icon").AddComponent<SpriteRenderer>();
			p.icon.transform.SetParent(p.net.txtNick.transform, false);
			p.icon.sprite = Run2Menu.Art("ui_RSquared", 0f);
		}
		var words = p.net.txtNick.textBounds;
		p.icon.enabled = p.net.run2 && words.size.x > 0f && words.size.x < 1e4f;
		if (!p.icon.enabled || p.icon.sprite == null) return;
		float high = p.net.txtNick.fontSize * .12f;
		p.icon.transform.localScale = Vector3.one * (high / p.icon.sprite.bounds.size.y);
		p.icon.transform.localPosition = new Vector3(words.max.x + high * .7f, words.center.y, 0f);
	}

	public static GameObject Cloak(Transform hips, int n, Texture2D own = null)
	{
		var mesh = Resources.Load<Mesh>("Run2/capes/mesh");
		var cloth = own != null ? own : n == 0 ? null : Resources.Load<Texture2D>("Run2/capes/" + n % 18);
		if (cloth == null || mesh == null) return null;
		var go = Attach("cape", hips, new Vector3(.05f, .185f, .057f), new Quaternion(.668f, .668f, .233f, -.233f), .3f);
		go.AddComponent<MeshFilter>().sharedMesh = mesh;
		go.AddComponent<MeshRenderer>().sharedMaterial = new Material(Resources.Load<Material>("Run2/mat/cape")) { mainTexture = cloth };
		return go;
	}

	static GameObject Attach(string name, Transform on, Vector3 at, Quaternion turn, float size)
	{
		var go = new GameObject(name) { layer = on.gameObject.layer };
		go.transform.SetParent(on, false);
		go.transform.localPosition = at;
		go.transform.localRotation = turn;
		go.transform.localScale = Vector3.one * size;
		return go;
	}

	public static readonly string[] Pictures = { "candle", "feather", "heart", "star", "bubble_soap", "lightning_improved_3x3" };
	static readonly Color[,] Tints =
	{
		{ new Color(.44f, .6f, .22f), new Color(.37f, .76f, .31f) }, { Color.white, Color.white }, { new Color(1f, 0f, .93f), new Color(1f, 0f, .93f) },
		{ new Color(1f, .89f, 0f), new Color(1f, .89f, 0f) }, { new Color(.94f, .58f, 1f), new Color(.41f, 1f, 1f) }, { Color.white, Color.white }
	};
	public static readonly int[] Tiles = { 3, 2, 1, 1, 1, 3 };

	public static GameObject Sparkle(Transform hips, int n)
	{
		if (n < 0 || n >= Pictures.Length) return null;
		var go = Attach("effect", hips, new Vector3(0f, -.567f, 0f), Quaternion.identity, 1f);
		var ps = go.AddComponent<ParticleSystem>();
		ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
		var main = ps.main;
		main.loop = true;
		main.simulationSpace = ParticleSystemSimulationSpace.World;
		main.scalingMode = ParticleSystemScalingMode.Shape;
		main.startLifetime = n == 5 ? .25f : 1.6f;
		main.startSpeed = n == 5 ? 0f : .35f;
		main.startSize = new ParticleSystem.MinMaxCurve(n == 5 ? .5f : .12f, n == 5 ? .9f : .24f);
		main.startRotation = new ParticleSystem.MinMaxCurve(0f, n == 2 || n == 3 ? 0f : 6.28f);
		main.gravityModifier = n < 2 ? .06f : n == 4 ? -.05f : 0f;
		main.startColor = new ParticleSystem.MinMaxGradient(Tints[n, 0], Tints[n, 1]);
		main.maxParticles = 60;
		var emission = ps.emission;
		emission.rateOverTime = n == 5 ? 9f : 14f;
		var shape = ps.shape;
		shape.shapeType = ParticleSystemShapeType.Box;
		shape.position = Vector3.up * .8f;
		shape.scale = new Vector3(.8f, 1.5f, .8f);
		var fade = ps.colorOverLifetime;
		fade.enabled = true;
		var g = new Gradient();
		g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .2f), new GradientAlphaKey(1f, .7f), new GradientAlphaKey(0f, 1f) });
		fade.color = g;
		if (Tiles[n] > 1)
		{
			var sheet = ps.textureSheetAnimation;
			sheet.enabled = true;
			sheet.numTilesX = sheet.numTilesY = Tiles[n];
			sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 1f);
			sheet.frameOverTime = 0f;
		}
		go.GetComponent<ParticleSystemRenderer>().sharedMaterial = new Material(Shader.Find(n < 2 ? "Legacy Shaders/Particles/Alpha Blended" : "Legacy Shaders/Particles/Additive")) { mainTexture = Resources.Load<Texture2D>("Run2/fx/" + Pictures[n]) };
		ps.Play();
		return go;
	}

	void Name(Person p)
	{
		var label = p.Label;
		if (label == null) return;
		string plain = p.Mine ? "YOU  " + Run2Ghost.BestText : p.Nick;
		if (string.IsNullOrEmpty(plain)) return;
		if (Run2Look.Names == 0 && !p.Mine)
		{
			if (p.styled != null && label.text == p.styled) label.text = plain;
			p.styled = null;
			return;
		}
		string s = Style(plain, Sum(plain), hue);
		if (label.text == s) return;
		label.text = p.styled = s;
	}

	public static string Style(string name, int seed, float hue)
	{
		int mode = Run2Look.Names, c0 = Run2Look.NameColour > 7 ? seed & 7 : Run2Look.NameColour;
		if (mode == 0) return name;
		if (name.Contains("<") || name.Length > 24) mode = 1;
		if (mode == 1) return "<color=#" + ColorUtility.ToHtmlStringRGB(Palette[c0]) + ">" + name + "</color>";
		var b = new StringBuilder();
		for (int i = 0; i < name.Length; i++)
		{
			Color c = mode == 2 ? Color.Lerp(Palette[c0], Palette[(c0 + 3) & 7], name.Length > 1 ? (float)i / (name.Length - 1) : 0f)
				: Color.HSVToRGB(Mathf.Repeat(i * .07f + hue, 1f), .72f, 1f);
			b.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(c)).Append('>').Append(name[i]);
			if (char.IsHighSurrogate(name[i]) && i + 1 < name.Length) b.Append(name[++i]);
			b.Append("</color>");
		}
		return b.ToString();
	}
}
