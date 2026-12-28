using UnityEngine;

// Hand poses and knife inspects of the phone version (rp/nat/data.h).
public static class Run2Poses
{
	public const int Columns = 14; // time, move x y z, turn x y z, spin, out, others, index, thumb, blade, second handle

	public static readonly float[] Rest = { 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 1f, 1f, 1f, 0f, 0f };

	// three for forward-grip knives, then three for the karambit
	public static readonly float[][] Clips =
	{
		new[] { 0f,0f,0f,0f,0f,0f,0f,0f,0f,1f,1f,1f,0f,0f,0.24f,-0.045f,0.038f,0.01f,0f,0f,4f,0f,0f,1f,1f,1f,0f,0f,0.38f,-0.05f,0.045f,0.015f,4f,0f,-4f,0f,0.014f,0.35f,0.55f,0.7f,0f,20f,0.62f,-0.052f,0.048f,0.015f,8f,0f,-14f,0f,0.022f,0.1f,0.45f,0.6f,8f,176f,0.9f,-0.052f,0.046f,0.015f,4f,0f,10f,0f,0.022f,0.1f,0.45f,0.6f,170f,180f,1.04f,-0.05f,0.046f,0.015f,0f,0f,12f,0f,0.022f,0.1f,0.45f,0.6f,180f,180f,1.18f,-0.05f,0.046f,0.015f,0f,0f,10f,0f,0.022f,0.1f,0.45f,0.6f,170f,180f,1.46f,-0.052f,0.048f,0.015f,8f,0f,-12f,0f,0.022f,0.1f,0.45f,0.6f,8f,176f,1.68f,-0.05f,0.044f,0.015f,4f,0f,0f,0f,0.016f,0.4f,0.6f,0.7f,0f,14f,1.8f,-0.045f,0.036f,0.015f,-2f,0f,5f,0f,0.003f,1f,1f,1f,0f,0f,2.25f,0f,0f,0f,0f,0f,0f,0f,0f,1f,1f,1f,0f,0f },
		new[] { 0f,0f,0f,0f,0f,0f,0f,0f,0f,1f,1f,1f,0f,0f,0.22f,-0.045f,0.04f,0.01f,0f,0f,4f,0f,0f,1f,1f,1f,0f,0f,0.34f,-0.05f,0.048f,0.02f,4f,0f,-4f,0f,0.014f,0.35f,0.55f,0.7f,0f,20f,0.56f,-0.055f,0.052f,0.02f,8f,0f,-14f,0f,0.024f,0.05f,0.45f,0.6f,8f,176f,0.8f,-0.055f,0.052f,0.02f,4f,0f,8f,0f,0.024f,0.05f,0.45f,0.4f,172f,180f,0.9f,-0.055f,0.052f,0.02f,4f,0f,8f,-30f,0.024f,0.05f,0.5f,0.1f,180f,180f,1.22f,-0.055f,0.054f,0.02f,6f,0f,6f,-390f,0.026f,0f,0.55f,0f,180f,180f,1.54f,-0.055f,0.052f,0.02f,6f,0f,4f,-700f,0.024f,0.05f,0.5f,0.1f,180f,180f,1.66f,-0.054f,0.05f,0.02f,4f,0f,8f,-720f,0.022f,0.1f,0.45f,0.5f,176f,180f,1.9f,-0.054f,0.05f,0.02f,8f,0f,-12f,-720f,0.022f,0.1f,0.45f,0.6f,8f,176f,2.1f,-0.05f,0.046f,0.02f,4f,0f,0f,-720f,0.016f,0.4f,0.6f,0.7f,0f,14f,2.22f,-0.045f,0.036f,0.015f,-2f,0f,5f,-720f,0.003f,1f,1f,1f,0f,0f,2.7f,0f,0f,0f,0f,0f,0f,-720f,0f,1f,1f,1f,0f,0f },
		new[] { 0f,0f,0f,0f,0f,0f,0f,0f,0f,1f,1f,1f,0f,0f,0.4f,-0.06f,0.05f,-0.01f,-12f,0f,-6f,0f,0f,1f,1f,1f,0f,0f,1f,-0.07f,0.058f,-0.02f,-24f,6f,-12f,0f,0f,1f,1f,1f,0f,0f,1.5f,-0.062f,0.054f,0f,14f,-4f,4f,0f,0f,1f,1f,1f,0f,0f,1.66f,-0.056f,0.05f,0.01f,6f,0f,0f,0f,0.012f,0.4f,0.6f,0.7f,0f,16f,1.9f,-0.055f,0.05f,0.015f,8f,0f,-14f,0f,0.02f,0.1f,0.45f,0.6f,30f,178f,2.16f,-0.054f,0.046f,0.015f,4f,0f,2f,0f,0.014f,0.4f,0.6f,0.7f,0f,12f,2.28f,-0.046f,0.036f,0.015f,-2f,0f,5f,0f,0.003f,1f,1f,1f,0f,0f,2.72f,0f,0f,0f,0f,0f,0f,0f,0f,1f,1f,1f,0f,0f },
		new[] { 0f,0f,0f,0f,0f,0f,0f,0f,0f,1f,1f,1f,0f,0f,0.35f,-0.05f,0.045f,0.01f,6f,0f,4f,0f,0f,1f,1f,1f,0f,0f,0.9f,-0.07f,0.062f,0f,10f,-4f,8f,0f,0f,1f,1f,1f,0f,0f,1.35f,-0.065f,0.058f,0.01f,-14f,6f,2f,0f,0f,1f,1f,1f,0f,0f,1.95f,-0.055f,0.055f,0.02f,-34f,8f,-4f,0f,0f,1f,1f,1f,0f,0f,2.25f,-0.03f,0.03f,0.02f,-8f,3f,0f,0f,0f,1f,1f,1f,0f,0f,2.65f,0f,0f,0f,0f,0f,0f,0f,0f,1f,1f,1f,0f,0f },
		new[] { 0f,0f,0f,0f,0f,0f,0f,0f,0f,1f,1f,1f,0f,0f,0.26f,-0.04f,0.03f,0.03f,8f,0f,6f,0f,0f,1f,1f,1f,0f,0f,0.4f,-0.048f,0.042f,0.04f,10f,0f,8f,20f,0.01f,0.35f,0.9f,0.2f,0f,0f,0.6f,-0.05f,0.048f,0.04f,10f,0f,8f,-70f,0.018f,0.05f,0.85f,0f,0f,0f,1.15f,-0.05f,0.048f,0.04f,10f,0f,8f,-470f,0.018f,0.05f,0.85f,0f,0f,0f,1.62f,-0.048f,0.044f,0.04f,8f,0f,6f,-800f,0.018f,0.06f,0.85f,0f,0f,0f,1.92f,-0.045f,0.038f,0.04f,6f,0f,4f,-1040f,0.014f,0.25f,0.9f,0.05f,0f,0f,2.06f,-0.04f,0.026f,0.04f,-4f,2f,-4f,-1087f,0.004f,0.95f,1f,0.8f,0f,0f,2.2f,-0.036f,0.024f,0.035f,2f,0f,0f,-1077f,0f,1f,1f,1f,0f,0f,2.36f,-0.03f,0.02f,0.02f,1f,0f,0f,-1080f,0f,1f,1f,1f,0f,0f,2.75f,0f,0f,0f,0f,0f,0f,-1080f,0f,1f,1f,1f,0f,0f },
		new[] { 0f,0f,0f,0f,0f,0f,0f,0f,0f,1f,1f,1f,0f,0f,0.4f,-0.07f,0.055f,-0.025f,-8f,0f,4f,0f,0f,1f,1f,1f,0f,0f,1.05f,-0.08f,0.065f,-0.045f,-16f,-8f,2f,0f,0f,1f,1f,1f,0f,0f,1.45f,-0.072f,0.06f,-0.01f,-4f,-4f,2f,0f,0f,1f,1f,1f,0f,0f,1.62f,-0.062f,0.052f,0.02f,0f,0f,0f,18f,0.01f,0.3f,0.9f,0.1f,0f,0f,2.02f,-0.058f,0.048f,0.03f,6f,0f,6f,-330f,0.016f,0.08f,0.85f,0f,0f,0f,2.18f,-0.05f,0.034f,0.035f,-2f,0f,-2f,-367f,0.003f,1f,1f,0.9f,0f,0f,2.38f,-0.03f,0.022f,0.02f,0f,0f,0f,-360f,0f,1f,1f,1f,0f,0f,2.78f,0f,0f,0f,0f,0f,0f,-360f,0f,1f,1f,1f,0f,0f }
	};

