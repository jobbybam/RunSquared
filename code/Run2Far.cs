using UnityEngine;

public class Run2Far : MonoBehaviour
{
	public const string Name = "GoFar";
	const float Size = 6000f, Step = 1000f;

	Transform player;

	public static bool Is(string map) { return map == Name; }

	public static bool On { get { return Run2Maps.Current == Name; } }

	public static float Build(GameObject spawnCube)
	{
		var root = new GameObject("Bhop map Go Far").transform;
		var floor = new GameObject("floor");
		floor.transform.SetParent(root, false);
		floor.transform.position = new Vector3(0f, 9f, 0f);
		var solid = floor.AddComponent<BoxCollider>();
		solid.center = new Vector3(0f, -50f, 0f);
		solid.size = new Vector3(Size, 100f, Size);
		floor.AddComponent<Run2Far>();

		var look = GameObject.CreatePrimitive(PrimitiveType.Quad);
		DestroyImmediate(look.GetComponent<Collider>());
		look.name = "white";
		look.layer = Run2Lights.Layer;
		look.transform.SetParent(floor.transform, false);
		look.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
		look.transform.localScale = new Vector3(Size, Size, 1f);
		look.GetComponent<MeshRenderer>().sharedMaterial = new Material(Shader.Find("Run2/Flat")) { color = Color.white, mainTexture = Texture2D.whiteTexture };

		Run2Lights.Day(root, "Day Sun Mid HighColdCirrus", new Color(.7f, .7f, .72f), Color.white, .8f, Quaternion.Euler(50f, 30f, 0f));
		var start = Instantiate(spawnCube, new Vector3(0f, 9.7f, 0f), Quaternion.identity);
		foreach (var c in start.GetComponentsInChildren<Collider>()) c.enabled = false;
		foreach (var r in start.GetComponentsInChildren<Renderer>()) r.enabled = false;
		Physics.SyncTransforms();
		return -60f;
	}

	void FixedUpdate()
	{
		if (player == null)
		{
			var f = FindObjectOfType<FirstPersonController>(true);
			if (f == null) return;
			player = f.transform;
		}
		Vector3 p = player.position, at = transform.position;
		if (Mathf.Abs(p.x - at.x) < Step && Mathf.Abs(p.z - at.z) < Step) return;
		transform.position = new Vector3(Mathf.Round(p.x / Step) * Step, at.y, Mathf.Round(p.z / Step) * Step);
		Physics.SyncTransforms();
	}
}
