using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace SettlementThreats
{
	// Raid strategy of the contraband owners: never chosen at random (weight 0 in XML), only forced by Contraband.
	public class RaidStrategyWorker_GrabCargo : RaidStrategyWorker
	{
		public static List<ThingDef> nextDefs;
		public static List<int> nextCounts;

		protected override LordJob MakeLordJob(IncidentParms parms, Map map, List<Pawn> pawns, int raidSeed) =>
			new LordJob_GrabCargo(parms.faction, map, nextDefs ?? new List<ThingDef>(), nextCounts ?? new List<int>());
	}

	// Assault that goes for the cargo: free raiders carry cargo items off the map one load at a time while the rest
	// fight. Once the cargo's amount on the map is down by what was dropped (by def), the whole raid leaves.
	public class LordJob_GrabCargo : LordJob
	{
		private Faction faction;
		public List<ThingDef> defs = new List<ThingDef>();
		// Per def: the raid is done when the map holds at most this much (start amount minus the cargo).
		public List<int> floor = new List<int>();

		public LordJob_GrabCargo() { }

		public LordJob_GrabCargo(Faction faction, Map map, List<ThingDef> defs, List<int> counts)
		{
			this.faction = faction;
			this.defs = defs.ToList();
			for (int i = 0; i < this.defs.Count; i++)
			{
				int need = i < counts.Count ? counts[i] : 0;
				floor.Add(Mathf.Max(0, OnGround(map, this.defs[i]).Sum(t => t.stackCount) - need));
			}
		}

		public override bool GuiltyOnDowned => true;

		// Cargo-def items lying on the map (ground, stockpiles, shelves), not in pawns' hands or inventories.
		public static IEnumerable<Thing> OnGround(Map map, ThingDef def) =>
			map.listerThings.ThingsOfDef(def).Where(t => t.Spawned && !t.Destroyed);

		public int Left(Map map, int i) => Mathf.Max(0, OnGround(map, defs[i]).Sum(t => t.stackCount) - floor[i]);

		public bool Satisfied(Map map)
		{
			if (map == null) { return true; }
			for (int i = 0; i < defs.Count; i++) { if (Left(map, i) > 0) { return false; } }
			return true;
		}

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
			return graph;
		}

		public override void ExposeData()
		{
			Scribe_References.Look(ref faction, "faction");
			Scribe_Collections.Look(ref defs, "defs", LookMode.Def);
			Scribe_Collections.Look(ref floor, "floor", LookMode.Value);
			if (Scribe.mode == LoadSaveMode.PostLoadInit)
			{
				defs ??= new List<ThingDef>();
				floor ??= new List<int>();
				if (defs.Count != floor.Count || defs.Any(d => d == null)) { defs.Clear(); floor.Clear(); }
			}
		}
	}

	public class LordToil_GrabCargo : LordToil_AssaultColony
	{
		public const int CheckInterval = 120;

		public override void LordToilTick()
		{
			base.LordToilTick();
			if (Find.TickManager.TicksGame % CheckInterval == 0) { AssignThieves(); }
		}

		// Public for tests: gives a Steal job (carry to the map edge) to free raiders, nearest cargo item first.
		public int AssignThieves()
		{
			if (!(lord.LordJob is LordJob_GrabCargo job) || lord.Map == null) { return 0; }
			Map map = lord.Map;
			var targeted = new HashSet<Thing>();
			var wanted = new Dictionary<ThingDef, int>();
			for (int i = 0; i < job.defs.Count; i++) { wanted[job.defs[i]] = job.Left(map, i); }
			foreach (Pawn p in lord.ownedPawns)
			{
				if (p.CurJobDef == JobDefOf.Steal && p.CurJob.targetA.Thing is Thing t)
				{
					targeted.Add(t);
					if (wanted.ContainsKey(t.def)) { wanted[t.def] -= Mathf.Min(t.stackCount, p.CurJob.count); }
				}
			}
			int started = 0;
			foreach (Pawn p in lord.ownedPawns.ToList())
			{
				if (!p.Spawned || p.Downed || p.CurJobDef == JobDefOf.Steal || p.carryTracker.CarriedThing != null) { continue; }
				Thing item = job.defs.Where(d => wanted.TryGetValue(d, out int n) && n > 0)
					.SelectMany(d => LordJob_GrabCargo.OnGround(map, d))
					.Where(t => !targeted.Contains(t) && !t.IsForbidden(p) && p.CanReserveAndReach(t, PathEndMode.ClosestTouch, Danger.Deadly))
					.OrderBy(t => t.Position.DistanceToSquared(p.Position)).FirstOrDefault();
				if (item == null) { continue; }
				if (!RCellFinder.TryFindBestExitSpot(p, out IntVec3 exit)) { continue; }
				int capacity = Mathf.Max(1, (int)(p.GetStatValue(StatDefOf.CarryingCapacity) / Mathf.Max(0.001f, item.def.VolumePerUnit)));
				Job steal = JobMaker.MakeJob(JobDefOf.Steal, item, exit);
				steal.count = Mathf.Max(1, Mathf.Min(item.stackCount, capacity, wanted[item.def]));
				p.jobs.StartJob(steal, JobCondition.InterruptForced);
				targeted.Add(item);
				wanted[item.def] -= steal.count;
				started++;
				ThreatsComponent.Log($"{p.LabelShort} grabs {steal.count} {item.def.defName}");
			}
			return started;
		}
	}
}
