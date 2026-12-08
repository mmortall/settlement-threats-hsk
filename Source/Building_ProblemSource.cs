using RimWorld;
using RimWorld.Planet;
using Verse;

namespace SettlementThreats
{
	// The battery or beacon on a problem settlement's map. Destroying it (or deconstructing it) ends the problem.
	// Map removal and Vanish do not count, so leaving the map keeps the problem.
	public class Building_ProblemSource : Building
	{
		public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
		{
			Map map = MapHeld;
			IntVec3 pos = PositionHeld;
			Faction owner = Faction;
			Settlement s = map?.Parent as Settlement;
			string label = LabelNoCount;
			base.Destroy(mode);
			if (s == null || !(mode == DestroyMode.KillFinalize || mode == DestroyMode.KillFinalizeLeavingsOnly || mode == DestroyMode.Deconstruct)) { return; }
			Problem p = ThreatsComponent.Get?.ProblemOf(s);
			if (p != null && Problems.BuildingDef(p.kind) == def)
			{
				ThreatsComponent.Get.EndProblem(p, $"its {label} was destroyed");
				Rewards.Trophy(owner ?? p.faction, pos, map);
			}
		}

		public override string GetInspectString()
		{
			string s = base.GetInspectString();
			Problem p = (MapHeld?.Parent as Settlement) is Settlement st ? ThreatsComponent.Get?.ProblemOf(st) : null;
			string extra = p != null && Problems.BuildingDef(p.kind) == def ? $"Destroy it to end the problem ({p.DaysLeft} days left)." : "Inactive.";
			return s.NullOrEmpty() ? extra : s + "\n" + extra;
		}
	}
}
