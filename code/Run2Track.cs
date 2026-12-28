using System.Collections.Generic;
using UnityEngine;

public class Run2Track
{
	struct Spot { public float t; public Vector3 at; public Quaternion turn; public bool cut; }

	readonly List<Spot> spots = new List<Spot>();
	float beat = .1f, wobble = .02f, late = .15f;

	public float Late { get { return late; } }

	public void Push(Vector3 at, Quaternion turn, float now)
	{
		float t = now;
		bool cut = false;
		if (spots.Count > 0)
		{
			var a = spots[spots.Count - 1];
			float gap = now - a.t;
			if (gap > beat * 3f && gap > .25f)
			{
				spots.Add(new Spot { t = Mathf.Max(a.t + .001f, now - beat), at = a.at, turn = a.turn });
				a = spots[spots.Count - 1];
			}
			else
			{
				float early = Mathf.Abs(gap - beat);
				beat = Mathf.Clamp(Mathf.Lerp(beat, gap, .08f), .02f, .25f);
				wobble = Mathf.Lerp(wobble, early, .1f);
				t = Mathf.Max(a.t + .004f, Mathf.Lerp(a.t + beat, now, .15f + Mathf.Clamp01((early - beat) / beat)));
			}
			cut = (at - a.at).magnitude > Mathf.Max(6f, 90f * (t - a.t));
		}
		spots.Add(new Spot { t = t, at = at, turn = turn, cut = cut });
		if (spots.Count > 40) spots.RemoveRange(0, 20);
	}

	public void At(float now, float dt, out Vector3 at, out Quaternion turn)
	{
		late = Mathf.MoveTowards(late, Mathf.Clamp(beat + wobble * 2.5f + .02f, .05f, .35f), dt * .1f);
		float t = now - late;
		int i = spots.Count - 1;
		while (i > 0 && spots[i].t > t) i--;
		var a = spots[i];
		if (i == spots.Count - 1)
		{
			at = a.at;
			turn = a.turn;
			if (i > 0 && !a.cut && a.t > spots[i - 1].t) at += (a.at - spots[i - 1].at) / (a.t - spots[i - 1].t) * Mathf.Max(0f, Mathf.Min(t - a.t, beat - (t - a.t - beat) * .5f));
			return;
		}
		var b = spots[i + 1];
		if (b.cut) { at = a.at; turn = a.turn; return; }
		float f = Mathf.Clamp01((t - a.t) / (b.t - a.t));
		Vector3 whole = b.at - a.at, d0 = whole, d1 = whole;
		if (i > 0 && !a.cut) d0 = (b.at - spots[i - 1].at) * ((b.t - a.t) / (b.t - spots[i - 1].t));
		if (i + 2 < spots.Count && !spots[i + 2].cut) d1 = (spots[i + 2].at - a.at) * ((b.t - a.t) / (spots[i + 2].t - a.t));
		float f2 = f * f, f3 = f2 * f;
		at = (2f * f3 - 3f * f2 + 1f) * a.at + (f3 - 2f * f2 + f) * d0 + (3f * f2 - 2f * f3) * b.at + (f3 - f2) * d1;
		turn = Quaternion.Slerp(a.turn, b.turn, f);
	}
}
