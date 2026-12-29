using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class Run2News : MonoBehaviour
{
	public const string Mine = "0.4";
	const string Page = "https://github.com/jobbybam/RunSquared/releases/latest";

	public static string Address = "https://api.github.com/repos/jobbybam/RunSquared/releases/latest";

	static string found = "";
	static bool asked, shut;

	Transform root;

	void Update()
	{
		bool menu = SceneManager.GetActiveScene().name == "MenuScene";
		if (menu && !asked) { asked = true; StartCoroutine(Ask()); }
		bool want = menu && !shut && found != "" && !Run2Settings.Open;
		if (want && root == null) Show();
		else if (!want && root != null) { Destroy(root.gameObject); root = null; }
	}

	public static void Again() { asked = shut = false; found = ""; }

	IEnumerator Ask()
	{
		using (var q = UnityWebRequest.Get(Address))
		{
			q.timeout = 15;
			q.SetRequestHeader("User-Agent", "RunSquared");
			yield return q.SendWebRequest();
			if (q.result != UnityWebRequest.Result.Success) yield break;
			var tag = new JSONObject(q.downloadHandler.text)["tag_name"];
			if (tag != null && tag.IsString && Newer(tag.str, Mine)) found = tag.str.TrimStart('v', 'V');
		}
	}

	public static bool Newer(string theirs, string mine)
	{
		int[] a = Parts(theirs), b = Parts(mine);
		if (a.Length == 0) return false;
		for (int i = 0; i < Mathf.Max(a.Length, b.Length); i++)
		{
			int x = i < a.Length ? a[i] : 0, y = i < b.Length ? b[i] : 0;
			if (x != y) return x > y;
		}
		return false;
	}

	static int[] Parts(string s)
	{
		s = (s ?? "").Trim().TrimStart('v', 'V');
		if (!System.Text.RegularExpressions.Regex.IsMatch(s, "^[0-9]{1,4}(\\.[0-9]{1,4}){0,3}$")) return new int[0];
		return s.Split('.').Select(int.Parse).ToArray();
	}

	void Show()
	{
		var corner = new Vector2(1f, 0f);
		root = Run2Menu.NewCanvas("Run2 news", 40);
		var box = Run2Menu.Round("box", root, corner, corner, new Vector2(-24f, 24f), new Vector2(560f, 84f), corner, new Color(.1f, .1f, .1f, .96f));
		Vector2 left = new Vector2(0f, .5f), right = new Vector2(1f, .5f);
		Run2Menu.Words(Run2Menu.Rect("words", box, left, left, new Vector2(22f, 0f), new Vector2(300f, 84f), left), "Version " + found + " is out", 28, TextAnchor.MiddleLeft, Color.white);
		var see = Run2Menu.Round("see", box, right, right, new Vector2(-72f, 0f), new Vector2(150f, 54f), right, Color.white);
		Run2Menu.Words(see, "See it", 26, TextAnchor.MiddleCenter, Run2Menu.Ink);
		Run2Menu.Click(see.gameObject.AddComponent<Button>(), () => Application.OpenURL(Page));
		var no = Run2Menu.Round("close", box, right, right, new Vector2(-12f, 0f), new Vector2(50f, 54f), right, Run2Menu.Grey);
		Run2Menu.Words(no, "X", 24, TextAnchor.MiddleCenter, Color.white);
		Run2Menu.Click(no.gameObject.AddComponent<Button>(), () => shut = true);
	}
}
