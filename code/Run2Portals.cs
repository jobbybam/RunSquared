using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

public class Run2Portals : MonoBehaviour
{
	static readonly Dictionary<string, Color> Colours = new Dictionary<string, Color>
	{
		{ "Blue", new Color(.2f, .6f, 1f) }, { "Green", new Color(.25f, 1f, .4f) }, { "Gold", new Color(1f, .75f, .2f) },
		{ "Red", new Color(1f, .22f, .15f) }, { "Purple", new Color(.72f, .3f, 1f) }, { "Yellow", new Color(1f, .85f, .2f) }
	};

	float turn, spun;
	bool stands;
	Camera eye;

	void Start() { stands = Mathf.Abs(transform.forward.y) < .5f; }

	void LateUpdate()
	{
		if (!stands) { transform.Rotate(0f, 0f, turn * Time.deltaTime, Space.Self); return; }
		if (eye == null || !eye.isActiveAndEnabled) eye = Camera.main;
		if (eye == null) return;
		spun = Mathf.Repeat(spun + turn * Time.deltaTime, 360f);
		var way = transform.position - eye.transform.position;
		way.y = 0f;
		if (way.sqrMagnitude > .01f) transform.rotation = Quaternion.LookRotation(way) * Quaternion.Euler(0f, 0f, spun);
	}

	public static void Build(string folder, string map, Vector3 off, Transform root)
	{
		string file = Path.Combine(folder, "portalfx.txt");
		if (File.Exists(file))
			foreach (var l in File.ReadAllLines(file).Select(x => x.Split('\t')).Where(x => x.Length == 4 && x[0] == map))
			{
				var t = Run2Maps.Table(l[3]);
				Vector3 up = new Vector3(t[1], t[5], t[9]), ahead = new Vector3(t[2], t[6], t[10]);
				Vector3 at = new Vector3(t[3], t[7], t[11]) + off;
				Part(l[1], l[2], at, Stand(at, Quaternion.LookRotation(ahead, up), root), up.magnitude, root);
			}
		if (map == "SurfPortalSurf")
			foreach (var g in root.GetComponentsInChildren<BoxCollider>().Where(b => b.name == "portal" && b.size.y > 4f))
			{
				bool stands = g.size.z > g.size.y;
				var face = g.transform.rotation * Quaternion.Euler(stands ? 90f : 0f, 0f, 0f);
				Disc("portal_glow", 11f, Colours["Green"], false, 60f, g.transform.position, face, root);
				Disc("portal_glow", 9f, Colours["Green"], false, -95f, g.transform.position, face, root);
				Dust("glow", Colours["Green"], 5f, .5f, g.transform.position, face, root);
			}
	}

	static Quaternion Stand(Vector3 at, Quaternion face, Transform root)
	{
		foreach (var g in root.GetComponentsInChildren<BoxCollider>())
		{
			if (g.name != "portal" || (g.ClosestPoint(at) - at).magnitude > 1.5f) continue;
			var s = g.size;
			float thin = Mathf.Min(s.x, s.y, s.z), next = s.x + s.y + s.z - thin - Mathf.Max(s.x, s.y, s.z);
			if (thin > next * .5f) continue;
			return thin == s.z ? g.transform.rotation : thin == s.y ? g.transform.rotation * Quaternion.Euler(90f, 0f, 0f) : g.transform.rotation * Quaternion.Euler(0f, 90f, 0f);
		}
		if (Mathf.Abs((face * Vector3.forward).y) < .8f) return face;
		var near = root.GetComponentsInChildren<BoxCollider>().Where(b => b.name == "portal").OrderBy(b => (b.ClosestPoint(at) - at).sqrMagnitude).FirstOrDefault();
		if (near == null || (near.ClosestPoint(at) - at).magnitude > 4f) return face * Quaternion.Euler(90f, 0f, 0f);
		var box = near.bounds.size;
		if (box.y < Mathf.Min(box.x, box.z)) return face;
		return Quaternion.LookRotation(box.x < box.z ? Vector3.right : Vector3.forward);
	}

