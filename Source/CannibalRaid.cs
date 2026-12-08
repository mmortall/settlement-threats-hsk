using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace SettlementThreats
{
	// Raid strategy of the cannibal problem: never chosen at random (weight 0 in XML), only forced by Problems.Act.
	public class RaidStrategyWorker_CannibalKidnap : RaidStrategyWorker
	{
		protected override LordJob MakeLordJob(IncidentParms parms, Map map, List<Pawn> pawns, int raidSeed) => new LordJob_CannibalRaid(parms.faction);
	}

	// Assault that does not give up or flee. Raiders carry off downed colonists one by one while the rest
	// keep fighting (vanilla LordJob_AssaultColony switches the whole raid to kidnap-and-leave instead).
	public class LordJob_CannibalRaid : LordJob
	{
		private Faction faction;

		public LordJob_CannibalRaid() { }
		public LordJob_CannibalRaid(Faction faction) { this.faction = faction; }

		public override bool GuiltyOnDowned => true;

		public override StateGraph CreateGraph()
		{
			var graph = new StateGraph();
			var assault = new LordToil_CannibalAssault();
			graph.AddToil(assault);
			var exit = new LordToil_ExitMap(LocomotionUrgency.Jog, canDig: false, interruptCurrentJob: true) { useAvoidGrid = true };
			graph.AddToil(exit);
			var leave = new Transition(assault, exit);
			leave.AddTrigger(new Trigger_BecameNonHostileToPlayer());
			graph.AddTransition(leave);
			return graph;
		}

		public override void ExposeData() { Scribe_References.Look(ref faction, "faction"); }
	}

	public class LordToil_CannibalAssault : LordToil_AssaultColony
	{
		public const int KidnapCheckInterval = 120;
		public const float KidnapSearchRadius = 45f;

		public override void LordToilTick()
		{
			base.LordToilTick();
			if (Find.TickManager.TicksGame % KidnapCheckInterval == 0) { AssignKidnappers(); }
		}

		// Public for tests: gives a Kidnap job to the nearest free raider for every downed colonist not yet taken.
		public int AssignKidnappers()
		{
			int started = 0;
			var taken = new List<Thing>();
			foreach (Pawn p in lord.ownedPawns)
			{
				if (p.CurJobDef == JobDefOf.Kidnap && p.CurJob.targetA.Thing != null) { taken.Add(p.CurJob.targetA.Thing); }
			}
			foreach (Pawn p in lord.ownedPawns.ToList())
			{
				if (!p.Spawned || p.Downed || p.CurJobDef == JobDefOf.Kidnap || p.carryTracker.CarriedThing != null) { continue; }
				if (!KidnapAIUtility.TryFindGoodKidnapVictim(p, KidnapSearchRadius, out Pawn victim, taken)) { continue; }
				if (!RCellFinder.TryFindBestExitSpot(p, out IntVec3 exit)) { continue; }
				Job job = JobMaker.MakeJob(JobDefOf.Kidnap, victim, exit);
				job.count = 1;
				p.jobs.StartJob(job, JobCondition.InterruptForced);
				taken.Add(victim);
				started++;
				ThreatsComponent.Log($"{p.LabelShort} carries off {victim.LabelShort}");
			}
			return started;
		}
	}

	// Anyone a cannibal faction (or a faction in a cannibal demand or problem) kidnaps, by raid or hand-over, is held at one of its settlements and eaten later.
	[HarmonyPatch(typeof(KidnappedPawnsTracker), nameof(KidnappedPawnsTracker.Kidnap))]
	public static class Patch_CaptiveTaken
	{
		public static void Postfix(KidnappedPawnsTracker __instance, Pawn pawn, Faction ___faction)
		{
			ThreatsComponent comp = ThreatsComponent.Get;
			if (comp == null || pawn == null || ___faction == null || !__instance.KidnappedPawnsListForReading.Contains(pawn)) { return; }
			bool cannibal = Candidates.IsCannibal(___faction)
				|| comp.problems.Any(p => p.faction == ___faction && p.kind == ProblemKind.Cannibals)
				|| (comp.pending != null && comp.pending.faction == ___faction && comp.pending.kind == ProblemKind.Cannibals);
			if (cannibal) { comp.TakeCaptive(pawn, ___faction); }
		}
	}

	public static class Captives
	{
		// The faction's problem settlement, else the nearest of its settlements to the colony.
		public static Settlement HoldingSettlement(Faction f)
		{
			Settlement s = ThreatsComponent.Get?.problems.FirstOrDefault(p => p.faction == f && p.settlement != null && !p.settlement.Destroyed)?.settlement;
			if (s != null) { return s; }
			Map home = Candidates.MainHome();
			IEnumerable<Settlement> own = Find.WorldObjects.Settlements.Where(x => x.Faction == f && !x.Destroyed);
			return home == null ? own.FirstOrDefault() : own.OrderBy(x => Find.WorldGrid.ApproxDistanceInTiles(x.Tile, home.Tile)).FirstOrDefault();
		}

		public static void Eat(Captive c)
		{
			Pawn p = c.pawn;
			if (c.faction.kidnapped.KidnappedPawnsListForReading.Contains(p)) { c.faction.kidnapped.RemoveKidnappedPawn(p); }
			if (!p.Dead) { p.Kill(null); }
			Find.LetterStack.ReceiveLetter($"{p.LabelShort} was eaten", $"{c.faction.Name} ate {p.LabelShort} at {c.settlement?.LabelCap ?? "their settlement"}.", LetterDefOf.Death, (LookTargets)c.settlement, c.faction);
		}

		// The holding settlement's map was generated: the captives are there, free, near the center.
		public static int Free(Settlement s, Map map)
		{
			ThreatsComponent comp = ThreatsComponent.Get;
			if (comp == null) { return 0; }
			int freed = 0;
			foreach (Captive c in comp.captives.Where(x => x.settlement == s).ToList())
			{
				comp.captives.Remove(c);
				Pawn p = c.pawn;
				if (p == null || p.Dead || p.Spawned) { continue; }
				if (c.faction.kidnapped.KidnappedPawnsListForReading.Contains(p)) { c.faction.kidnapped.RemoveKidnappedPawn(p); }
				if (!CellFinder.TryFindRandomCellNear(map.Center, map, 12, x => x.Standable(map) && x.GetFirstPawn(map) == null, out IntVec3 cell)) { cell = CellFinder.RandomClosewalkCellNear(map.Center, map, 20); }
				if (p.Faction != Faction.OfPlayer) { p.SetFaction(Faction.OfPlayer); }
				if (Find.WorldPawns.Contains(p)) { Find.WorldPawns.RemovePawn(p); }
				GenSpawn.Spawn(p, cell, map);
				FloodFillerFog.FloodUnfog(cell, map);
				freed++;
				Find.LetterStack.ReceiveLetter($"{p.LabelShort} found", $"{p.LabelShort} is alive in {s.LabelCap}, held by {c.faction.Name}. Get them out.", LetterDefOf.PositiveEvent, p);
			}
			return freed;
		}
	}
}
