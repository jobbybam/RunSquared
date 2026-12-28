using UnityEngine;

public static class Run2Swap
{
	public static bool Dirty { get; private set; }

	static float throwUp;
	static Run2Carry ride;
	static Vector3 rideAt;

	public static bool Bhop(Vector3 at)
	{
		if (Run2Fight.On) return true;
		if (Run2Race.On) return Run2Maps.Active;
		return Run2Maps.Active ? !Run2Look.ProOnBhop : Run2Look.BhopOnPro;
	}

	public static void RunReset()
	{
		Dirty = false;
		throwUp = 0f;
		ride = null;
	}

	public static void Mark(FirstPersonController f, bool bhop)
	{
		if (!Dirty && bhop != Run2Maps.Active && !Run2Fight.On && f.input != null && new Vector2(f.input.direction.x, f.input.direction.z).sqrMagnitude + (f.input.jump ? 1f : 0f) > .01f) Dirty = true;
	}

	public static bool Step(FirstPersonController f)
	{
		if (!Run2Maps.Active) return false;
		if (Run2Maps.StepStart(f.transform.position))
		{
			throwUp = 0f;
			ride = null;
			f.ResetSpeed();
			return true;
		}
		if (ride != null && f.m_CharacterController.isGrounded) f.m_CharacterController.Move(ride.Moved(rideAt));
		ride = null;
		if (throwUp > 0f) f.Jump(throwUp);
		throwUp = 0f;
		return false;
	}

	public static void After(FirstPersonController f)
	{
		Vector3 exit;
		Quaternion look;
		if (!Run2Maps.Active || !Run2Maps.InPortal(f.transform.position, out exit, out look)) return;
		f.transform.SetPositionAndRotation(exit, look);
		f.m_MouseLook.SetLook(look, Quaternion.identity);
		if (Run2Maps.Stopped()) f.ResetSpeed();
	}

	const float Heavier = 1.107f;

	public static void Hit(FirstPersonController f, ControllerColliderHit hit)
	{
		if (!Run2Maps.Active || BhopMotor.Active) return;
		if (hit.normal.y > .5f) { ride = hit.collider.GetComponentInParent<Run2Carry>(); rideAt = hit.point; }
		var zone = hit.collider.GetComponent<Run2Zone>();
		if (zone == null) return;
		if (zone.kind == 'Z' || zone.kind == 'F') { Run2Maps.Touch(zone.kind); return; }
		if (zone.kind == 'B') { Run2Mover.Press(zone.value); return; }
		if (zone.kind != 'J') return;
		float push = zone.value * .1f;
		if (!f.input.jump && push < BhopMotor.Profiles[Run2Maps.Profile].jump) return;
		push = (.2f + push * (hit.normal.y > .9f ? 2f : 1f)) * Heavier;
		if (push > 9f) throwUp = Mathf.Max(throwUp, push);
	}
}
