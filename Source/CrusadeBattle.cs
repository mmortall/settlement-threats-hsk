using RimWorld;
using RimWorld.Planet;
using Verse;

namespace SettlementThreats
{
	// A caravan sent to an inquisition army fights its vanguard on arrival; the army moves, so any tile near it will do.
	public class CaravanArrivalAction_AttackCrusade : CaravanArrivalAction
	{
		private CrusadeArmy army;

		public CaravanArrivalAction_AttackCrusade() { }

		public CaravanArrivalAction_AttackCrusade(CrusadeArmy army) { this.army = army; }

		public override string Label => "ST_AttackCrusade".Translate(army?.Faction?.Name);

		public override string ReportString => "ST_AttackingCrusade".Translate(army?.Faction?.Name);

		public override FloatMenuAcceptanceReport StillValid(Caravan caravan, PlanetTile destinationTile)
		{
			FloatMenuAcceptanceReport r = base.StillValid(caravan, destinationTile);
			if (!r) { return r; }
			return army != null && army.CanBeAttackedBy(caravan).Accepted;
		}

		public override void Arrived(Caravan caravan)
		{
			if (army == null || army.Destroyed || !army.InReach(caravan))
			{
				Messages.Message("ST_CrusadeMovedOn".Translate(), caravan, MessageTypeDefOf.RejectInput, false);
				return;
			}
			army.StartBattle(caravan);
		}

		public override void ExposeData()
		{
			base.ExposeData();
			Scribe_References.Look(ref army, "army");
		}
	}
}
