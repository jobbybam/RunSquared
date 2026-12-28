using System;
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-200)]
public class Run2Mover : MonoBehaviour
{
	public class Clip
	{
		public float length;
		public int columns, frames;
		public int[] tracks;
		public double[] data;
	}

	public Transform[] parts;
	public readonly List<Clip> clips = new List<Clip>();
	double start;

	public static readonly List<Run2Mover> Traps = new List<Run2Mover>();
	static readonly Dictionary<int, float> pressed = new Dictionary<int, float>();
	const float Rest = 10f;

	public int trap = -1;
	public readonly List<GameObject> glow = new List<GameObject>();
	double played = -1;

	public static void Press(int n)
	{
		float last;
		if (pressed.TryGetValue(n, out last) && Time.unscaledTime - last < Rest && Time.unscaledTime >= last) return;
		pressed[n] = Time.unscaledTime;
		Play(n);
		Run2Online.SendTrap(n);
	}

	public static void Play(int n)
	{
		foreach (var t in Traps)
		{
			if (t == null || t.trap != n || t.played >= 0 && Time.timeAsDouble - t.played < 3) continue;
			t.played = Time.timeAsDouble;
			foreach (var g in t.glow) g.SetActive(true);
		}
	}

	void Awake()
	{
		start = (DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds - Time.timeAsDouble;
	}

	void FixedUpdate() { Pose(Time.fixedTimeAsDouble); }

	void Update() { Pose(Time.timeAsDouble - Time.fixedDeltaTime); }

	public void Pose(double now)
	{
		if (trap >= 0 && played < 0) return;
		bool over = trap >= 0;
		foreach (var c in clips)
		{
			double t = (start + now) % c.length / c.length * (c.frames - 1);
			if (trap >= 0)
			{
				double since = now - played;
				if (since < c.length) over = false;
				t = Math.Max(0, Math.Min(1, since / c.length)) * (c.frames - 1);
			}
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
		if (!over) return;
		played = -1;
		foreach (var g in glow) g.SetActive(false);
	}
}

[DefaultExecutionOrder(-150)]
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

	public Vector3 Moved(Vector3 at)
	{
		if (!ready || Mathf.Abs(last.determinant) < 1e-9f) return Vector3.zero;
		return now.MultiplyPoint3x4(last.inverse.MultiplyPoint3x4(at)) - at;
	}
}
