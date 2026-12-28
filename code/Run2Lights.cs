using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

public static class Run2Lights
{
	public const int Layer = 1;

	static bool probe, changedQuality;
	static Color flat;
	static Material sky;
	public static Material Own;
	static SphericalHarmonicsL2 around;
	static int oldPixel, oldCascades;
	static float oldDistance;
	static ShadowQuality oldShadows;

	public static bool Has { get; private set; }

	static float N(string s) { return float.Parse(s, CultureInfo.InvariantCulture); }

	public static void Leave()
	{
		Has = false;
		if (!changedQuality) return;
		changedQuality = false;
		QualitySettings.pixelLightCount = oldPixel;
		QualitySettings.shadowCascades = oldCascades;
		QualitySettings.shadowDistance = oldDistance;
		QualitySettings.shadows = oldShadows;
	}

	public static void Build(string folder, string map, Vector3 off, Transform root)
	{
		Leave();
		string file = Path.Combine(folder, "lights.txt");
		var p = File.Exists(file) ? File.ReadAllLines(file).Select(l => l.Split('\t')).FirstOrDefault(l => l[0] == map && l.Length >= 4) : null;
		if (p == null) return;
		Has = true;
		var a = p[1].Split(' ').Select(N).ToArray();
		var sh = p[2].Split(' ').Select(N).ToArray();
		probe = (int)a[0] != 3;
		flat = new Color(a[1], a[2], a[3]);
		around = new SphericalHarmonicsL2();
		for (int i = 0; i < 27; i++) around[i / 9, i % 9] = sh[i];
		if (probe && sh.Sum(x => Mathf.Abs(x)) < .05f)
		{
			probe = false;
			if (p.Length == 4 && flat.r < .22f && flat.b < .27f) flat = new Color(.69f, .74f, .8f);
		}
		sky = Own != null ? Own : Sky(p[3]);
		Apply(true);
		RenderSettings.fog = false;

		foreach (var l in Object.FindObjectsOfType<Light>()) l.cullingMask &= ~(1 << Layer);
		bool shadows = false;
		for (int i = 4; i < p.Length; i++)
		{
			var v = p[i].Split(' ').Select(N).ToArray();
			if (v.Length < 17) continue;
			var go = new GameObject("lamp");
			go.transform.SetParent(root, false);
			go.transform.SetPositionAndRotation(new Vector3(v[9], v[10], v[11]) + off, new Quaternion(v[12], v[13], v[14], v[15]));
			var l = go.AddComponent<Light>();
			l.type = (LightType)(int)v[0];
			l.color = new Color(v[1], v[2], v[3]);
			l.intensity = v[4];
			l.range = v[5];
			l.spotAngle = Mathf.Clamp(v[6], 1f, 179f);
			l.shadows = (LightShadows)(int)v[7];
			l.renderMode = LightRenderMode.ForcePixel;
			l.cullingMask = 1 << Layer;
			if (l.shadows == LightShadows.None) continue;
			l.shadowStrength = v[8];
			shadows = true;
		}
		if (!shadows) return;
		foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
			if (r.sharedMaterial.renderQueue < 2500) r.shadowCastingMode = ShadowCastingMode.TwoSided;
		oldPixel = QualitySettings.pixelLightCount;
		oldCascades = QualitySettings.shadowCascades;
		oldDistance = QualitySettings.shadowDistance;
		oldShadows = QualitySettings.shadows;
		changedQuality = true;
		QualitySettings.shadows = ShadowQuality.All;
		QualitySettings.pixelLightCount = Mathf.Max(oldPixel, 4);
		QualitySettings.shadowCascades = 2;
		QualitySettings.shadowDistance = 120f;
	}

	public static void Day(Transform root, string skyName, Color around1, Color sunColor, float power, Quaternion way)
	{
		Leave();
		Has = true;
		probe = false;
		flat = around1;
		Own = null;
		sky = Sky(skyName);
		Apply(true);
		RenderSettings.fog = false;
		foreach (var l in Object.FindObjectsOfType<Light>()) l.cullingMask &= ~(1 << Layer);
		var sun = new GameObject("sun").AddComponent<Light>();
		sun.transform.SetParent(root, false);
		sun.transform.rotation = way;
		sun.type = LightType.Directional;
		sun.color = sunColor;
		sun.intensity = power;
		sun.shadows = LightShadows.Soft;
		sun.shadowStrength = .8f;
		sun.renderMode = LightRenderMode.ForcePixel;
		sun.cullingMask = 1 << Layer;
		oldPixel = QualitySettings.pixelLightCount;
		oldCascades = QualitySettings.shadowCascades;
		oldDistance = QualitySettings.shadowDistance;
		oldShadows = QualitySettings.shadows;
		changedQuality = true;
		QualitySettings.shadows = ShadowQuality.All;
		QualitySettings.pixelLightCount = Mathf.Max(oldPixel, 2);
		QualitySettings.shadowCascades = 2;
		QualitySettings.shadowDistance = 110f;
	}

	public static void Apply(bool skyFromMap)
	{
		if (skyFromMap && sky != null) RenderSettings.skybox = sky;
		Ambient();
	}

	public static void Ambient()
	{
		if (!Has) return;
		RenderSettings.ambientMode = probe ? AmbientMode.Custom : AmbientMode.Flat;
		if (probe) RenderSettings.ambientProbe = around;
		else RenderSettings.ambientLight = flat;
	}

	static Material Sky(string name)
	{
		if (name == "" || name == "-") return null;
		var m = Resources.Load<Material>("Run2/Skies/" + name);
		if (m == null) m = Resources.Load<Material>("Skyboxes/" + name.Replace(" Cubemap", ""));
		if (m == null) Debug.LogWarning("[RUN2] no sky " + name);
		return m;
	}
}
