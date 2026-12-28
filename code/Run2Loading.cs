using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// The loading screen of a Bhop Pro map: its picture, name and goal.
public class Run2Loading : MonoBehaviour
{
	static readonly Vector2 Mid = new Vector2(.5f, .5f);
	static Run2Loading me;

	Texture2D picture;
	Transform turning;

	public static bool On { get { return me != null; } }

	public static void Go(string map)
	{
		if (me != null) DestroyImmediate(me.gameObject);
		var root = Run2Menu.NewCanvas("Run2 loading", 500);
		DontDestroyOnLoad(root.gameObject);
		me = root.gameObject.AddComponent<Run2Loading>();
		me.Build(root, map);
		me.StartCoroutine(me.Load());
	}

	void Build(Transform root, string map)
	{
		Run2Menu.Box("back", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Mid, Run2Menu.Back);
		string file = Path.Combine(Application.streamingAssetsPath, "bhop", "thumbs", map + ".jpg");
		if (File.Exists(file))
		{
			picture = new Texture2D(2, 2, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp };
			picture.LoadImage(File.ReadAllBytes(file), true);
			var far = Run2Menu.Rect("far", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Mid).gameObject.AddComponent<RawImage>();
			far.texture = picture;
			far.color = new Color(.28f, .28f, .28f);
			var fit = far.gameObject.AddComponent<AspectRatioFitter>();
			fit.aspectRatio = (float)picture.width / picture.height;
			fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
			var edge = Run2Menu.Box("edge", root, Mid, Mid, new Vector2(0f, 130f), new Vector2(812f, 812f * picture.height / picture.width), Mid, Color.white);
			var near = Run2Menu.Rect("near", edge, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-12f, -12f), Mid).gameObject.AddComponent<RawImage>();
			near.texture = picture;
		}
		string shown = map, goal = "";
		string goals = Path.Combine(Application.streamingAssetsPath, "bhop", "goals.txt"); // map, goal in seconds, name to show
		if (File.Exists(goals)) foreach (var l in File.ReadAllLines(goals)) { var p = l.Split('\t'); if (p.Length == 3 && p[0] == map) { goal = "Goal " + p[1] + " s"; shown = p[2]; } }
		string best = Run2Maps.Best(map);
		var name = Run2Menu.Words(Run2Menu.Rect("name", root, Mid, Mid, new Vector2(0f, -190f), new Vector2(1600f, 100f), Mid), Run2Settings.Nice(shown).Replace('-', ' ').ToUpperInvariant(), 72, TextAnchor.MiddleCenter, Color.white);
		name.fontStyle = FontStyle.Bold;
		Run2Menu.Words(Run2Menu.Rect("goal", root, Mid, Mid, new Vector2(0f, -260f), new Vector2(1600f, 50f), Mid), goal + (goal != "" && best != "" ? "     " : "") + (best != "" ? "Best " + best : ""), 34, TextAnchor.MiddleCenter, Run2Menu.Pale);
		turning = Run2Menu.Rect("turning", root, Mid, Mid, new Vector2(0f, -370f), Vector2.one, Mid);
		for (int i = 0; i < 8; i++)
		{
			var a = Quaternion.Euler(0f, 0f, -45f * i) * Vector3.up * 34f;
			Run2Menu.Round("dot", turning, Mid, Mid, a, new Vector2(14f, 14f), Mid, new Color(1f, 1f, 1f, 1f - i * .11f)).GetComponent<Image>().pixelsPerUnitMultiplier = 4f;
		}
	}

	void Update() { if (turning != null) turning.Rotate(0f, 0f, 200f * Time.unscaledDeltaTime); }

	IEnumerator Load()
	{
		yield return null;
		yield return null; // the screen is up before the work starts
		SceneManager.LoadScene("GameScene");
		for (int i = 0; i < 4; i++) yield return null; // the map is built in the first ones
		Destroy(gameObject);
	}

	void OnDestroy()
	{
		if (me == this) me = null;
		if (picture != null) Destroy(picture);
	}
}
