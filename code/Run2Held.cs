using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public static class Run2Held
{
	class Piece { public Mesh mesh; public Material[] mats; public Matrix4x4 at; public Matrix4x4 left; public bool gun; }

	static readonly Dictionary<int, List<Piece>> known = new Dictionary<int, List<Piece>>();

	static Matrix4x4 Hand(Vector3 wrist, Vector3 index, Vector3 middle, Vector3 pinky)
	{
		Vector3 ahead = middle - wrist;
		return Matrix4x4.TRS(wrist, Quaternion.LookRotation(ahead, Vector3.Cross(ahead, pinky - index)), Vector3.one * ahead.magnitude);
	}

	static Matrix4x4 Hand(Transform root, string name)
	{
		var all = root.GetComponentsInChildren<Transform>(true);
		System.Func<string, Vector3> P = n => all.First(t => t.name == name + n).position;
		return Hand(P(""), P("Index1"), P("Middle1"), P("Pinky1"));
	}

	static List<Piece> Learn(int id)
	{
		List<Piece> parts;
		if (known.TryGetValue(id, out parts)) return parts;
		known[id] = parts = new List<Piece>();
		var item = Run2Knives.Get(id);
		if (item == null) return parts;
		var table = new GameObject("Run2 table");
		try
		{
			if (item.kind == Run2Knives.Gun)
			{
				var gun = Run2Gun.Make(table.transform);
				if (gun == null) return parts;
				gun.Rest();
				var solid = new Mesh();
				gun.Skin.BakeMesh(solid, true);
				solid.RecalculateBounds();
				var where = Hand(gun.Bone("hand"), gun.Bone("f_index.01"), gun.Bone("f_middle.01"), gun.Bone("f_pinky.01"));
				parts.Add(new Piece { mesh = solid, mats = gun.Skin.sharedMaterials, at = where.inverse * gun.Skin.transform.localToWorldMatrix, gun = true, left = where.inverse * Hand(gun.Bone("hand", ".L"), gun.Bone("f_index.01", ".L"), gun.Bone("f_middle.01", ".L"), gun.Bone("f_pinky.01", ".L")) });
				return parts;
			}
			var arms = Run2Arms.Make(table.transform);
			if (arms == null) return parts;
			arms.Hold(id);
			arms.Step(.02f, Vector3.zero, Quaternion.identity);
			var hand = Hand(arms.root, "fpArms_RightHand").inverse;
			foreach (var r in table.GetComponentsInChildren<MeshRenderer>())
			{
				var shape = r.GetComponent<MeshFilter>();
				if (r.enabled && shape != null && shape.sharedMesh != null) parts.Add(new Piece { mesh = shape.sharedMesh, mats = r.sharedMaterials, at = hand * r.localToWorldMatrix });
			}
		}
		catch (System.Exception e) { Debug.LogWarning("[RUN2] nothing to hold: " + e.Message); }
		finally { table.SetActive(false); Object.Destroy(table); }
		return parts;
	}

	public static GameObject Display(int id, int layer)
	{
		var parts = Learn(id);
		if (parts.Count == 0) return null;
		var go = new GameObject("shown " + id) { layer = layer };
		var inside = new GameObject("inside").transform;
		inside.SetParent(go.transform, false);
		var all = new Bounds();
		bool first = true;
		foreach (var p in parts)
		{
			var part = new GameObject("part") { layer = layer };
			part.transform.SetParent(inside, false);
			part.transform.localPosition = p.at.GetColumn(3);
			part.transform.localRotation = p.at.rotation;
			part.transform.localScale = p.at.lossyScale;
			part.AddComponent<MeshFilter>().sharedMesh = p.mesh;
			var r = part.AddComponent<MeshRenderer>();
			r.sharedMaterials = p.mats;
			if (first) all = r.bounds; else all.Encapsulate(r.bounds);
			first = false;
		}
		var size = all.size;
		float most = Mathf.Max(size.x, size.y, size.z);
		if (most < 1e-4f) { Object.Destroy(go); return null; }
		float k = .62f / most;
		var tip = size.x >= size.y && size.x >= size.z ? Vector3.right : size.y >= size.z ? Vector3.up : Vector3.forward;
		var lie = Quaternion.FromToRotation(tip, new Vector3(.8f, .6f, 0f));
		inside.localScale = Vector3.one * k;
		inside.localRotation = lie;
		inside.localPosition = lie * -all.center * k;
		return go;
	}

	static Quaternion Learned(Piece p) { return Quaternion.Inverse(p.at.rotation); }

	public static GameObject Give(Transform body, int id)
	{
		var parts = Learn(id);
		var wrist = body.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "mixamorig:RightHand");
		if (parts.Count == 0 || wrist == null) return null;
		var go = new GameObject("held " + id) { layer = body.gameObject.layer };
		go.transform.SetParent(wrist, false);
		var hand = Hand(body, "mixamorig:RightHand");
		foreach (var p in parts)
		{
			var m = hand * p.at;
			var part = new GameObject("part") { layer = go.layer };
			part.transform.SetPositionAndRotation(m.GetColumn(3), m.rotation);
			part.transform.localScale = m.lossyScale;
			part.transform.SetParent(go.transform, true);
			part.AddComponent<MeshFilter>().sharedMesh = p.mesh;
			part.AddComponent<MeshRenderer>().sharedMaterials = p.mats;
			if (!p.gun) continue;
			var lie = hand.rotation * Quaternion.Inverse(Learned(p));
			var barrel = go.AddComponent<Run2Barrel>();
			barrel.turn = Quaternion.Inverse(wrist.rotation) * lie;
			var other = hand * p.left;
			barrel.left = Quaternion.Inverse(lie) * ((Vector3)other.GetColumn(3) - wrist.position);
			barrel.leftHand = Quaternion.Inverse(lie) * other.rotation;
		}
		var item = Run2Knives.Get(id);
		if (item.kind != 3) go.AddComponent<Run2Grip>().Close(wrist);
		return go;
	}
}

[DefaultExecutionOrder(120)]
public class Run2Grip : MonoBehaviour
{
	static readonly float[] Bend = { 48f, 72f, 40f };

	Transform[] fingers;
	Quaternion[] open, closed;

	public void Close(Transform wrist)
	{
		var all = wrist.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("mixamorig:RightHand")).ToDictionary(t => t.name.Replace("mixamorig:RightHand", ""), t => t);
		var list = new List<Transform>();
		var axis = (all["Pinky1"].position - all["Index1"].position).normalized;
		foreach (var f in new[] { "Index", "Middle", "Ring", "Pinky" }) for (int i = 1; i <= 3; i++) if (all.ContainsKey(f + i)) list.Add(all[f + i]);
		fingers = list.ToArray();
		open = fingers.Select(t => t.localRotation).ToArray();
		foreach (var t in fingers) t.rotation = Quaternion.AngleAxis(Bend[t.name[t.name.Length - 1] - '1'], axis) * t.rotation;
		closed = fingers.Select(t => t.localRotation).ToArray();
	}

	void LateUpdate() { for (int i = 0; i < fingers.Length; i++) fingers[i].localRotation = closed[i]; }

	void OnDestroy() { if (fingers != null) for (int i = 0; i < fingers.Length; i++) if (fingers[i] != null) fingers[i].localRotation = open[i]; }
}
