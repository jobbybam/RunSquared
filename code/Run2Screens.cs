using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Run2's look for the start-up, signing in, connecting and level loading screens (as rp/scripts/load12.py on the phone).
public static class Run2Screens
{
	static readonly Color Words = new Color(.94f, .94f, .94f), Bright = Color.white;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	static void Init()
	{
		SceneManager.sceneLoaded -= OnScene;
		SceneManager.sceneLoaded += OnScene;
	}

	static void OnScene(Scene s, LoadSceneMode mode)
	{
		foreach (var canvas in Resources.FindObjectsOfTypeAll<Canvas>().Where(c => c.gameObject.scene == s))
		{
			var t = canvas.transform;
			if (s.name == "PreInitScene" && t.name == "Canvas")
			{
				var panel = t.Find("BackgroundPanel");
				if (panel == null) continue;
				Brand(panel, 0, 1f);
				Move(panel, "LoadingImage", 0f, -130f);
				Say(panel, "LoadingText", -215f);
				Tint(panel, "LoadingImage", Bright);
				Tint(panel, "PrivacyPanel", new Color(.05f, .05f, .05f, .97f));
			}
			else if (s.name == "InitScene" && t.name == "Canvas")
			{
				Brand(t, 0, 1f);
				Move(t, "Circle half rotating fading 5", 0f, -140f);
				Tint(t, "Circle half rotating fading 5", Bright);
			}
			else if (t.name == "CanvasLogin")
			{
				Brand(t, 0, .9f);
				Move(t, "Circle half rotating 3", 0f, -132f); var globe = t.Find("Circle half rotating 3"); if (globe != null) globe.localScale = Vector3.one * .8f;
				Tint(t, "Circle half rotating 3", Bright);
				Say(t, "LoginText", -225f);
				Say(t, "loginTextInternet", -225f);
			}
			else if (t.name == "CanvasLoading")
			{
				bool level = t.GetComponent<LoadingCanvas>() != null;
				Brand(t, 1, 1f); // on top of its plain background
				if (level) { var i = t.Find("Image (1)"); if (i != null) i.gameObject.SetActive(false); }
				Move(t, "Triangle rotating 1", 0f, -125f);
				Tint(t, "Triangle rotating 1", Bright);
				Say(t, "txtLoading", level ? -160f : -225f);
			}
		}
	}

	static void Brand(Transform parent, int at, float dim)
	{
		if (parent.Find("Run2 back") != null) return;
		var back = Picture(parent, "run2_bg", "Run2 back", at, Vector2.zero, Vector2.zero);
		if (back == null) return;
		back.color = new Color(dim, dim, dim);
		back.rectTransform.anchorMin = Vector2.zero;
		back.rectTransform.anchorMax = Vector2.one;
		var fit = back.gameObject.AddComponent<AspectRatioFitter>(); // fills any screen shape without stretching
		fit.aspectRatio = (float)back.texture.width / back.texture.height;
		fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
		Picture(parent, "run2_icon", "Run2 logo", at + 1, new Vector2(0f, 190f), new Vector2(230f, 230f));
		var word = Picture(parent, "run2_word", "Run2 word", at + 2, new Vector2(0f, 20f), Vector2.one);
		word.rectTransform.sizeDelta = new Vector2(330f, 330f * word.texture.height / word.texture.width);
	}

	static RawImage Picture(Transform parent, string file, string name, int at, Vector2 pos, Vector2 size)
	{
		var tex = Resources.Load<Texture2D>("Run2/tex/" + file);
		if (tex == null) return null;
		var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage)) { layer = parent.gameObject.layer };
		go.transform.SetParent(parent, false);
		go.transform.SetSiblingIndex(at);
		var image = go.GetComponent<RawImage>();
		image.texture = tex;
		image.raycastTarget = false;
		image.rectTransform.anchoredPosition = pos;
		image.rectTransform.sizeDelta = size;
		return image;
	}

	static void Move(Transform root, string child, float x, float y)
	{
		var t = root.Find(child) as RectTransform;
		if (t != null) t.anchoredPosition = new Vector2(x, y);
	}

	static void Tint(Transform root, string child, Color c)
	{
		var t = root.Find(child);
		if (t == null) return;
		var own = t.GetComponent<Image>();
		if (own != null) own.color = c;
		else foreach (var i in t.GetComponentsInChildren<Image>(true)) i.color = c;
	}

	static void Say(Transform root, string child, float y)
	{
		var t = root.Find(child);
		var text = t == null ? null : t.GetComponent<Text>();
		if (text == null) return;
		text.color = Words;
		text.alignment = TextAnchor.MiddleCenter;
		text.rectTransform.anchoredPosition = new Vector2(0f, y);
	}
}
