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
		protected override LordJob MakeLordJob(IncidentParms parms, Map map, List<Pawn> pawns, int raidSeed) => new LordJob_CannibalRaid(parms.faction, map.mapPawns.FreeColonistsSpawnedCount / 2);
	}

	// Assault that does not give up or flee. Raiders carry off downed colonists one by one while the rest
	// keep fighting (vanilla LordJob_AssaultColony switches the whole raid to kidnap-and-leave instead).
	// At most half of the colonists present at arrival are taken (none if only one); then the whole raid leaves.
	public class LordJob_CannibalRaid : LordJob
	{
		private Faction faction;
		public int maxCaptives;
		public int taken;
		public List<Pawn> carried = new List<Pawn>();
		// Bounty hunters: only this pawn is taken; the raid leaves once it is taken or dead.
		public Pawn target;

		public LordJob_CannibalRaid() { }
		public LordJob_CannibalRaid(Faction faction, int maxCaptives) { this.faction = faction; this.maxCaptives = maxCaptives; }

		public bool Satisfied => (maxCaptives > 0 && taken >= maxCaptives) || (target != null && (target.Dead || target.Destroyed));
		public int Remaining => maxCaptives - taken - carried.Count;

		// Moves carried victims that reached the kidnapped list into the taken count.
		public void UpdateTaken()
		{
			for (int i = carried.Count - 1; i >= 0; i--)
			{
				Pawn v = carried[i];
				if (v == null || v.Dead) { carried.RemoveAt(i); continue; }
				if (faction != null && faction.kidnapped.KidnappedPawnsListForReading.Contains(v)) { carried.RemoveAt(i); taken++; continue; }
				if (v.Spawned && v.ParentHolder is Map && !lord.ownedPawns.Any(p => p.CurJob?.targetA.Thing == v)) { carried.RemoveAt(i); }
			}
		}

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
			var done = new Transition(assault, exit);
			done.AddTrigger(new Trigger_TickCondition(() => { UpdateTaken(); return Satisfied; }, 60));
			done.AddPreAction(new TransitionAction_Message(target != null ? "ST_HuntersLeaving".Translate(faction?.Name, target.LabelShort) : "ST_CannibalsLeaving".Translate(faction?.Name), MessageTypeDefOf.NegativeEvent));
			graph.AddTransition(done);
			return graph;
		}

		public override void ExposeData()
		{
			Scribe_References.Look(ref faction, "faction");
			Scribe_Values.Look(ref maxCaptives, "maxCaptives");
			Scribe_Values.Look(ref taken, "taken");
			Scribe_Collections.Look(ref carried, "carried", LookMode.Reference);
			Scribe_References.Look(ref target, "target");
			if (Scribe.mode == LoadSaveMode.PostLoadInit) { carried ??= new List<Pawn>(); carried.RemoveAll(x => x == null); }
		}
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

		// Public for tests: gives a Kidnap job to the nearest free raider for every downed colonist not yet taken,
		// up to the raid's captive limit.
		public int AssignKidnappers()
		{
			var job0 = lord.LordJob as LordJob_CannibalRaid;
			job0?.UpdateTaken();
			int started = 0;
			var taken = new List<Thing>();
			foreach (Pawn p in lord.ownedPawns)
			{
				if (p.CurJobDef == JobDefOf.Kidnap && p.CurJob.targetA.Thing != null) { taken.Add(p.CurJob.targetA.Thing); }
			}
			foreach (Pawn p in lord.ownedPawns.ToList())
			{
				if (job0 != null && job0.Remaining <= 0) { break; }
				if (!p.Spawned || p.Downed || p.CurJobDef == JobDefOf.Kidnap || p.carryTracker.CarriedThing != null) { continue; }
				Pawn victim;
				if (job0?.target != null)
				{
					victim = job0.target;
					if (!victim.Spawned || victim.Map != p.Map || !victim.Downed || taken.Contains(victim)) { break; }
					if (!p.CanReserveAndReach(victim, PathEndMode.OnCell, Danger.Deadly)) { continue; }
				}
				else if (!KidnapAIUtility.TryFindGoodKidnapVictim(p, KidnapSearchRadius, out victim, taken)) { continue; }
				if (!RCellFinder.TryFindBestExitSpot(p, out IntVec3 exit)) { continue; }
				Job job = JobMaker.MakeJob(JobDefOf.Kidnap, victim, exit);
				job.count = 1;
				p.jobs.StartJob(job, JobCondition.InterruptForced);
				taken.Add(victim);
				job0?.carried.Add(victim);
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
			if (home == null) { return own.FirstOrDefault(); }
			// Distance works only within one planet layer (other layers, e.g. orbit, log tile-out-of-range errors).
			return own.Where(x => x.Tile.Layer == home.Tile.Layer).OrderBy(x => Find.WorldGrid.ApproxDistanceInTiles(x.Tile, home.Tile)).FirstOrDefault() ?? own.FirstOrDefault();
		}

		public static void Eat(Captive c)
		{
			Pawn p = c.pawn;
			if (c.faction.kidnapped.KidnappedPawnsListForReading.Contains(p)) { c.faction.kidnapped.RemoveKidnappedPawn(p); }
			if (!p.Dead) { p.Kill(null); }
			TaggedString location = c.settlement == null ? "ST_CaptiveLocationFallback".Translate() : c.settlement.LabelCap;
			Find.LetterStack.ReceiveLetter("ST_EatenTitle".Translate(p.LabelShort),
				"ST_EatenBody".Translate(c.faction.Name, p.LabelShort, location),
				LetterDefOf.Death, (LookTargets)c.settlement, c.faction);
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
				Find.LetterStack.ReceiveLetter("ST_FoundTitle".Translate(p.LabelShort), "ST_FoundBody".Translate(p.LabelShort, s.LabelCap, c.faction.Name), LetterDefOf.PositiveEvent, p);
			}
			return freed;
		}
	}
}
