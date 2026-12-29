using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class Run2Sight : MonoBehaviour
{
	static readonly Vector2 Mid = new Vector2(.5f, .5f), Corner = new Vector2(1f, 0f);

	Transform root;
	GameObject cross, ammo, dot;
	Text rounds;

	void LateUpdate()
	{
		bool here = SceneManager.GetActiveScene().name == "GameScene" && !Run2Fight.On && !Run2Spectate.On && !Run2Board.On && !Run2Race.Busy && !Run2Settings.Open;
		bool sights = Run2View.Aiming && !Run2Settings.Open, aim = here && Run2Look.Crosshair && !sights, gun = here && Run2View.Armed;
		if (root == null)
		{
			if (!aim && !gun && !sights) return;
			Build();
		}
		if (cross.activeSelf != aim) cross.SetActive(aim);
		if (dot.activeSelf != sights) dot.SetActive(sights);
		if (ammo.activeSelf != gun) ammo.SetActive(gun);
		if (gun) rounds.text = Left;
	}

	public static readonly Vector2 Box = new Vector2(170f, 56f);
	public const int Letters = 28;

	public static string Left { get { return Run2View.Reloading ? "<size=20>RELOADING</size>" : Run2View.Rounds + " <size=17>/ " + Run2Gun.Magazine + "</size>"; } }

	void Build()
	{
		root = Run2Menu.NewCanvas("Run2 sight", 2);
		root.GetComponent<GraphicRaycaster>().enabled = false;
		cross = Run2Menu.Rect("crosshair", root, Mid, Mid, Vector2.zero, Vector2.zero, Mid).gameObject;
		for (int i = 0; i < 4; i++)
		{
			var turn = Quaternion.Euler(0f, 0f, i * 90f);
			var b = Run2Menu.Box("cross", cross.transform, Mid, Mid, turn * Vector3.up * 14f, new Vector2(3f, 14f), Mid, new Color(1f, 1f, 1f, .92f));
			b.localRotation = turn;
			b.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, .6f);
		}
		var box = Run2Menu.Round("ammo", root, Corner, Corner, new Vector2(-35f, 35f), Box, Corner, new Color(.07f, .07f, .07f, .78f));
		rounds = Run2Menu.Words(box, "", Letters, TextAnchor.MiddleCenter, Color.white);
		rounds.fontStyle = FontStyle.Bold;
		ammo = box.gameObject;
		var point = Run2Menu.Box("dot", root, Mid, Mid, Vector2.zero, new Vector2(7f, 7f), Mid, new Color(1f, .25f, .2f));
		point.GetComponent<Image>().sprite = Run2BhopHud.Circle;
		dot = point.gameObject;
	}
}
