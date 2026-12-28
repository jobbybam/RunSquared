using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class Run2Sight : MonoBehaviour
{
	static readonly Vector2 Mid = new Vector2(.5f, .5f), Corner = new Vector2(1f, 0f);

	Transform root;
	GameObject cross, ammo;
	Text rounds;

	void LateUpdate()
	{
		bool here = SceneManager.GetActiveScene().name == "GameScene" && !Run2Fight.On && !Run2Spectate.On && !Run2Board.On && !Run2Race.Busy && !Run2Settings.Open;
		bool aim = here && Run2Look.Crosshair, gun = here && Run2View.Armed;
		if (root == null)
		{
			if (!aim && !gun) return;
			Build();
		}
		if (cross.activeSelf != aim) cross.SetActive(aim);
		if (ammo.activeSelf != gun) ammo.SetActive(gun);
		if (gun) rounds.text = Run2View.Reloading ? "<size=36>RELOADING</size>" : Run2View.Rounds + " <size=30>/ 20</size>";
	}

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
		var box = Run2Menu.Round("ammo", root, Corner, Corner, new Vector2(-35f, 35f), new Vector2(300f, 104f), Corner, new Color(.07f, .07f, .07f, .78f));
		rounds = Run2Menu.Words(box, "20", 50, TextAnchor.MiddleCenter, Color.white);
		rounds.fontStyle = FontStyle.Bold;
		ammo = box.gameObject;
	}
}
