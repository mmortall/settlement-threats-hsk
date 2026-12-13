using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace SettlementThreats
{
	// Raid strategy of the contraband owners: never chosen at random (weight 0 in XML), only forced by Contraband.
	public class RaidStrategyWorker_GrabCargo : RaidStrategyWorker
	{
		public static List<Thing> nextCrates;

		protected override LordJob MakeLordJob(IncidentParms parms, Map map, List<Pawn> pawns, int raidSeed) =>
			new LordJob_GrabCargo(parms.faction, nextCrates ?? new List<Thing>());
	}

	// A lord that carries off contraband crates.
	public interface ICargoHunter
	{
		// Crates still lying on the map for the thieves to take.
		IEnumerable<Thing> FreeCrates(Map map);
		void Notify_CrateCarriedOff(ContrabandCrate crate);
	}

	public static class CargoThieves
	{
		// Gives a Steal job (carry to the map edge) to free pawns of the lord, nearest crate first, one crate each.
		public static int Assign(Lord lord, IEnumerable<Thing> crates)
		{
			if (lord?.Map == null) { return 0; }
			var targeted = new HashSet<Thing>(lord.ownedPawns.Where(p => p.CurJobDef == JobDefOf.Steal).Select(p => p.CurJob.targetA.Thing).Where(t => t != null));
			List<Thing> free = crates.Where(t => t.Spawned && !targeted.Contains(t)).ToList();
			int started = 0;
			foreach (Pawn p in lord.ownedPawns.ToList())
			{
				if (free.Count == 0) { break; }
				if (!p.Spawned || p.Downed || p.InMentalState || p.CurJobDef == JobDefOf.Steal || p.carryTracker.CarriedThing != null) { continue; }
				Thing item = free.Where(t => p.CanReserveAndReach(t, PathEndMode.ClosestTouch, Danger.Deadly)).OrderBy(t => t.Position.DistanceToSquared(p.Position)).FirstOrDefault();
				if (item == null || !RCellFinder.TryFindBestExitSpot(p, out IntVec3 exit)) { continue; }
				Job steal = JobMaker.MakeJob(JobDefOf.Steal, item, exit);
				steal.count = 1;
				p.jobs.StartJob(steal, JobCondition.InterruptForced);
				free.Remove(item);
				started++;
				ThreatsComponent.Log($"{p.LabelShort} ({p.Faction?.Name}) carries off {item.LabelShort}");
			}
			return started;
		}

		// Any crate still on the map that the lord's own pawns are not already carrying off: lying around, carried by a
		// colonist or packed in a transporter. Hunters stay while one is left (or until their deadline).
		public static bool AnyLeft(Lord lord, List<Thing> crates)
		{
			Map map = lord?.Map;
			if (map == null) { return false; }
			return crates.Any(c => c != null && !c.Destroyed && c.MapHeld == map
				&& !(c.ParentHolder is Pawn_CarryTracker ct && lord.ownedPawns.Contains(ct.pawn)));
		}

		// A normal exit that cannot reach the edge, or takes too long, falls back to the digging exit.
		public static void AddStuckExit(StateGraph graph, LordToil exit, LordToil giveUp)
		{
			var stuck = new Transition(exit, giveUp);
			stuck.AddTrigger(new Trigger_PawnCannotReachMapEdge());
			stuck.AddTrigger(new Trigger_TicksPassed(GenDate.TicksPerDay / 2));
			stuck.AddPostAction(new TransitionAction_EndAllJobs());
			graph.AddTransition(stuck);
		}

		// Called from LordJob.Notify_PawnLost, before Pawn.ExitMap destroys what the pawn carries.
		public static void Notify_PawnLost(ICargoHunter hunter, List<Thing> crates, Pawn p, PawnLostCondition condition)
		{
			if (condition != PawnLostCondition.ExitedMap || !(p.carryTracker?.CarriedThing is ContrabandCrate crate) || !crates.Contains(crate)) { return; }
			crates.Remove(crate);
			hunter.Notify_CrateCarriedOff(crate);
		}
	}

	// Assault that goes for the cargo: free raiders carry the crates off the map one at a time while the rest fight.
	// When no crate is left lying on the map, the whole raid leaves.
	public class LordJob_GrabCargo : LordJob, ICargoHunter
	{
		public const int DeadlineTicks = GenDate.TicksPerDay * 3 / 2;

		private Faction faction;
		public List<Thing> crates = new List<Thing>();
		public int deadlineTick;

		public LordJob_GrabCargo() { }

		public LordJob_GrabCargo(Faction faction, List<Thing> crates)
		{
			this.faction = faction;
			this.crates = crates.ToList();
			deadlineTick = Find.TickManager.TicksGame + DeadlineTicks;
		}

		public override bool GuiltyOnDowned => true;

		public IEnumerable<Thing> FreeCrates(Map map) => map == null ? Enumerable.Empty<Thing>() : crates.Where(c => c != null && c.Spawned && c.Map == map);

		// A 0.3 raid saved mid-way tracked its cargo by def; it has no crates and simply leaves.
		public bool Satisfied(Map map) => map == null || !CargoThieves.AnyLeft(lord, crates);

		public void Notify_CrateCarriedOff(ContrabandCrate crate) => Contraband.Notify_CrateGone(crate);

		public override void Notify_PawnLost(Pawn p, PawnLostCondition condition) => CargoThieves.Notify_PawnLost(this, crates, p, condition);

		public override StateGraph CreateGraph()
		{
			var graph = new StateGraph();
			var assault = new LordToil_GrabCargo();
			graph.AddToil(assault);
			var exit = new LordToil_ExitMap(LocomotionUrgency.Jog, canDig: false, interruptCurrentJob: false) { useAvoidGrid = true };
			graph.AddToil(exit);
			var peace = new Transition(assault, exit);
			peace.AddTrigger(new Trigger_BecameNonHostileToPlayer());
			graph.AddTransition(peace);
			var done = new Transition(assault, exit);
			done.AddTrigger(new Trigger_TickCondition(() => Satisfied(lord?.Map), 120));
			done.AddPreAction(new TransitionAction_Message("ST_OwnersGotCargo".Translate(faction?.Name), MessageTypeDefOf.NegativeEvent));
			graph.AddTransition(done);
			// Cargo out of reach for too long: give up and leave, digging out if walled in.
			var giveUp = new LordToil_ExitMap(LocomotionUrgency.Jog, canDig: true, interruptCurrentJob: true);
			graph.AddToil(giveUp);
			var timeout = new Transition(assault, giveUp);
			timeout.AddTrigger(new Trigger_TickCondition(() => Find.TickManager.TicksGame > deadlineTick, 250));
			timeout.AddPostAction(new TransitionAction_EndAllJobs());
			graph.AddTransition(timeout);
			CargoThieves.AddStuckExit(graph, exit, giveUp);
			return graph;
		}

		public override void ExposeData()
		{
			Scribe_References.Look(ref faction, "faction");
			Scribe_Collections.Look(ref crates, "crates", LookMode.Reference);
			Scribe_Values.Look(ref deadlineTick, "deadlineTick");
			if (Scribe.mode == LoadSaveMode.PostLoadInit)
			{
				crates ??= new List<Thing>();
				crates.RemoveAll(c => c == null);
				if (deadlineTick <= 0) { deadlineTick = Find.TickManager.TicksGame + DeadlineTicks; }
			}
		}
	}

	// Assault toil of a cargo hunter: fight like a raid, and send free pawns for the crates.
	public class LordToil_GrabCargo : LordToil_AssaultColony
	{
		public const int CheckInterval = 120;

		public override void LordToilTick()
		{
			base.LordToilTick();
			if (Find.TickManager.TicksGame % CheckInterval == 0) { AssignThieves(); }
		}

		// Public for tests.
		public int AssignThieves() => lord.LordJob is ICargoHunter h ? CargoThieves.Assign(lord, h.FreeCrates(lord.Map)) : 0;
	}

	// The police patrol: walks in peacefully, carries the crates off and leaves. If the colony turns them hostile
	// (attacks them), they fight for the crates like the owners would. A patrol that cannot get the crates in
	// time leaves without them.
	public class LordJob_Seize : LordJob, ICargoHunter
	{
		public const string LeaveMemo = "ST_PatrolLeave";
		private Faction faction;
		public List<Thing> crates = new List<Thing>();
		private int timeoutTicks;
		public int carriedOff;
		public bool fought;
		// Covers the fight too: a patrol never holds the crates longer than this.
		public int deadlineTick;

		public LordJob_Seize() { }

		public LordJob_Seize(Faction faction, List<Thing> crates, int timeoutTicks)
		{
			this.faction = faction;
			this.crates = crates.ToList();
			this.timeoutTicks = timeoutTicks;
			deadlineTick = Find.TickManager.TicksGame + timeoutTicks * 2;
		}

		public override bool CanBlockHostileVisitors => false;

		public IEnumerable<Thing> FreeCrates(Map map) => map == null ? Enumerable.Empty<Thing>() : crates.Where(c => c != null && c.Spawned && c.Map == map);

		public void Notify_CrateCarriedOff(ContrabandCrate crate)
		{
			carriedOff++;
			Contraband.Notify_CrateSeized(crate);
		}

		public override void Notify_PawnLost(Pawn p, PawnLostCondition condition) => CargoThieves.Notify_PawnLost(this, crates, p, condition);

		public override StateGraph CreateGraph()
		{
			var graph = new StateGraph();
			var seize = new LordToil_Seize();
			graph.AddToil(seize);
			var fight = new LordToil_GrabCargo();
			graph.AddToil(fight);
			var exit = new LordToil_ExitMap(LocomotionUrgency.Walk, canDig: false, interruptCurrentJob: false) { useAvoidGrid = true };
			graph.AddToil(exit);

			var hostile = new Transition(seize, fight);
			// Attacked while carrying the last crates off: vanilla drops them on the relation change, so they fight for them.
			hostile.AddSource(exit);
			hostile.AddTrigger(new Trigger_BecamePlayerEnemy());
			hostile.AddPreAction(new TransitionAction_Custom(() => { fought = true; }));
			hostile.AddPostAction(new TransitionAction_EndAllJobs());
			graph.AddTransition(hostile);

			var done = new Transition(seize, exit);
			done.AddSource(fight);
			done.AddTrigger(new Trigger_TickCondition(() => !CargoThieves.AnyLeft(lord, crates), 120));
			graph.AddTransition(done);

			var giveUp = new LordToil_ExitMap(LocomotionUrgency.Jog, canDig: true, interruptCurrentJob: true);
			graph.AddToil(giveUp);
			var timeout = new Transition(seize, giveUp);
			timeout.AddTrigger(new Trigger_TicksPassed(timeoutTicks));
			timeout.AddTrigger(new Trigger_Memo(LeaveMemo));
			timeout.AddPreAction(new TransitionAction_Message("ST_PatrolGivesUp".Translate(faction?.Name), MessageTypeDefOf.NeutralEvent));
			timeout.AddPostAction(new TransitionAction_EndAllJobs());
			graph.AddTransition(timeout);

			var deadline = new Transition(fight, giveUp);
			deadline.AddTrigger(new Trigger_TickCondition(() => Find.TickManager.TicksGame > deadlineTick, 250));
			deadline.AddPostAction(new TransitionAction_EndAllJobs());
			graph.AddTransition(deadline);

			var peace = new Transition(fight, exit);
			peace.AddTrigger(new Trigger_BecameNonHostileToPlayer());
			graph.AddTransition(peace);
			CargoThieves.AddStuckExit(graph, exit, giveUp);
			return graph;
		}

		public override void ExposeData()
		{
			Scribe_References.Look(ref faction, "faction");
			Scribe_Collections.Look(ref crates, "crates", LookMode.Reference);
			Scribe_Values.Look(ref timeoutTicks, "timeoutTicks");
			Scribe_Values.Look(ref carriedOff, "carriedOff");
			Scribe_Values.Look(ref fought, "fought");
			Scribe_Values.Look(ref deadlineTick, "deadlineTick");
			if (Scribe.mode == LoadSaveMode.PostLoadInit)
			{
				crates ??= new List<Thing>();
				crates.RemoveAll(c => c == null);
				if (deadlineTick <= 0) { deadlineTick = Find.TickManager.TicksGame + timeoutTicks * 2; }
			}
		}
	}

	// Peaceful seizure: stand guard near the crates and carry them off.
	public class LordToil_Seize : LordToil
	{
		public override bool AllowSatisfyLongNeeds => false;

		public override void UpdateAllDuties()
		{
			IntVec3 focus = (lord.LordJob as LordJob_Seize)?.FreeCrates(Map).FirstOrDefault()?.Position ?? Map.Center;
			foreach (Pawn p in lord.ownedPawns) { p.mindState.duty = new PawnDuty(DutyDefOf.Defend, focus, 8f); }
		}

		public override void LordToilTick()
		{
			if (Find.TickManager.TicksGame % LordToil_GrabCargo.CheckInterval != 0 || !(lord.LordJob is LordJob_Seize job)) { return; }
			if (CargoThieves.Assign(lord, job.FreeCrates(Map)) > 0) { UpdateAllDuties(); }
		}
	}
}
