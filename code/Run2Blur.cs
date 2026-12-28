using UnityEngine;

// Motion blur for turning the view. The hands and anything very close stay sharp.
public class Run2Blur : MonoBehaviour
{
	const float Shutter = 1f / 90f; // the same amount of blur at any frame rate

	Camera cam;
	Material mat;
	Quaternion last;
	bool fresh;

	void OnEnable()
	{
		cam = GetComponent<Camera>();
		if (mat == null)
		{
			var s = Resources.Load<Shader>("Run2/MotionBlur");
			if (s == null || !s.isSupported) { Debug.LogWarning("[RUN2] motion blur shader missing"); return; }
			mat = new Material(s);
		}
		cam.depthTextureMode |= DepthTextureMode.Depth;
		fresh = true;
	}

	void OnDestroy() { if (mat != null) Destroy(mat); }

	void OnRenderImage(RenderTexture from, RenderTexture to)
	{
		var now = transform.rotation;
		float turned = fresh ? 180f : Quaternion.Angle(last, now), dt = Time.unscaledDeltaTime;
		var step = Quaternion.Inverse(last) * now;
		last = now;
		fresh = false;
		if (mat == null || turned < .001f || turned > 35f || dt <= 0f) { Graphics.Blit(from, to); return; } // a respawn or portal is not a turn
		float tan = Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad / 2f);
		mat.SetMatrix("_Turn", Matrix4x4.Rotate(step));
		mat.SetVector("_View", new Vector4(tan * cam.aspect, tan, Mathf.Min(Shutter / dt, 8f), 0f));
		Graphics.Blit(from, to, mat);
	}
}