	// fingers around the handle, and open: index, middle, ring, little, thumb, three bones each
	public static readonly Quaternion[] Closed =
	{
		new Quaternion(0.03229279f,-0.06927953f,-0.6632722f,0.7444646f),
		new Quaternion(-9.689688e-07f,-3.367876e-05f,-0.6529302f,0.7574181f),
		new Quaternion(-9.125354e-07f,-3.364646e-05f,-0.6529302f,0.7574181f),
		new Quaternion(0.01618025f,-0.03473261f,-0.664731f,0.7460995f),
		new Quaternion(-2.755006e-06f,-3.308212e-05f,-0.6529302f,0.7574181f),
		new Quaternion(-2.688845e-06f,-3.307745e-05f,-0.6529301f,0.7574181f),
		new Quaternion(-0.016176f,0.0346622f,-0.6647348f,0.7460995f),
		new Quaternion(-2.350077e-06f,-3.324937e-05f,-0.6529302f,0.7574181f),
		new Quaternion(-2.289266e-06f,-3.323497e-05f,-0.6529302f,0.7574181f),
		new Quaternion(-0.03228639f,0.06920853f,-0.66328f,0.7444646f),
		new Quaternion(-5.158041e-06f,-3.234273e-05f,-0.6529302f,0.7574181f),
		new Quaternion(-5.195015e-06f,-3.229719e-05f,-0.6529302f,0.7574181f),
		new Quaternion(0.03447666f,-0.01054912f,-0.05254393f,0.9979675f),
		new Quaternion(0.1096572f,0.4164341f,0.03707085f,0.901767f),
		new Quaternion(0.1096455f,0.4164234f,0.03707451f,0.9017732f)
	};

