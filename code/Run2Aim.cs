using System.Linq;
using UnityEngine;

public class Run2Barrel : MonoBehaviour
{
	public Quaternion turn;
	public Vector3 left;
	public Quaternion leftHand;
}

[DefaultExecutionOrder(107)]
public class Run2Aim : MonoBehaviour
{
	Transform rShoulder, rElbow, rHand, lShoulder, lElbow, lHand, lIndex, lMiddle, lPinky;
	Run2Barrel gun;
	Vector3 wanted, way;
	float until, look;

	public static Run2Aim On(Transform ybot)
	{
		var a = ybot.GetComponent<Run2Aim>();
		return a != null ? a : ybot.gameObject.AddComponent<Run2Aim>();
	}

	public void At(Vector3 direction, float seconds) { wanted = direction.normalized; until = Time.time + seconds; }

	public Vector3 Muzzle { get { return rHand == null ? transform.position + Vector3.up * 1.4f : rHand.position + way * .75f; } }

	void Awake()
	{
		var all = GetComponentsInChildren<Transform>(true);
		System.Func<string, Transform> B = n => all.FirstOrDefault(t => t.name == "mixamorig:" + n);
		rShoulder = B("RightArm"); rElbow = B("RightForeArm"); rHand = B("RightHand");
		lShoulder = B("LeftArm"); lElbow = B("LeftForeArm"); lHand = B("LeftHand");
		lIndex = B("LeftHandIndex1"); lMiddle = B("LeftHandMiddle1"); lPinky = B("LeftHandPinky1");
		way = transform.forward;
		if (rShoulder == null || rElbow == null || rHand == null || lShoulder == null || lElbow == null || lHand == null || lMiddle == null) enabled = false;
	}

	void LateUpdate()
	{
		if (gun == null && Time.time >= look) { look = Time.time + .3f; gun = GetComponentInChildren<Run2Barrel>(); }
		if (gun == null) return;
		way = Vector3.Slerp(way, Time.time < until ? wanted : transform.forward, 1f - Mathf.Exp(-14f * Time.deltaTime)).normalized;
		if (way.sqrMagnitude < .5f) way = transform.forward;
		var lie = Quaternion.LookRotation(way, Vector3.up);
		Vector3 right = lie * Vector3.right, up = lie * Vector3.up;

		Vector3 grip = rShoulder.position + way * .27f - up * .1f - right * .1f;
		Bend(rShoulder, rElbow, rHand, grip, right * .5f - Vector3.up);
		rHand.rotation = lie * Quaternion.Inverse(gun.turn);
		Bend(lShoulder, lElbow, lHand, rHand.position + lie * gun.left, -right * .5f - Vector3.up);
		Vector3 ahead = lMiddle.position - lHand.position;
		var now = Quaternion.LookRotation(ahead, Vector3.Cross(ahead, lPinky.position - lIndex.position));
		lHand.rotation = lie * gun.leftHand * Quaternion.Inverse(now) * lHand.rotation;
	}

	static void Bend(Transform a, Transform b, Transform c, Vector3 to, Vector3 side)
	{
		float upper = Vector3.Distance(a.position, b.position), lower = Vector3.Distance(b.position, c.position);
		Vector3 line = to - a.position;
		float far = Mathf.Clamp(line.magnitude, .05f, (upper + lower) * .995f);
		line.Normalize();
		side = Vector3.ProjectOnPlane(side, line).normalized;
		float along = (upper * upper - lower * lower + far * far) / (2f * far), out1 = Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
		Vector3 elbow = a.position + line * along + side * out1;
		a.rotation = Quaternion.FromToRotation(b.position - a.position, elbow - a.position) * a.rotation;
		b.rotation = Quaternion.FromToRotation(c.position - b.position, a.position + line * far - b.position) * b.rotation;
	}
}
