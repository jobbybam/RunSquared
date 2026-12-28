using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class Run2Bot : MonoBehaviour
{
	public static readonly List<Run2Bot> All = new List<Run2Bot>();

	static readonly float[] Top = { 9f, 11f, 13f }, React = { .8f, .5f, .3f }, Chance = { .14f, .24f, .36f };

	public int id;
	public bool alive;

	Rigidbody rb;
	BhopMotor.State state;
	Transform body;
	Animator moves;
	Run2Aim aim;
	readonly NavMeshPath path = new NavMeshPath();
	Vector3[] corners = new Vector3[0];
	Vector3 goal, before, now, markAt, facing = Vector3.forward, look = Vector3.forward;
	int corner, target, burst, stuck;
	float think, choose, mark, seenFor, sight, fireAt, seed, air;
	bool hunting, sees;

	public Vector3 Position { get { return now; } }
	public float Yaw { get { return Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg; } }
	public Vector3 Muzzle { get { return aim != null ? aim.Muzzle : now + Vector3.up * .6f; } }

	public static Run2Bot Make(int id)
	{
		var go = new GameObject("Run2 bot " + id);
		var b = go.AddComponent<Run2Bot>();
		b.id = id;
		b.seed = id * 1.7f;
		b.rb = BhopMotor.MakeBody(go);
		b.rb.isKinematic = true;
		var me = FindObjectOfType<FirstPersonController>(true);
		if (me != null) foreach (var mine in go.GetComponents<Collider>()) foreach (var theirs in me.GetComponentsInChildren<Collider>(true)) Physics.IgnoreCollision(mine, theirs, true);
		b.body = new GameObject("Run2 bot body " + id).transform;
		var y = Run2Fight.Dummy(b.body);
		if (y != null)
		{
			b.moves = y.GetComponent<Animator>();
			Run2Held.Give(y, Run2Fight.GunId);
			b.aim = Run2Aim.On(y);
		}
		b.body.gameObject.SetActive(false);
		All.Add(b);
		return b;
	}

	void OnDestroy()
	{
		All.Remove(this);
		if (body != null) Destroy(body.gameObject);
	}

	public void Place(Vector3 ground)
	{
		alive = true;
		state = default(BhopMotor.State);
		before = now = ground + Vector3.up * .85f;
		rb.isKinematic = false;
		rb.position = transform.position = now + Vector3.up * .06f;
		rb.velocity = Vector3.zero;
		facing = Quaternion.Euler(0f, Random.value * 360f, 0f) * Vector3.forward;
		corners = new Vector3[0];
		think = choose = 0f;
		mark = Time.time + 1.2f;
		markAt = now;
		stuck = 0;
		seenFor = 0f;
		sees = false;
		body.gameObject.SetActive(true);
	}

	public void Down()
	{
		alive = false;
		rb.isKinematic = true;
		body.gameObject.SetActive(false);
	}

	static float Flat(Vector3 a, Vector3 b) { a.y = b.y = 0f; return Vector3.Distance(a, b); }

	void FixedUpdate()
	{
		if (!alive) return;
		before = now;
		Vector3 centre = rb.position;
		now = centre - Vector3.up * .06f;
		state.velocity = rb.velocity;
		if (now.y < Run2Yard.Floor - 20f) { Run2Fight.Lost(this); return; }
		Think();

		while (corner < corners.Length && Flat(corners[corner], now) < 1.7f) corner++;
		Vector3 to = corner < corners.Length ? corners[corner] - now : goal - now;
		to.y = 0f;
		float far = to.magnitude, speed = new Vector2(state.velocity.x, state.velocity.z).magnitude;
		if (far < .3f) to = facing;
		if (far > 7f) to = Quaternion.Euler(0f, Mathf.Sin(Time.time * 2.6f + seed) * 13f, 0f) * to;
		float turn = Vector3.Angle(facing, to);
		facing = Vector3.RotateTowards(facing, to.normalized, 520f * Mathf.Deg2Rad * Time.fixedDeltaTime, 0f);
		facing.y = 0f;
		facing.Normalize();

		RaycastHit floor;
		bool grounded = Physics.Raycast(centre, Vector3.down, out floor, .805f, ~(1 << 2), QueryTriggerInteraction.Ignore);
		air = grounded ? 0f : air + Time.fixedDeltaTime;
		Vector3 shift;
		rb.velocity = BhopMotor.Compute(BhopMotor.Profiles[0], ref state, facing, 0f, turn > 75f && speed > 5f ? 0f : 1f, speed < Top[Run2Fight.Skill] ? .12f : 0f, true, grounded, Time.fixedDeltaTime, out shift);
	}

	void Think()
	{
		float t = Time.time;
		if (t >= mark)
		{
			mark = t + 1.2f;
			stuck = Flat(now, markAt) < 1.2f ? stuck + 1 : 0;
			markAt = now;
			if (stuck > 0) choose = think = 0f;
			if (stuck > 3) { Run2Fight.Lost(this); return; }
		}
		if (t >= choose || Flat(goal, now) < 2f)
		{
			choose = t + Random.Range(5f, 9f);
			hunting = stuck == 0 && Random.value < .7f;
			var all = Run2Yard.Starts;
			if (all.Count > 0) goal = all[Random.Range(0, all.Count)];
			target = Run2Fight.NearestHuman(now);
			think = 0f;
		}
		if (t < think) return;
		think = t + Random.Range(.35f, .55f);
		Vector3 enemy;
		if (hunting && Run2Fight.Where(target, out enemy))
		{
			var side = Quaternion.Euler(0f, 50f * Mathf.Sign(Mathf.Sin(seed * 9f + Mathf.Floor(t / 3f))), 0f) * (now - enemy);
			side.y = 0f;
			goal = sees && side.magnitude < 26f ? enemy + side.normalized * 10f : enemy;
		}
		NavMeshHit a, b;
		if (!NavMesh.SamplePosition(now - Vector3.up * .74f, out a, 4f, NavMesh.AllAreas) || !NavMesh.SamplePosition(goal, out b, 6f, NavMesh.AllAreas)) return;
		if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path)) return;
		corners = path.corners;
		corner = Mathf.Min(1, corners.Length);
	}

	void Update()
	{
		if (!alive) return;
		Vector3 at = Vector3.Lerp(before, now, (Time.time - Time.fixedTime) / Time.fixedDeltaTime), eye = at + Vector3.up * .66f, enemy = Vector3.zero;
		if (Time.time >= sight)
		{
			sight = Time.time + .12f;
			int near = Run2Fight.NearestHuman(now);
			if (near != target) { target = near; seenFor = 0f; }
			sees = Run2Fight.Where(target, out enemy) && Flat(enemy, now) < 75f && Run2Fight.Clear(eye, enemy + Vector3.up * .5f);
		}
		else if (sees && !Run2Fight.Where(target, out enemy)) sees = false;
		seenFor = sees ? seenFor + Time.deltaTime : 0f;
		Vector3 want = sees ? enemy + Vector3.up * .35f - eye : facing;
		var flat = new Vector3(want.x, 0f, want.z);
		if (flat.sqrMagnitude > .01f) look = Vector3.RotateTowards(look, flat.normalized, 9f * Time.deltaTime, 0f);
		if (sees && aim != null) aim.At(want, .3f);
		body.SetPositionAndRotation(at - Vector3.up * .74f, Quaternion.LookRotation(look));
		if (moves != null)
		{
			float speed = new Vector2(state.velocity.x, state.velocity.z).magnitude;
			moves.SetBool("isRunning", speed > .4f && air < .06f);
			moves.SetBool("isJumping", air >= .06f);
			moves.SetBool("isIdle", speed <= .4f && air < .06f);
			moves.SetFloat("speed", speed * .125f);
		}
		if (seenFor < React[Run2Fight.Skill] || Time.time < fireAt || Vector3.Angle(look, flat) > 14f) return;
		if (burst <= 0) burst = Random.Range(3, 7);
		burst--;
		fireAt = Time.time + (burst > 0 ? .1f : Random.Range(.35f, .9f));
		float d = want.magnitude, luck = Chance[Run2Fight.Skill] * Mathf.Clamp01(1.25f - d / 70f) * (1f - .5f * Mathf.Clamp01(Run2Fight.SpeedOf(target) / 22f));
		bool hit = Random.value < luck;
		var miss = Quaternion.Euler(Random.Range(-3f, 3f), Random.Range(-3.5f, 3.5f), 0f);
		Run2Fight.BotShot(this, eye, hit ? want.normalized : (Quaternion.LookRotation(want) * miss) * Vector3.forward, hit ? target : 0);
	}
}
