using System.Collections;
using UnityEngine;

// Bhop Pro 2.8.4 movement, rewritten from the Run2 phone mod (rp/nat/mod.c, bhop()).
// A real frictionless Rigidbody (ball r 0.8 + capsule r 0.5 h 1.6, mass 10) does the moving; the game's own
// player object follows it, so jump pads, lava, checkpoints and finishes keep working.
// The ground check is one thin ray, so block corners are not "ground" and can be surfed. That is wanted.
public class BhopMotor : MonoBehaviour
{
	public struct Profile
	{
		public float maxSpeed, swipe, jump, gravity, airDrag, push, riseLimit, fallLimit, swipeCap, run, brake;

		public Profile(float maxSpeed, float swipe, float jump, float gravity, float airDrag, float push, float riseLimit, float fallLimit, float swipeCap, float run = RunSpeed, float brake = .8f)
		{
			this.maxSpeed = maxSpeed; this.swipe = swipe; this.jump = jump; this.gravity = gravity; this.airDrag = airDrag;
			this.push = push; this.riseLimit = riseLimit; this.fallLimit = fallLimit; this.swipeCap = swipeCap; this.run = run; this.brake = brake;
		}
	}

	// Bhop Pro's own numbers: speedrun, KZ, surf, parkour, custom parkour
	public static readonly Profile[] Profiles =
	{
		new Profile(28f, .1f, 4f, 12f, .98f, .75f, 17f, 1e6f, 28f),
		new Profile(11f, .1f, 6f, 12f, .94f, .75f, 11f, 1e6f, 11f),
		new Profile(16f, .1f, 5f, 9.8f, .99f, .75f, 16f, 16f, 16f),
		new Profile(16f, .8f, 4.5f, 12f, .99f, 1f, 40f, 1e6f, 14f),
		new Profile(16f, .8f, 4.5f, 12f, .99f, 1f, 22f, 1e6f, 14f),
		new Profile(14f, .04f, 5f, 12f, .8f, .15f, 14f, 1e6f, 14f), // Deathrun
		new Profile(16f, .6f, 4.5f, 12f, .97f, .5f, 30f, 1e6f, 14f, 10f, 0f) // Casual
	};

	public struct State
	{
		public Vector3 velocity;
		public Vector2 facing; // view direction (x, z) of the last step
		public float side;     // smoothed strafe key, -1..1
		public float lift;     // jump pad push, lands on the next step
	}

	public const float ShownSpeed = 51f;       // the number on screen is speed * 51
	const float RunSpeed = 8.91f;
	const float GroundRay = .805f;
	const float BodyUp = .06f;                 // body centre above the player object
	public static float EyeOffset { get { return Active ? EyeDrop : 0f; } }

	public const float EyeDrop = -.24f;               // Bhop Pro's eyes are 1.4 m up, Run Pro's 1.64 m
	const float DegreesPerLook = 14f;          // Bhop Pro turns 14 degrees per unit of swipe at sensitivity 1.00
	const float MouseBoost = .5f;              // a mouse turn gives half the speed of the same swipe
	const float PhoneFrame = .01815f / .02f;   // it uses one drawn phone frame (55 a second) of swipe per 0.02 s step

	static BhopMotor current;
	static float turned; // degrees of view turn since the last step

	FirstPersonController fpc;
	CharacterController cc;
	Transform player;
	Transform camOffset;
	Vector3 camBase;
	bool lookSmooth;
	Rigidbody rb;
	State state;
	Vector3 lastPlaced, viewFrom;
	float lastPushY, stepTime = -1f;
	bool stepped, canSmooth, running, wasReset, jumpHeld;
	int steps, padStep = -9, pad, wallLimit, wallSlow; // Bhop Pro map parts touched
	Collider lastPad;
	bool free; // off SurfSki's big pad there is no up or down limit until the next thing you touch

	public static bool Active { get { return current != null && current.running; } }

	public static float Speed { get { return Active ? new Vector2(current.state.velocity.x, current.state.velocity.z).magnitude : 0f; } }

	public static void AddTurn(float degrees) { turned += degrees; }

	public static void ResetSpeed()
	{
		if (current == null) return;
		current.state = default(State);
		current.lastPushY = 0f;
		current.canSmooth = current.free = false;
		current.wasReset = true;
	}

