using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(110)]
public class Run2Third : MonoBehaviour
{
	const float Near = 1f, Closest = 1.6f, Furthest = 9f;

	static Run2Third me;

	FirstPersonController fpc;
	CharacterController cc;
	PlayerWallWalk walls;
	Camera cam;
	Transform camOffset, body, hips;
	Animator moves;
	GameObject capeOn, effectOn, heldOn;
	Behaviour effects;
	bool effectsOff;
	int cape, effect, held;
	float look, back, air;
	bool moved;
	float saveIn;
	Vector3 home;
	readonly RaycastHit[] hits = new RaycastHit[24];

	public static bool On { get { return me != null && me.body != null && Wanted && !Run2Spectate.On; } }

	static bool Wanted { get { return (Run2Look.Third || Run2Emotes.Mine > 0) && !Run2Fight.On; } }

	void Awake() { me = this; }

	void OnEnable()
	{
		Camera.onPreCull += Before;
		Camera.onPostRender += After;
	}

	void OnDisable()
	{
		Camera.onPreCull -= Before;
		Camera.onPostRender -= After;
	}

	void Update()
	{
		if (SceneManager.GetActiveScene().name != "GameScene") return;
		if (Run2Keys.Down(Run2Bind.Third) && !Run2Fight.On && !Run2Settings.Open && !Run2Settings.Typing && !Run2Spectate.On && !Run2Board.On)
		{
			Run2Look.Third = !Run2Look.Third;
			Run2Look.Save();
		}
		if (!Wanted || body != null && fpc != null || (look -= Time.unscaledDeltaTime) > 0f) return;
		look = .3f;
		Make();
	}

	void Make()
	{
		if (body != null) Destroy(body.gameObject);
		body = null;
		fpc = FindObjectOfType<FirstPersonController>();
		var net = FindObjectOfType<GameNetwork>();
		if (fpc == null || net == null || net.playerPrefab == null) return;
		cam = fpc.GetComponentInChildren<Camera>();
		var from = net.playerPrefab.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "ybot_lod");
		if (cam == null || from == null) return;
		cc = fpc.GetComponent<CharacterController>();
		effects = cam.GetComponent("PostProcessLayer") as Behaviour;
		effectsOff = false;
		walls = fpc.GetComponent<PlayerWallWalk>();
		camOffset = fpc.transform.Find("CamOffset");
		body = new GameObject("Run2 own body").transform;
		var y = Instantiate(from.gameObject, body, false).transform;
		y.gameObject.SetActive(true);
		foreach (var c in y.GetComponentsInChildren<Collider>(true)) Destroy(c);
		foreach (var r in y.GetComponentsInChildren<Renderer>(true)) if (!(r is SkinnedMeshRenderer)) r.enabled = false;
		foreach (var c in y.GetComponentsInChildren<Canvas>(true)) c.enabled = false;
		if (Run2Maps.Active)
		{
			foreach (var r in y.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (r.name.StartsWith("Alpha_")) r.gameObject.SetActive(false);
			Run2Players.Soldier(y);
		}
		moves = y.GetComponent<Animator>();
		hips = y.Find("Armature/mixamorig:Hips");
		capeOn = effectOn = null;
		cape = effect = 0;
		held = -1;
	}

	void LateUpdate()
	{
		if (body == null) return;
		bool on = On && fpc != null && cam != null;
		if (on)
		{
			var way = Way();
			Zoom();
			float room = Room(way);
			back = room < back ? room : Mathf.MoveTowards(back, room, Time.unscaledDeltaTime * 14f);
			on = back > Near;
		}
		if (body.gameObject.activeSelf != on) body.gameObject.SetActive(on);
		bool pause = on && !Run2Maps.Active;
		if (effects != null && pause != effectsOff && (effectsOff || effects.enabled))
		{
			effectsOff = pause;
			effects.enabled = !pause;
		}
		if (!on) return;

		Vector3 shift = camOffset != null ? camOffset.localPosition - Vector3.up * BhopMotor.EyeOffset : Vector3.zero;
		bool left = !BhopMotor.Active && walls != null && walls.isWallLeft, right = !BhopMotor.Active && walls != null && walls.isWallRight;
		body.SetPositionAndRotation(fpc.transform.TransformPoint(shift), Quaternion.Euler(0f, Run2Emotes.Mine > 0 ? Run2Emotes.Yaw : fpc.transform.eulerAngles.y, right ? 30f : left ? -30f : 0f));
		Move(left || right);
		if (Run2Maps.Active) Wear();
		if (moves != null) Run2Poser.Play(moves.transform, Run2Emotes.Mine, Run2Look.InHand);
	}