	public static readonly Quaternion[] Opened =
	{
		new Quaternion(-0.03648325f,-0.1581427f,-0.1369821f,0.9771877f),
		new Quaternion(2.508674e-07f,-9.494685e-06f,-0.1803113f,0.9836096f),
		new Quaternion(3.241524e-07f,-9.462683e-06f,-0.1803113f,0.9836096f),
		new Quaternion(-0.007696105f,-0.04408567f,-0.1381871f,0.9893945f),
		new Quaternion(9.647378e-07f,-9.720641e-06f,-0.1803113f,0.9836096f),
		new Quaternion(1.040709e-06f,-9.684728e-06f,-0.1803112f,0.9836096f),
		new Quaternion(0.003014608f,0.02847089f,-0.1381844f,0.9899926f),
		new Quaternion(7.802152e-07f,-9.684855e-06f,-0.1803112f,0.9836096f),
		new Quaternion(8.691341e-07f,-9.646264e-06f,-0.1803113f,0.9836096f),
		new Quaternion(-0.01326689f,-0.007696267f,-0.1369897f,0.9904537f),
		new Quaternion(1.806589e-06f,-9.978636e-06f,-0.1803113f,0.9836096f),
		new Quaternion(1.738677e-06f,-9.989141e-06f,-0.1803113f,0.9836096f),
		new Quaternion(-0.02429463f,-0.1665375f,-0.1369253f,0.9761795f),
		new Quaternion(-0.03875743f,0.115045f,-0.01312282f,0.9925172f),
		new Quaternion(-0.03876838f,0.1150321f,-0.01311774f,0.9925183f)
	};

	// index 0 forward grip, 1 karambit
	public static readonly Vector3[] HandAt = { new Vector3(.225f, -.185f, .285f), new Vector3(.215f, -.125f, .3f) };
	public static readonly Vector3[] KnifeAt = { new Vector3(.1065f, -.0235f, .004f), new Vector3(.1071437f, -.0235f, -.01809773f) };
	public static readonly Vector3[] Ring = { new Vector3(0f, .0072f, .02f), new Vector3(0f, -.0055f, -.049f) };

	public static readonly Quaternion[] HandTurn =
	{
		new Quaternion(-0.3624742f,-0.7942059f,-0.4125367f,0.260121f),
		new Quaternion(0.4362453f,0.5269652f,0.7290754f,-0.02113756f)
	};

	public static readonly Quaternion[] KnifeTurn =
	{
		new Quaternion(0.01061006f,0.02477397f,0.7066727f,0.7070272f),
		new Quaternion(0.7060334f,-0.7060334f,-0.03894735f,0.03894735f)
	};

	public static readonly Vector3 LeftAt = new Vector3(-.245f, -.185f, .31f);
	public static readonly Quaternion LeftTurn = new Quaternion(-0.4301625f,0.7270562f,0.481993f,0.2324484f);
}
