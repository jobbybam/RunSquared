using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

public static class Run2Yard
{
	public const float Floor = 9f;
	static readonly Vector3 Shift = new Vector3(-110f, 20.44f, 30f);
	static readonly Bounds Yard = new Bounds(new Vector3(2f, Floor + 3f, 1f), new Vector3(176f, 16f, 132f));

	static NavMeshDataInstance paths;
	static readonly List<Vector3> starts = new List<Vector3>();

	public static List<Vector3> Starts { get { return starts; } }

	public static void Leave()
	{
		if (paths.valid) paths.Remove();
		starts.Clear();
	}

	public static float Build(GameObject spawnCube)
	{
		Leave();
		var from = Resources.Load<GameObject>("Run2/industrial/map");
		var root = new GameObject("Bhop map Industrial").transform;
		var map = Object.Instantiate(from, Shift, from.transform.rotation, root).transform;
		var paints = new Dictionary<Material, Material>();
		var solid = new GameObject("solids").transform;
		solid.SetParent(root, false);
		foreach (var r in map.GetComponentsInChildren<MeshRenderer>())
		{
			var shape = r.GetComponent<MeshFilter>();
			if (shape == null || shape.sharedMesh == null) { r.enabled = false; continue; }
			r.gameObject.layer = Run2Lights.Layer;
			r.sharedMaterials = r.sharedMaterials.Select(m => Paint(m, paints)).ToArray();
			r.lightProbeUsage = LightProbeUsage.Off;
			r.reflectionProbeUsage = ReflectionProbeUsage.Off;
			var size = r.bounds.size;
			if (r.name.StartsWith("Wire") || Mathf.Max(size.x, size.y, size.z) < .4f) continue;
			var part = new GameObject("solid").transform;
			part.SetParent(r.transform, false);
			part.gameObject.AddComponent<MeshCollider>().sharedMesh = shape.sharedMesh;
			part.SetParent(solid, true);
		}
		StaticBatchingUtility.Combine(map.gameObject);

		Block(solid, new Vector3(0f, Floor - 4.6f, 0f), new Vector3(900f, 4f, 900f));
		float west = -206f + Shift.x, east = 201f + Shift.x, south = -173f + Shift.z, north = 129f + Shift.z;
		Block(solid, new Vector3(west, 40f, 0f), new Vector3(1f, 100f, 900f));
		Block(solid, new Vector3(east, 40f, 0f), new Vector3(1f, 100f, 900f));
		Block(solid, new Vector3(0f, 40f, south), new Vector3(900f, 100f, 1f));
		Block(solid, new Vector3(0f, 40f, north), new Vector3(900f, 100f, 1f));

		Run2Lights.Day(root, "Day Sun Mid HighColdCirrus", new Color(.5f, .54f, .6f), new Color(1f, .93f, .82f), .95f, Quaternion.Euler(46f, 38f, 0f));
		Physics.SyncTransforms();
		Paths(solid);
		FindStarts();

		var at = starts.Count > 0 ? starts[Random.Range(0, starts.Count)] : new Vector3(0f, Floor, 0f);
		var start = Object.Instantiate(spawnCube, at + Vector3.up, Quaternion.identity);
		foreach (var c in start.GetComponentsInChildren<Collider>()) c.enabled = false;
		foreach (var r in start.GetComponentsInChildren<Renderer>()) r.enabled = false;
		Physics.SyncTransforms();
		return Floor - 30f;
	}

	static Material Paint(Material m, Dictionary<Material, Material> known)
	{
		if (m == null) return null;
		Material made;
		if (known.TryGetValue(m, out made)) return made;
		bool holes = m.name.StartsWith("Lattice") || m.name == "Atlas";
		return known[m] = new Material(Shader.Find(holes ? "Run2/Fence" : "Legacy Shaders/Diffuse")) { name = m.name, color = m.color, mainTexture = m.mainTexture };
	}

	static void Block(Transform on, Vector3 at, Vector3 size)
	{
		var go = new GameObject("block");
		go.transform.SetParent(on, false);
		go.transform.position = at;
		go.AddComponent<BoxCollider>().size = size;
	}

	static void Paths(Transform solid)
	{
		var parts = new List<NavMeshBuildSource>();
		NavMeshBuilder.CollectSources(solid, 1, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), parts);
		var how = NavMesh.GetSettingsByID(0);
		how.agentRadius = .85f;
		how.agentHeight = 1.9f;
		how.agentClimb = .45f;
		how.agentSlope = 42f;
		how.overrideVoxelSize = true;
		how.voxelSize = .28f;
		how.minRegionArea = 12f;
		var data = NavMeshBuilder.BuildNavMeshData(how, parts, new Bounds(new Vector3(-2.5f, 0f, -22f) + new Vector3(Shift.x, Floor + 2f, Shift.z), new Vector3(406f, 18f, 300f)), Vector3.zero, Quaternion.identity);
		if (data != null) paths = NavMesh.AddNavMeshData(data);
	}

	static void FindStarts()
	{
		var found = new List<Vector3>();
		for (float x = Yard.min.x + 6f; x < Yard.max.x - 5f; x += 8f)
			for (float z = Yard.min.z + 6f; z < Yard.max.z - 5f; z += 8f)
			{
				NavMeshHit hit;
				RaycastHit roof;
				var at = new Vector3(x, Floor, z);
				if (!NavMesh.SamplePosition(at, out hit, 1.5f, NavMesh.AllAreas) || Mathf.Abs(hit.position.y - Floor) > .4f) continue;
				at = hit.position;
				if (Physics.CheckSphere(at + Vector3.up * 1.7f, 1.3f, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
				if (Physics.Raycast(at + Vector3.up, Vector3.up, out roof, 30f, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
				found.Add(at);
			}
		var way = new NavMeshPath();
		while (found.Count > 0)
		{
			var first = found[0];
			var group = found.Where(p => NavMesh.CalculatePath(first, p, NavMesh.AllAreas, way) && way.status == NavMeshPathStatus.PathComplete).ToList();
			if (group.Count == 0) group.Add(first);
			if (group.Count > starts.Count) { starts.Clear(); starts.AddRange(group); }
			found.RemoveAll(group.Contains);
		}
	}
}
