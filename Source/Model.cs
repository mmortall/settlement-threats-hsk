using RimWorld;
using RimWorld.Planet;
using Verse;

namespace SettlementThreats
{
	public enum ProblemKind
	{
		Battery,    // shells the colony from time to time
		Beacon,     // psychic emitter: mood debuff on the colony while it stands
		Lair,       // more raids of this faction, sourced from that settlement
		Cannibals,  // demands a pawn; on refusal one very hard raid that kidnaps
	}

	// A demand the messenger brought and the player has not answered yet.
	public class PendingDemand : IExposable
	{
		public Settlement settlement;
		public Faction faction;
		public ProblemKind kind;
		public Pawn messenger;
		public Map map;
		public int fee;
		public int deadlineTick;

		public void ExposeData()
		{
			Scribe_References.Look(ref settlement, "settlement");
			Scribe_References.Look(ref faction, "faction");
			Scribe_Values.Look(ref kind, "kind");
			Scribe_References.Look(ref messenger, "messenger");
			Scribe_References.Look(ref map, "map");
			Scribe_Values.Look(ref fee, "fee");
			Scribe_Values.Look(ref deadlineTick, "deadlineTick");
		}
	}

	// A settlement that is a problem for the player until it is defeated, paid off or its time runs out.
	// A pawn a cannibal faction took: held at a settlement until eatTick, freed if that settlement's map is generated first.
	public class Captive : IExposable
	{
		public Pawn pawn;
		public Faction faction;
		public Settlement settlement;
		public int eatTick;

		public void ExposeData()
		{
			Scribe_References.Look(ref pawn, "pawn", saveDestroyedThings: true);
			Scribe_References.Look(ref faction, "faction");
			Scribe_References.Look(ref settlement, "settlement");
			Scribe_Values.Look(ref eatTick, "eatTick");
		}
	}

	public class Problem : IExposable
	{
		public Settlement settlement;
		public Faction faction;
		public ProblemKind kind;
		public Map map;
		public int fee;
		public int startTick;
		public int endTick;
		public int nextActionTick;
		public bool raidDone;

		public int DaysLeft => UnityEngine.Mathf.Max(0, (endTick - Find.TickManager.TicksGame) / GenDate.TicksPerDay);

		public void ExposeData()
		{
			Scribe_References.Look(ref settlement, "settlement");
			Scribe_References.Look(ref faction, "faction");
			Scribe_Values.Look(ref kind, "kind");
			Scribe_References.Look(ref map, "map");
			Scribe_Values.Look(ref fee, "fee");
			Scribe_Values.Look(ref startTick, "startTick");
			Scribe_Values.Look(ref endTick, "endTick");
			Scribe_Values.Look(ref nextActionTick, "nextActionTick");
			Scribe_Values.Look(ref raidDone, "raidDone");
		}
	}
}
