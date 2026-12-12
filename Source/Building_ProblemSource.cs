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
				ThreatsComponent.Get.EndProblem(p, "ST_SourceDestroyed".Translate(label));
				Rewards.Trophy(owner ?? p.faction, pos, map);
			}
		}

		public override string GetInspectString()
		{
			string s = base.GetInspectString();
			Problem p = (MapHeld?.Parent as Settlement) is Settlement st ? ThreatsComponent.Get?.ProblemOf(st) : null;
			string extra = p != null && Problems.BuildingDef(p.kind) == def ? "ST_SourceActive".Translate(p.DaysLeft) : "ST_SourceInactive".Translate();
			return s.NullOrEmpty() ? extra : s + "\n" + extra;
		}
	}
}
