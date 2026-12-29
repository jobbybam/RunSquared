using UnityEngine;
using UnityEngine.UI;

public class Run2First : MonoBehaviour
{
	const string Asked = "run2_language_asked";
	static readonly Vector2 Mid = new Vector2(.5f, .5f);

	readonly RectTransform[] choices = new RectTransform[2];

	public static void Ask()
	{
		if (PlayerPrefs.GetInt(Asked, 0) == 1) return;
		var root = Run2Menu.NewCanvas("Run2 language", 900);
		DontDestroyOnLoad(root.gameObject);
		root.gameObject.AddComponent<Run2First>().Build(root);
	}

	void Build(Transform root)
	{
		Run2Menu.Box("back", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Mid, new Color(.03f, .03f, .03f, 1f));
		var all = Resources.Load<runpro.SO.TranslateSO>("TranslateSO");
		Choice(root, 0, "English", all == null ? null : all.Run2Flag(Run2Words.English));
		Choice(root, 1, "\u0420\u0443\u0441\u0441\u043a\u0438\u0439", all == null ? null : all.Run2Flag(Run2Words.Russian));
	}

	void Choice(Transform root, int n, string words, Sprite flag)
	{
		var b = choices[n] = Run2Menu.Round("choose " + words, root, Mid, Mid, new Vector2(n == 0 ? -260f : 260f, 0f), new Vector2(460f, 460f), Mid, Run2Menu.Grey);
		var f = Run2Menu.Box("flag", b, Mid, Mid, new Vector2(0f, 60f), new Vector2(230f, 230f), Mid, flag != null ? Color.white : Color.clear).GetComponent<Image>();
		f.sprite = flag;
		f.preserveAspect = true;
		var t = Run2Menu.Words(Run2Menu.Rect("words", b, Mid, Mid, new Vector2(0f, -140f), new Vector2(440f, 90f), Mid), words, 54, TextAnchor.MiddleCenter, Color.white);
		t.fontStyle = FontStyle.Bold;
	}

	void Update()
	{
		Cursor.lockState = CursorLockMode.None;
		Cursor.visible = true;
		for (int i = 0; i < 2; i++)
		{
			bool over = RectTransformUtility.RectangleContainsScreenPoint(choices[i], Input.mousePosition, null);
			choices[i].GetComponent<Image>().color = over ? new Color(.5f, .5f, .5f, 1f) : Run2Menu.Grey;
			if (over && Input.GetMouseButtonUp(0)) { Pick(i == 1); return; }
		}
	}

	void Pick(bool russian)
	{
		Run2Words.Pick(russian);
		PlayerPrefs.SetInt(Asked, 1);
		PlayerPrefs.Save();
		Destroy(gameObject);
	}
}
