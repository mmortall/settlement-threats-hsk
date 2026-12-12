using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace SettlementThreats
{
	public static class Messenger
	{
		public const string LeaveMemo = "ST_Leave";

		public static Pawn Spawn(Faction faction, Map map, int stayTicks)
		{
			if (!RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 entry, map, CellFinder.EdgeRoadChance_Neutral)) { return null; }
			PawnKindDef kind = faction.RandomPawnKind();
			Pawn pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, faction, PawnGenerationContext.NonPlayer, map.Tile, mustBeCapableOfViolence: false));
			bool byPod = Problems.Imperial(faction);
			IntVec3 chill;
			if (byPod)
			{
				// Imperial heralds come down in a drop pod just outside the colony.
				if (!RCellFinder.TryFindRandomSpotJustOutsideColony(entry, map, out chill)) { chill = entry; }
				if (!DropCellFinder.TryFindDropSpotNear(chill, map, out IntVec3 drop, false, false, false)) { drop = DropCellFinder.RandomDropSpot(map); }
				DropPodUtility.DropThingsNear(drop, map, new Thing[] { pawn }, 110, false, false, true, false, true, faction);
				chill = drop;
			}
			else
			{
				GenSpawn.Spawn(pawn, CellFinder.RandomClosewalkCellNear(entry, map, 5), map);
				if (!RCellFinder.TryFindRandomSpotJustOutsideColony(pawn, out chill)) { chill = entry; }
			}
			ThreatsComponent.Get.envoys.Add(pawn);
			LordMaker.MakeNewLord(faction, new LordJob_Messenger(chill, stayTicks), map, new[] { pawn });
			return pawn;
		}

		public static void SendAway(Pawn messenger)
		{
			messenger?.GetLord()?.ReceiveMemo(LeaveMemo);
			ThreatsComponent.Get.envoys.Remove(messenger);
		}

		public static bool IsEnvoy(Thing t) => t is Pawn p && ThreatsComponent.Envoys.Contains(p);
	}

	// Walk to a spot outside the colony, wait for the answer, then leave.
	public class LordJob_Messenger : LordJob
	{
		private IntVec3 chillSpot;
		private int stayTicks;

		public LordJob_Messenger() { }

		public LordJob_Messenger(IntVec3 chillSpot, int stayTicks)
		{
			this.chillSpot = chillSpot;
			this.stayTicks = stayTicks;
		}

		public override bool AddFleeToil => false;

		public override StateGraph CreateGraph()
		{
			var graph = new StateGraph();
			LordToil travel = graph.AttachSubgraph(new LordJob_Travel(chillSpot).CreateGraph()).StartingToil;
			graph.StartingToil = travel;
			var wait = new LordToil_DefendPoint(chillSpot);
			graph.AddToil(wait);
			LordToil exit = graph.AttachSubgraph(new LordJob_TravelAndExit(IntVec3.Invalid).CreateGraph()).StartingToil;
			var exitDig = new LordToil_ExitMap(LocomotionUrgency.Walk, canDig: true);
			graph.AddToil(exitDig);

			var arrived = new Transition(travel, wait);
			arrived.AddTrigger(new Trigger_Memo("TravelArrived"));
			graph.AddTransition(arrived);

			var leave = new Transition(travel, exit);
			leave.AddSources(wait);
			leave.AddTrigger(new Trigger_Memo(Messenger.LeaveMemo));
			leave.AddTrigger(new Trigger_TicksPassed(stayTicks));
			leave.AddTrigger(new Trigger_PawnHarmed());
			leave.AddPreAction(new TransitionAction_EnsureHaveExitDestination());
			leave.AddPostAction(new TransitionAction_EndAllJobs());
			graph.AddTransition(leave);

			var trapped = new Transition(exit, exitDig);
			trapped.AddTrigger(new Trigger_PawnCannotReachMapEdge());
			graph.AddTransition(trapped);
			return graph;
		}

		public override void ExposeData()
		{
			Scribe_Values.Look(ref chillSpot, "chillSpot");
			Scribe_Values.Look(ref stayTicks, "stayTicks");
		}
	}

	// The messenger's faction is hostile; while he waits for the answer he and the colony do not fight.
	[HarmonyPatch(typeof(GenHostility), nameof(GenHostility.HostileTo), new[] { typeof(Thing), typeof(Thing) })]
	public static class Patch_HostileThingThing
	{
		public static bool Prefix(Thing a, Thing b, ref bool __result)
		{
			if (ThreatsComponent.Envoys.Count == 0) { return true; }
			if ((Messenger.IsEnvoy(a) && PlayerSide(b)) || (Messenger.IsEnvoy(b) && PlayerSide(a)))
			{
				__result = false;
				return false;
			}
			return true;
		}

		public static bool PlayerSide(Thing t) => t.Faction == Faction.OfPlayer || (t is Pawn p && p.HostFaction == Faction.OfPlayer);
	}

	[HarmonyPatch(typeof(GenHostility), nameof(GenHostility.HostileTo), new[] { typeof(Thing), typeof(Faction) })]
	public static class Patch_HostileThingFaction
	{
		public static bool Prefix(Thing t, Faction fac, ref bool __result)
		{
			if (ThreatsComponent.Envoys.Count == 0 || fac != Faction.OfPlayer || !Messenger.IsEnvoy(t)) { return true; }
			__result = false;
			return false;
		}
	}

	// A player who hurts the messenger has answered.
	[HarmonyPatch(typeof(Pawn), nameof(Pawn.PostApplyDamage))]
	public static class Patch_EnvoyHarmed
	{
		public static void Postfix(Pawn __instance, DamageInfo dinfo)
		{
			if (ThreatsComponent.Envoys.Count == 0 || !Messenger.IsEnvoy(__instance)) { return; }
			if (dinfo.Instigator != null && dinfo.Instigator.Faction == Faction.OfPlayer)
			{
				ThreatsComponent.Get.EnvoyAttacked(__instance);
			}
		}
	}
}
