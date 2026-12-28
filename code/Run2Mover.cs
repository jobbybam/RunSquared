using System;
using System.Collections.Generic;
using UnityEngine;

// The moving platforms and hazards of a Bhop Pro map, from its own animations, kept as 50 pictures a second.
// Everybody sees them at the same point: they follow the clock, not when the map was opened.
[DefaultExecutionOrder(-200)] // before the player's step
public class Run2Mover : MonoBehaviour
{
	public class Clip
	{
		public float length;
		public int columns, frames;
		public int[] tracks; // part, what (1 place, 2 turn, 3 size, 4 angles, 5 on or off), first column
		public double[] data;
	}

	public Transform[] parts;
	public readonly List<Clip> clips = new List<Clip>();
	double start;

	void Awake()
	{
		start = (DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds - Time.timeAsDouble;
	}

	void FixedUpdate() { Pose(Time.fixedTimeAsDouble); }

	void Update() { Pose(Time.timeAsDouble - Time.fixedDeltaTime); } // drawn one step late, like your own view

	public void Pose(double now)
	{
		foreach (var c in clips)
		{
			double t = (start + now) % c.length / c.length * (c.frames - 1);
			int a = Mathf.Min((int)t, c.frames - 2);
			float k = (float)(t - a);
			for (int i = 0; i < c.tracks.Length; i += 3)
			{
				var p = parts[c.tracks[i]];
				int x = a * c.columns + c.tracks[i + 2], y = x + c.columns;
				Func<int, float> v = n => Mathf.Lerp((float)c.data[x + n], (float)c.data[y + n], k);
				switch (c.tracks[i + 1])
				{
				case 1: p.localPosition = new Vector3(v(0), v(1), v(2)); break;
				case 2:
					p.localRotation = Quaternion.Slerp(new Quaternion((float)c.data[x], (float)c.data[x + 1], (float)c.data[x + 2], (float)c.data[x + 3]).normalized, new Quaternion((float)c.data[y], (float)c.data[y + 1], (float)c.data[y + 2], (float)c.data[y + 3]).normalized, k);
					break;
				case 3: p.localScale = new Vector3(v(0), v(1), v(2)); break;
				case 4: p.localRotation = Quaternion.Euler(v(0), v(1), v(2)); break;
				case 5: p.gameObject.SetActive(c.data[x] > .5); break;
				}
			}
		}
	}
}

// A moving part that takes the player along.
[DefaultExecutionOrder(-150)] // after the movers, before the player's step
public class Run2Carry : MonoBehaviour
{
	Matrix4x4 last, now;
	bool ready;

	void OnEnable() { ready = false; }

	void FixedUpdate()
	{
		last = ready ? now : transform.localToWorldMatrix;
		now = transform.localToWorldMatrix;
		ready = true;
	}

	// how far a spot on this part went in the last step
	public Vector3 Moved(Vector3 at)
	{
		if (!ready || Mathf.Abs(last.determinant) < 1e-9f) return Vector3.zero;
		return now.MultiplyPoint3x4(last.inverse.MultiplyPoint3x4(at)) - at;
	}
}