	static Color Named(string portal)
	{
		foreach (var c in Colours) if (portal.Contains(c.Key)) return c.Value;
		return portal.StartsWith("God") ? Colours["Red"] : portal.StartsWith("Hacker") ? Colours["Yellow"] : portal.StartsWith("Noob") ? Colours["Green"] : Colours["Blue"];
	}

	static void Part(string portal, string part, Vector3 at, Quaternion face, float size, Transform root)
	{
		var c = Named(portal);
		if (part == "PortalGlow")
		{
			Disc("portal_glow", 3.3f * size, c, false, 90f, at, face, root);
			Disc("portal_glow", 3f * size, c, false, -140f, at, face, root);
		}
		else if (part == "PortalDust") Dust(portal.Contains("Gold") ? "sparkle" : portal.Contains("Red") ? "magic_line" : "glow", c, 1.6f * size, .2f * size, at, face, root);
		else if (part == "Pulse") Disc("portal3rim", 5.8f * size, new Color(1f, .714f, .286f), true, 45f, at, face, root);
		else if (part == "PortalDark") Disc("portal3dark", 5.6f * size, new Color(.773f, .435f, 0f), false, -30f, at, face, root);
		else if (part == "PortalCenter") Disc("portal_modular", 7f * size, c * .45f, false, -60f, at, face, root);
		else if (part.StartsWith("SpinPortal")) Disc("portal_modular", 9f * size, Named(part), true, 60f, at, face, root);
		else if (part == "Particles") Dust("glow", c, 3f * size, .5f * size, at, face, root);
	}

	static Material Look(string picture, Color c, bool bright)
	{
		var m = new Material(Shader.Find(bright ? "Legacy Shaders/Particles/Additive" : "Legacy Shaders/Particles/Alpha Blended"));
		m.mainTexture = Resources.Load<Texture2D>("Run2/portals/" + picture);
		c.a = 1f;
		m.SetColor("_TintColor", c * .5f);
		return m;
	}

	static void Disc(string picture, float size, Color c, bool bright, float turn, Vector3 at, Quaternion face, Transform root)
	{
		var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
		DestroyImmediate(go.GetComponent<Collider>());
		go.name = "portal glow";
		go.transform.SetParent(root, false);
		go.transform.SetPositionAndRotation(at, face);
		go.transform.localScale = new Vector3(size, size, 1f);
		var r = go.GetComponent<MeshRenderer>();
		r.sharedMaterial = Look(picture, c, bright);
		r.shadowCastingMode = ShadowCastingMode.Off;
		go.AddComponent<Run2Portals>().turn = turn;
	}

	static void Dust(string picture, Color c, float wide, float size, Vector3 at, Quaternion face, Transform root)
	{
		var go = new GameObject("portal dust");
		go.SetActive(false);
		go.transform.SetParent(root, false);
		go.transform.SetPositionAndRotation(at, face);
		var p = go.AddComponent<ParticleSystem>();
		var main = p.main;
		main.startLifetime = new ParticleSystem.MinMaxCurve(.25f, .5f);
		main.startSpeed = -wide * 2f;
		main.startSize = new ParticleSystem.MinMaxCurve(size * .7f, size);
		main.maxParticles = 60;
		var emit = p.emission;
		emit.rateOverTime = 45f;
		var shape = p.shape;
		shape.shapeType = ParticleSystemShapeType.Circle;
		shape.radius = wide;
		shape.radiusThickness = .2f;
		var fade = p.colorOverLifetime;
		fade.enabled = true;
		var g = new Gradient();
		g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .4f), new GradientAlphaKey(0f, 1f) });
		fade.color = g;
		var r = go.GetComponent<ParticleSystemRenderer>();
		r.sharedMaterial = Look(picture, c, true);
		go.AddComponent<Run2Portals>();
		go.SetActive(true);
	}
}