	// Called from FirstPersonController.FixedUpdate. True = Bhop Pro movement did this step.
	public static bool Step(FirstPersonController f)
	{
		if (!Run2Maps.Active)
		{
			if (current != null) current.Stop();
			turned = 0f;
			return false;
		}
		if (current == null || current.fpc != f)
		{
			if (current != null) Destroy(current.gameObject);
			current = Create(f);
		}
		current.DoStep();
		return true;
	}

	public static Rigidbody MakeBody(GameObject go)
	{
		var slick = new PhysicMaterial("bhop")
		{
			dynamicFriction = 0f, staticFriction = 0f, bounciness = 0f,
			frictionCombine = PhysicMaterialCombine.Minimum, bounceCombine = PhysicMaterialCombine.Minimum
		};
		go.layer = 2; // Ignore Raycast
		var ball = go.AddComponent<SphereCollider>();
		ball.radius = .8f;
		var capsule = go.AddComponent<CapsuleCollider>();
		capsule.radius = .5f;
		capsule.height = 1.6f;
		ball.sharedMaterial = capsule.sharedMaterial = slick;
		ball.contactOffset = capsule.contactOffset = .01f;
		var body = go.AddComponent<Rigidbody>();
		body.mass = 10f;
		body.drag = body.angularDrag = 0f;
		body.useGravity = false; // each mode has its own gravity, added in Compute
		body.freezeRotation = true;
		body.interpolation = RigidbodyInterpolation.None;
		body.collisionDetectionMode = CollisionDetectionMode.Discrete;
		body.sleepThreshold = 0f;
		return body;
	}

	static BhopMotor Create(FirstPersonController f)
	{
		var go = new GameObject("BhopBody");
		go.transform.position = f.transform.position + Vector3.up * BodyUp;
		var m = go.AddComponent<BhopMotor>();
		m.rb = MakeBody(go);
		m.rb.isKinematic = true;
		m.fpc = f;
		m.player = f.transform;
		m.cc = f.GetComponent<CharacterController>();
		m.camOffset = f.transform.Find("CamOffset");
		if (m.camOffset != null) m.camBase = m.camOffset.localPosition;
		m.lookSmooth = f.m_MouseLook.smooth;
		foreach (var mine in go.GetComponents<Collider>())
			foreach (var theirs in f.GetComponentsInChildren<Collider>(true))
				Physics.IgnoreCollision(mine, theirs, true);
		m.StartCoroutine(m.AfterPhysics());
		return m;
	}

	void Stop()
	{
		if (!running) return;
		running = stepped = canSmooth = false;
		rb.isKinematic = true;
		rb.detectCollisions = false;
		fpc.m_MouseLook.smooth = lookSmooth;
		if (camOffset != null) camOffset.localPosition = camBase;
	}

	void DoStep()
	{
		if (!running)
		{
			running = true;
			state = default(State);
			state.velocity = cc != null ? cc.velocity : Vector3.zero;
			rb.detectCollisions = true;
			fpc.m_MouseLook.smooth = false;
			lastPushY = fpc.m_MoveDir.y;
		}
		if (Run2Maps.Active && Run2Maps.StepStart(player.position))
		{
			ResetSpeed();
			pad = wallLimit = wallSlow = 0;
			turned = 0f;
			return;
		}
		Vector3 pos = player.position;
		if ((pos - lastPlaced).sqrMagnitude > 1f) canSmooth = false; // respawn or portal
		Vector3 centre = pos + Vector3.up * BodyUp;

		Vector3 f = player.forward;
		f.y = 0f;
		if (f.sqrMagnitude < 1e-6f) return;
		f.Normalize();

		// a jump pad, booster or wall jump asks for upward speed through the game's own variable
		float asked = fpc.m_MoveDir.y;
		if (!Run2Maps.Active && asked > .5f && asked != lastPushY) state.velocity.y = asked;
		Walls(Digital(fpc.input.direction.z));

		RaycastHit floor;
		bool grounded = Grounded(centre, out floor);
		var ride = grounded && Run2Maps.Active ? floor.collider.GetComponentInParent<Run2Carry>() : null;
		bool jump = fpc.input.jump || fpc.m_Jump;
		fpc.m_Jump = false;
		jumpHeld = jump;
		float look = Mathf.Abs(turned) / DegreesPerLook * PhoneFrame * MouseBoost;
		turned = 0f;

		var profile = Profiles[Run2Maps.Active ? Run2Maps.Profile : 0];
		if (free) profile.riseLimit = profile.fallLimit = 1e6f;

		Vector3 shift;
		Vector3 v = Compute(profile, ref state, f, Digital(fpc.input.direction.x), Digital(fpc.input.direction.z), look, jump, grounded, Time.fixedDeltaTime, out shift);

		if (ride != null) shift += ride.Moved(floor.point);
		viewFrom = pos;
		wasReset = false;
		pad = 0;
		steps++;
		if (rb.isKinematic) rb.isKinematic = false;
		rb.position = centre + shift;
		rb.velocity = v;
		stepped = true;
		stepTime = Time.fixedTime;
	}

