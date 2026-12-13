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

		// A recaptured envoy (a prisoner no longer released) loses the envoy's peace at once.
		// Releasing: the ransomed prisoner while Accept checks his way out, before vanilla marks him released.
		public static Pawn releasing;
		public static bool IsEnvoy(Thing t) => t is Pawn p && ThreatsComponent.Envoys.Contains(p) && (p == releasing || !(p.IsPrisonerOfColony && p.guest?.Released != true));

		// An envoy leaving in peace who cannot reach the edge, or takes too long, slips away instead of digging
		// through the colony's walls.
		// late: one deadline shared by every exit toil; null means half a day in the toil.
		public static void AddSlipAway(StateGraph graph, IEnumerable<LordToil> exits, LordToil end, System.Func<Lord> lord, System.Func<bool> late = null)
		{
			List<LordToil> from = exits.ToList();
			var stuck = new Transition(from[0], end);
			stuck.AddSources(from.Skip(1));
			stuck.AddTrigger(new Trigger_PawnCannotReachMapEdge());
			stuck.AddTrigger(late == null ? (Trigger)new Trigger_TicksPassed(GenDate.TicksPerDay / 2)
				: new Trigger_Custom(s => s.type == TriggerSignalType.Tick && late()));
			stuck.AddPreAction(new TransitionAction_Custom(() => SlipAway(lord())));
			graph.AddTransition(stuck);
		}

		public static void SlipAway(Lord lord)
		{
			if (lord == null) { return; }
			foreach (Pawn p in lord.ownedPawns.ToList())
			{
				if (p.Spawned && !p.Dead && !p.Downed) { p.ExitMap(false, Rot4.Invalid); }
			}
		}
	}

	// Envoys leaving in peace, paid turncoats among them: walk off, or slip away when walled in.
	public class LordJob_LeaveInPeace : LordJob
	{
		public override bool AddFleeToil => false;

		public override StateGraph CreateGraph()
		{
			var graph = new StateGraph();
			var exit = new LordToil_ExitMap(LocomotionUrgency.Jog, canDig: false, interruptCurrentJob: true);
			graph.AddToil(exit);
			graph.StartingToil = exit;
			var gone = new LordToil_End();
			graph.AddToil(gone);
			Messenger.AddSlipAway(graph, new[] { exit }, gone, () => lord);
			return graph;
		}
	}

	// Envoys may open the colony's doors, like a released prisoner, so they walk out instead of digging.
	[HarmonyPatch(typeof(Building_Door), nameof(Building_Door.PawnCanOpen))]
	public static class Patch_EnvoyOpensDoor
	{
		public static void Postfix(Building_Door __instance, Pawn p, ref bool __result)
		{
			if (__result || ThreatsComponent.Envoys.Count == 0 || __instance.Faction != Faction.OfPlayer || !p.CanOpenDoors) { return; }
			if (Messenger.IsEnvoy(p)) { __result = true; }
		}
	}

	// Walk to a spot outside the colony, wait for the answer, then leave.
	public class LordJob_Messenger : LordJob
	{
		private IntVec3 chillSpot;
		private int stayTicks;
		private int leftTick;
		// Set when he leaves (answered, harmed or tired of waiting): no longer waiting for an answer.
		public bool Leaving => leftTick > 0;
		private LordToil_ExitMap oldExit;
		private bool normalized;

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
			StateGraph travelGraph = new LordJob_Travel(chillSpot).CreateGraph();
			// Harmed on the way, the messenger leaves (below), not stands to defend: vanilla's harm trigger never fires.
			// Replaced in place, so the triggers keep their indices and older saves their trigger data.
			foreach (Transition t in travelGraph.transitions)
			{
				for (int i = 0; i < t.triggers.Count; i++) { if (t.triggers[i] is Trigger_PawnHarmed) { t.triggers[i] = new Trigger_Custom(_ => false); } }
			}
			LordToil travel = graph.AttachSubgraph(travelGraph).StartingToil;
			graph.StartingToil = travel;
			var wait = new LordToil_DefendPoint(chillSpot);
			graph.AddToil(wait);
			StateGraph exitGraph = graph.AttachSubgraph(new LordJob_TravelAndExit(IntVec3.Invalid).CreateGraph());
			LordToil exit = exitGraph.StartingToil;
			// Same toil index as the old digging exit: a 0.3 save there walks out (or slips away) instead of digging.
			oldExit = new LordToil_ExitMap(LocomotionUrgency.Jog, canDig: false, interruptCurrentJob: true);
			graph.AddToil(oldExit);
			var gone = new LordToil_End();
			graph.AddToil(gone);

			var arrived = new Transition(travel, wait);
			arrived.AddTrigger(new Trigger_Memo("TravelArrived"));
			graph.AddTransition(arrived);

			var leave = new Transition(travel, exit);
			leave.AddSources(wait);
			// Its defend toil too: a messenger already standing there (older saves) still gets the answer.
			leave.AddSources(travelGraph.lordToils.Where(t => t != travel));
			leave.AddTrigger(new Trigger_Memo(Messenger.LeaveMemo));
			leave.AddTrigger(new Trigger_TicksPassed(stayTicks));
			leave.AddTrigger(new Trigger_PawnHarmed());
			leave.AddPreAction(new TransitionAction_EnsureHaveExitDestination());
			leave.AddPostAction(new TransitionAction_EndAllJobs());
			leave.AddPostAction(new TransitionAction_Custom(() => leftTick = Find.TickManager.TicksGame));
			graph.AddTransition(leave);

			// Half a day after leaving, through the travel and the final exit toil alike.
			Messenger.AddSlipAway(graph, exitGraph.lordToils.Append(oldExit), gone, () => lord, () =>
			{
				if (leftTick <= 0) { leftTick = Find.TickManager.TicksGame; }
				return Find.TickManager.TicksGame - leftTick >= GenDate.TicksPerDay / 2;
			});
			return graph;
		}

		// A 0.3 save restores the old toil's data and duties with digging on: turn it off once after load.
		public override void LordJobTick()
		{
			if (normalized) { return; }
			normalized = true;
			if (oldExit == null || lord.CurLordToil != oldExit) { return; }
			if (oldExit.data is LordToilData_ExitMap d) { d.canDig = false; }
			oldExit.UpdateAllDuties();
			foreach (Pawn p in lord.ownedPawns) { if (p.CurJobDef == JobDefOf.Mine) { p.jobs.EndCurrentJob(JobCondition.InterruptForced); } }
		}

		public override void ExposeData()
		{
			Scribe_Values.Look(ref chillSpot, "chillSpot");
			Scribe_Values.Look(ref stayTicks, "stayTicks");
			Scribe_Values.Look(ref leftTick, "leftTick");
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

	// A player who hurts the messenger has answered. A player who hurts the police patrol has picked a fight.
	[HarmonyPatch(typeof(Pawn), nameof(Pawn.PostApplyDamage))]
	public static class Patch_EnvoyHarmed
	{
		public static void Postfix(Pawn __instance, DamageInfo dinfo)
		{
			if (dinfo.Instigator == null || dinfo.Instigator.Faction != Faction.OfPlayer) { return; }
			if (ThreatsComponent.Envoys.Count > 0 && Messenger.IsEnvoy(__instance)) { ThreatsComponent.Get.EnvoyAttacked(__instance); }
		}
	}

	// The patrol member is known before the hit (a pawn killed or downed by it leaves its lord); the hit counts only
	// if it did damage after shields and armour.
	[HarmonyPatch(typeof(Thing), nameof(Thing.TakeDamage))]
	public static class Patch_PatrolHarmed
	{
		// Vanilla's own test for a stray shot at a common enemy (Faction.Notify_MemberTookDamage).
		private static readonly System.Func<Faction, DamageInfo, bool> Crossfire =
			AccessTools.MethodDelegate<System.Func<Faction, DamageInfo, bool>>(AccessTools.Method(typeof(Faction), "IsMutuallyHostileCrossfire"));

		public static void Prefix(Thing __instance, DamageInfo dinfo, out bool __state)
		{
			// Counted as vanilla counts an attack on a member: external violence by the colony, not a mad pawn, not crossfire.
			__state = Contraband.Active && __instance is Pawn p && dinfo.Instigator?.Faction == Faction.OfPlayer && p.GetLord()?.LordJob is LordJob_Seize
				&& p.Faction != null && dinfo.Def.ExternalViolenceFor(p) && Counts(p, dinfo);
		}

		// Vanilla's exemptions: a mad victim or attacker, a rebelling slave, a prison break, a quest helper, a stray shot.
		private static bool Counts(Pawn p, DamageInfo dinfo)
		{
			Pawn shooter = dinfo.Instigator as Pawn;
			if (p.InAggroMentalState || (shooter != null && (shooter.InAggroMentalState || SlaveRebellionUtility.IsRebelling(shooter)))) { return false; }
			if (p.InMentalState && p.MentalStateDef.IsExtreme && p.MentalStateDef.category == MentalStateCategory.Malicious
				&& p.Faction.PlayerRelationKind == FactionRelationKind.Ally) { return false; }
			return !PrisonBreakUtility.IsPrisonBreaking(p) && !p.IsQuestHelper() && !p.IsSlaveOfColony && !Crossfire(p.Faction, dinfo);
		}

		public static void Postfix(Thing __instance, DamageWorker.DamageResult __result, bool __state)
		{
			if (__state && __result != null && __result.totalDamageDealt > 0f) { Contraband.PatrolAttacked((Pawn)__instance); }
		}
	}
}
