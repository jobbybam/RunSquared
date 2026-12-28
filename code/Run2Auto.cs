using UnityEngine;

public static class Run2Auto
{
	static bool jump, walk;

	public static bool CanJump { get { return Run2Maps.Active && (Run2Maps.Kind == 0 || Run2Maps.Kind == 3 || Run2Maps.Kind == 4); } }
	public static bool CanWalk { get { return CanJump || Run2Maps.Active && Run2Maps.Kind == 2; } }

	public static bool Jump { get { return jump && Run2Look.AutoButtons && CanJump; } }
	public static bool Walk { get { return walk && Run2Look.AutoButtons && CanWalk; } }

	public static void PressJump() { jump = !jump; }
	public static void PressWalk() { walk = !walk; }
	public static void Reset() { jump = walk = false; }

	public static void Keys()
	{
		if (!Run2Look.AutoButtons || !Run2Maps.Active || Run2Settings.Typing || Run2Settings.Open || Run2Board.On || Run2Spectate.On) return;
		if (CanJump && Run2Keys.Down(Run2Bind.AutoJump)) PressJump();
		if (CanWalk && Run2Keys.Down(Run2Bind.AutoWalk)) PressWalk();
	}
}