	// speed-limit and slowing walls touched in the last step
	void Walls(float forwardKey)
	{
		if (wallSlow != 0)
		{
			float k = 1f - wallSlow * .001f;
			state.velocity.x *= k;
			state.velocity.z *= k;
			wallSlow = 0;
		}
		if (wallLimit == 0) return;
		float limit = wallLimit * .1f / ShownSpeed;
		wallLimit = 0;
		var v = state.velocity;
		if (forwardKey == 0f)
		{
			float ahead = v.x * state.facing.x + v.z * state.facing.y;
			state.velocity = new Vector3(v.x - state.facing.x * ahead, v.y, v.z - state.facing.y * ahead);
		}
		else if (forwardKey > 0f && new Vector2(v.x, v.z).magnitude > limit * .99f) state.velocity = v.normalized * limit;
	}

	void OnCollisionEnter(Collision c) { Touched(c); }

	void OnCollisionStay(Collision c) { Touched(c); }

	void Touched(Collision c)
	{
		if (!Run2Maps.Active || !stepped) return; // a skipped step (respawn) must not count as touching
		var zone = c.collider.GetComponent<Run2Zone>();
		if (zone == null) return;
		bool close = false;
		for (int i = 0; i < c.contactCount && !close; i++) close = c.GetContact(i).separation < .005f;
		if (!close) return;
		if (zone.kind == 'N' || zone.kind == 'J') Run2Level.Land(zone, state.velocity.magnitude);
		if (zone.kind != 'J') free = false;
		if (zone.kind == 'N') return;
		if (zone.kind == 'J')
		{
			// many plain-looking blocks are pads weaker than your own jump: they only act while you hold jump
			if (!jumpHeld && zone.value * .1f < Profiles[Run2Maps.Profile].jump) return;
			if (lastPad != c.collider || steps - padStep > 1) pad = zone.value;
			lastPad = c.collider;
			free = Run2Maps.Current == "SurfSki";
			padStep = steps;
		}
		else if (zone.kind == 'W') wallLimit = zone.value;
		else if (zone.kind == 'S') wallSlow = zone.value;
		else Run2Maps.Touch(zone.kind);
	}

	static bool Grounded(Vector3 centre, out RaycastHit floor)
	{
		// starts inside our own body, so it cannot hit it
		return Physics.Raycast(centre, Vector3.down, out floor, GroundRay, ~(1 << 2), QueryTriggerInteraction.Ignore);
	}

	static float Digital(float v) { return v > .2f ? 1f : v < -.2f ? -1f : 0f; }

