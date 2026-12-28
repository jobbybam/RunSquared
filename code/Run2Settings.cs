using UnityEngine;
using UnityEngine.SceneManagement;

// Run2's own settings. The mod menu (Run2Panel) shows them.
public class Run2Settings : MonoBehaviour
{
	static bool loaded, showSpeed;
	static float volume;

	public static bool Open;

	// typing in a chat, search or room box: letters must not work as hotkeys
	public static bool Typing
	{
		get
		{
			var e = UnityEngine.EventSystems.EventSystem.current;
			var o = e != null ? e.currentSelectedGameObject : null;
			if (o == null) return false;
			var a = o.GetComponent<UnityEngine.UI.InputField>();
			var b = o.GetComponent<TMPro.TMP_InputField>();
			return a != null && a.isFocused || b != null && b.isFocused;
		}
	}

	static string message = "";
	static float messageUntil;

	static void Load()
	{
		if (loaded) return;
		loaded = true;
		showSpeed = PlayerPrefs.GetInt("run2_speed", 1) == 1;
		volume = Mathf.Clamp01(PlayerPrefs.GetFloat("run2_volume", .2f)); // starts quiet
	}

	static void Save()
	{
		PlayerPrefs.SetInt("run2_speed", showSpeed ? 1 : 0);
		PlayerPrefs.SetFloat("run2_volume", volume);
		Run2Look.Save();
		PlayerPrefs.Save();
	}

	public static bool ShowSpeed { get { Load(); return showSpeed; } set { showSpeed = value; } }

	public static float Volume { get { Load(); return volume; } set { AudioListener.volume = volume = Mathf.Clamp01(value); } }

	static int closedAt = -9;

	// also true just after it closes, so the same key press does nothing else
	public static bool Busy { get { return Open || Time.frameCount <= closedAt + 1; } }

	// hold Alt in a map to click things on the screen while you keep moving
	public static bool FreeMouse { get { return Input.GetKey(KeyCode.LeftAlt) && !Typing && SceneManager.GetActiveScene().name == "GameScene"; } }

	// True = this run must not go to Run Pro's servers: it is on a Bhop Pro map.
	public static bool HoldBack(string what)
	{
		if (!Run2Maps.Active) return false;
		Debug.Log("[RUN2] not submitted: " + what);
		return true;
	}

	public static void Say(string text)
	{
		message = text;
		messageUntil = Time.unscaledTime + 6f;
		if (Run2BhopHud.Visible) Run2BhopHud.Say("notification", text, "");
	}

	public static void Hush() { messageUntil = 0f; }

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	static void Init()
	{
		loaded = Open = false;
		message = "";
		var go = new GameObject("Run2");
		DontDestroyOnLoad(go);
		Run2Look.Load();
		Load();
		AudioListener.volume = volume;
		QualitySettings.skinWeights = SkinWeights.FourBones;
		go.AddComponent<Run2Settings>();
		go.AddComponent<Run2View>();
		go.AddComponent<Run2World>();
		go.AddComponent<Run2Songs>();
		go.AddComponent<Run2Ping>();
		go.AddComponent<Run2Players>();
		go.AddComponent<Run2Ghost>();
		go.AddComponent<Run2Hud>();
		go.AddComponent<Run2Online>();
		go.AddComponent<Run2Spectate>();
	}

	void Update()
	{
		if (Input.GetKeyDown(KeyCode.F1) && !Typing) SetOpen(!Open);
		else if (Open && Input.GetKeyDown(KeyCode.Escape)) SetOpen(false);
		// the last button clicked must not be pressed again by the jump key, nor a slider moved by A and D
		var e = UnityEngine.EventSystems.EventSystem.current;
		if (e != null)
		{
			e.sendNavigationEvents = false;
			var o = e.currentSelectedGameObject;
			if (o != null && !Input.GetMouseButton(0) && o.GetComponent<UnityEngine.UI.InputField>() == null && o.GetComponent<TMPro.TMP_InputField>() == null) e.SetSelectedGameObject(null);
		}
	}

	public static void Shut()
	{
		var s = FindObjectOfType<Run2Settings>();
		if (s != null && Open) s.SetOpen(false);
	}

	// for the MOD buttons in the game's own menus
	public static void Show()
	{
		var s = FindObjectOfType<Run2Settings>();
		if (s != null) s.SetOpen(true);
	}

	void SetOpen(bool open)
	{
		if (Open && !open) closedAt = Time.frameCount;
		Open = open;
		Run2Panel.Set(open, () => SetOpen(false));
		if (open) return;
		Save();
		var f = FindObjectOfType<FirstPersonController>();
		if (Playing) Grab();
	}

	static bool Playing
	{
		get
		{
			var f = FindObjectOfType<FirstPersonController>();
			return f != null && f.enabled && FindObjectOfType<SettingsCanvas>() == null && FindObjectOfType<ScoreBoardCanvas>() == null;
		}
	}

	static void Grab()
	{
		Cursor.lockState = CursorLockMode.Locked;
		Cursor.visible = false;
	}

	bool freed;

	void LateUpdate()
	{
		if (Open && !Run2Panel.Alive) { SetOpen(false); return; } // a new scene took it away
		bool free = FreeMouse;
		if (freed && !free && !Busy && !Typing && Playing) Grab();
		freed = free;
		if (!Open && !free) return;
		Cursor.lockState = CursorLockMode.None; // the game keeps grabbing the mouse back
		Cursor.visible = true;
	}

	public static bool Covers(Vector2 pixel) { return Open && Run2Panel.Covers(pixel); }

	// ---- messages

	void OnGUI()
	{
		Load();
		if (Time.unscaledTime >= messageUntil || Run2BhopHud.Visible) return;
		float k = Mathf.Max(1f, Screen.height / 720f);
		GUI.matrix = Matrix4x4.Scale(new Vector3(k, k, 1f));
		float w = Screen.width / k, h = Screen.height / k;
		// at the left edge like Bhop Pro's own notices, so the middle of the view stays clear
		bool inMap = SceneManager.GetActiveScene().name == "GameScene";
		var small = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontSize = 15, richText = false, wordWrap = false };
		float y = inMap ? 88f : h - 40f;
		var tint = GUI.color;
		GUI.color = new Color(.05f, .05f, .05f, .86f);
		GUI.DrawTexture(new Rect(8, y - 3, small.CalcSize(new GUIContent(message)).x + 16, 30), Texture2D.whiteTexture);
		GUI.color = tint;
		Shadowed(new Rect(14, y, w - 28, 24), message, small, Color.white);
	}

	public static void Shadowed(Rect r, string text, GUIStyle s, Color c)
	{
		s.normal.textColor = new Color(0f, 0f, 0f, .7f);
		GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, s);
		s.normal.textColor = c;
		GUI.Label(r, text, s);
	}
	public static string Nice(string n) { return n == "NPHG" || n == "Speed4Run" ? n : System.Text.RegularExpressions.Regex.Replace(n, "(?<=[a-z0-9])(?=[A-Z])", " "); }
}