	void Move(bool wall)
	{
		if (moves == null) return;
		Vector3 v = cc != null && fpc.enabled ? cc.velocity : Vector3.zero;
		float speed = !fpc.enabled ? 0f : BhopMotor.Active ? BhopMotor.Speed : new Vector2(v.x, v.z).magnitude;
		bool floor = Physics.Raycast(fpc.transform.position, Vector3.down, 1.1f, ~(1 << 2), QueryTriggerInteraction.Ignore);
		air = floor ? 0f : air + Time.deltaTime;
		moves.SetBool("isSurfMode", false);
		moves.SetBool("isRunning", speed > .4f && air < .06f);
		moves.SetBool("isJumping", air >= .06f && !wall);
		moves.SetBool("isWallWalking", wall);
		moves.SetBool("isIdle", speed <= .4f && air < .06f);
		moves.SetFloat("speed", speed * .125f);
	}

	void Wear()
	{
		if (hips == null) return;
		var own = Run2Custom.Cape;
		int wants = own != null ? 1000 + own.GetInstanceID() : Run2Look.Cape;
		if (cape != wants)
		{
			cape = wants;
			if (capeOn != null) Destroy(capeOn);
			capeOn = Run2Players.Cloak(hips, cape, own);
		}
		if (effect != Run2Look.Effect)
		{
			effect = Run2Look.Effect;
			if (effectOn != null) Destroy(effectOn);
			effectOn = Run2Players.Sparkle(hips, effect - 1);
		}
		if (held != Run2Look.InHand)
		{
			held = Run2Look.InHand;
			if (heldOn != null) Destroy(heldOn);
			heldOn = Run2Held.Give(body, held);
		}
	}

	void Zoom()
	{
		float wheel = Input.mouseScrollDelta.y;
		if (wheel != 0f && !Run2Settings.Open && !Run2Settings.Typing && !Run2Board.On && Cursor.lockState == CursorLockMode.Locked)
		{
			Run2Look.ThirdFar = Mathf.Clamp(Run2Look.ThirdFar - wheel * .4f, Closest, Furthest);
			saveIn = 1f;
		}
		if (saveIn > 0f && (saveIn -= Time.unscaledDeltaTime) <= 0f) Run2Look.Save();
	}

	float Room(Vector3 way)
	{
		float far = Run2Look.ThirdFar;
		int n = Physics.SphereCastNonAlloc(cam.transform.position, .2f, way, hits, far, ~(1 << 2), QueryTriggerInteraction.Ignore);
		for (int i = 0; i < n; i++)
		{
			if (hits[i].collider.transform.IsChildOf(fpc.transform) || hits[i].distance <= 0f) continue;
			far = Mathf.Min(far, hits[i].distance);
		}
		return Mathf.Max(.1f, far);
	}

	Vector3 Way() { return cam.transform.rotation * new Vector3(0f, .1f, -1f).normalized; }

	void Before(Camera c)
	{
		if (c != cam || moved || !On || fpc == null) return;
		if (back <= Near) return;
		moved = true;
		home = cam.transform.localPosition;
		cam.transform.position += Way() * back;
	}

	void After(Camera c)
	{
		if (c != cam || !moved) return;
		moved = false;
		cam.transform.localPosition = home;
	}
}