	// One 0.02 s step in Bhop Pro's own order: read speed, limit it, then push. Returns the speed to give the body.
	public static Vector3 Compute(Profile p, ref State s, Vector3 f, float ix, float iz, float look, bool jump, bool grounded, float dt, out Vector3 shift)
	{
		float ox = s.facing.x, oz = s.facing.y;
		if (ox * ox + oz * oz < .5f) { ox = f.x; oz = f.z; }
		float z = s.velocity.x * ox + s.velocity.z * oz; // forward
		float x = s.velocity.x * oz - s.velocity.z * ox; // right: the speed turns with the view
		float y = s.velocity.y;
		float mag = Mathf.Sqrt(z * z + x * x), pushZ = 0f, pushY = 0f;

		if (grounded)
		{
			if (iz != 0f)
			{
				if (iz * z < 0f && Mathf.Abs(x) < .01f * Mathf.Abs(z)) z = 0f;
				if (mag < p.run) pushZ = p.push * iz;
			}
			else if (mag <= 2f) z = x = 0f;
			else pushZ = z < 0f ? p.brake : -p.brake;
			if (jump && y <= .1f) { y = 0f; pushY = p.jump; }
		}
		else if (iz > 0f)
		{
			if (mag < p.run) pushZ = p.push;
			if (look > .001f && mag < p.swipeCap * .9999f) pushZ += p.swipe * 4f * look;
		}
		else
		{
			z *= p.airDrag;
			x *= p.airDrag;
			if (iz < 0f) pushZ = -p.push * .1f;
		}

		y = Mathf.Clamp(y, -p.fallLimit, p.riseLimit);
		z = Mathf.Clamp(z, -p.maxSpeed, p.maxSpeed) + Mathf.Abs(x); // sideways speed joins forward speed: rubbing walls can beat the limit
		float z0 = z * dt;
		z += pushZ;
		y += pushY + s.lift - p.gravity * dt;
		s.lift = 0f;

		// strafe keys nudge the position, they do not add speed. On the phone they need forward or back held too; here A and D also work alone
		s.side = ix == 0f ? 0f : Mathf.Clamp(s.side + ix * p.push, -1f, 1f);
		float nudge = s.side * .1f, along = 0f;
		if (Mathf.Abs(nudge) > .01f)
		{
			float r = Mathf.Max(Mathf.Abs(z0), Mathf.Abs(nudge)) / Mathf.Sqrt(z0 * z0 + nudge * nudge);
			along = z0 * (r - 1f);
			nudge *= r;
		}
		else nudge = 0f;
		shift = new Vector3(f.x * along + f.z * nudge, 0f, f.z * along - f.x * nudge);
		s.facing = new Vector2(f.x, f.z);
		s.velocity = new Vector3(f.x * z, y, f.z * z);
		return s.velocity;
	}

	IEnumerator AfterPhysics()
	{
		var wait = new WaitForFixedUpdate();
		while (true)
		{
			yield return wait;
			if (!stepped || player == null) continue;
			stepped = false;
			Vector3 moved = player.position - viewFrom; // by a pad or portal, during this physics step
			float asked = fpc.m_MoveDir.y;
			state.velocity = wasReset ? Vector3.zero : rb.velocity;
			if (!Run2Maps.Active && asked > .5f && asked != lastPushY) state.velocity.y = asked;
			if (moved.sqrMagnitude > .25f)
			{
				// portal or respawn: stay where the game put us
				lastPlaced = player.position;
				canSmooth = false;
				fpc.m_MoveDir = state.velocity;
				lastPushY = state.velocity.y;
				continue;
			}
			Vector3 to = rb.position - Vector3.up * BodyUp + moved;
			if (cc != null && cc.enabled) cc.Move(to - player.position); // keeps the game's isGrounded and velocity up to date
			if (pad != 0)
			{
				to.y += .05f;
				state.velocity.y = .2f;
				state.lift = pad * .1f;
			}
			player.position = lastPlaced = to;
			Vector3 exit;
			Quaternion look;
			if (Run2Maps.Active && Run2Maps.InPortal(to + Vector3.up * BodyUp, out exit, out look))
			{
				float ahead = state.velocity.x * state.facing.x + state.velocity.z * state.facing.y;
				Vector3 way = look * Vector3.forward;
				player.SetPositionAndRotation(exit - Vector3.up * BodyUp, look);
				fpc.m_MouseLook.SetLook(look, Quaternion.identity);
				state.velocity = new Vector3(way.x * ahead, state.velocity.y, way.z * ahead);
				state.facing = Vector2.zero;
				turned = 0f;
				to = lastPlaced = player.position;
				canSmooth = false;
			}
			fpc.m_MoveDir = state.velocity;
			lastPushY = state.velocity.y;
			if (!canSmooth) viewFrom = to;
			canSmooth = true;
		}
	}

	void FixedUpdate()
	{
		// the game turned its controller off (menu, finish, death): hold still
		if (running && Time.fixedTime - stepTime > .03f && !rb.isKinematic) rb.isKinematic = true;
	}

	void LateUpdate()
	{
		// draw the view between the last two 50 Hz steps, so it is smooth at any frame rate
		if (!running || camOffset == null || player == null) return;
		Vector3 behind = Vector3.zero;
		if (canSmooth) behind = (viewFrom - player.position) * (1f - Mathf.Clamp01((Time.time - stepTime) / Time.fixedDeltaTime));
		camOffset.localPosition = camBase + Vector3.up * EyeDrop + player.InverseTransformVector(behind);
	}

	void OnDestroy()
	{
		if (current == this) current = null;
	}
}
