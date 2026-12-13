using System.Collections.Generic;
using System.Linq;
using LudeonTK;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI.Group;

namespace SettlementThreats
{
	public static class DebugActions
	{
		private const string Cat = "Settlement Threats";

		private static void Demand(ProblemKind kind)
		{
			ThreatsComponent c = ThreatsComponent.Get;
			Map home = Candidates.MainHome();
			if (c == null || home == null) { return; }
			List<(Settlement s, float days)> near = Candidates.Near(home);
			Settlement s = near.Count > 0 ? near.RandomElement().s : Find.WorldObjects.Settlements.Where(x => Candidates.UsableFaction(x.Faction) && !c.IsProblem(x)).RandomElementWithFallback();
			if (s == null) { Messages.Message("ST_DebugNoSettlement".Translate(), MessageTypeDefOf.RejectInput, false); return; }
			c.TryStartDemand(s, kind);
		}

		[DebugAction(Cat, "Demand: battery", allowedGameStates = AllowedGameStates.PlayingOnMap)]
		private static void DemandBattery() => Demand(ProblemKind.Battery);

		[DebugAction(Cat, "Demand: beacon", allowedGameStates = AllowedGameStates.PlayingOnMap)]
		private static void DemandBeacon() => Demand(ProblemKind.Beacon);

		[DebugAction(Cat, "Demand: lair", allowedGameStates = AllowedGameStates.PlayingOnMap)]
		private static void DemandLair() => Demand(ProblemKind.Lair);

		[DebugAction(Cat, "Demand: cannibals", allowedGameStates = AllowedGameStates.PlayingOnMap)]
		private static void DemandCannibals() => Demand(ProblemKind.Cannibals);

		[DebugAction(Cat, "Contraband: offer", allowedGameStates = AllowedGameStates.PlayingOnMap)]
		private static void ContrabandOffer()
		{
			if (!Contraband.TryStart(null, null)) { Messages.Message("ST_DebugNoContraband".Translate(), MessageTypeDefOf.RejectInput, false); }
		}

		[DebugAction(Cat, "Contraband: next stage now", allowedGameStates = AllowedGameStates.PlayingOnMap)]
		private static void ContrabandNow()
		{
			ContrabandRun run = ThreatsComponent.Get?.contraband;
			if (run == null) { return; }
			run.nextTick = run.deadlineTick = Find.TickManager.TicksGame - 1;
			Contraband.Tick(Find.TickManager.TicksGame);
		}

		[DebugAction(Cat, "Variant: saboteurs now", allowedGameStates = AllowedGameStates.PlayingOnMap)]
		private static void SaboteursNow()
		{
			Map map = Find.CurrentMap;
			Faction f = Variants.PickHostile(map);
			if (f == null || !Saboteurs.Arrive(f, map)) { Messages.Message("ST_DebugNoVariant".Translate(), MessageTypeDefOf.RejectInput, false); }
		}

		[DebugAction(Cat, "Variant: blockade", allowedGameStates = AllowedGameStates.PlayingOnMap)]
		private static void BlockadeNow()
		{
			if (!Blockade.TryStart(Find.CurrentMap, null)) { Messages.Message("ST_DebugNoVariant".Translate(), MessageTypeDefOf.RejectInput, false); }
		}

		[DebugAction(Cat, "Variant: ransom", allowedGameStates = AllowedGameStates.PlayingOnMap)]
		private static void RansomNow()
		{
			if (!Ransom.TryStart(Find.CurrentMap, null)) { Messages.Message("ST_DebugNoVariant".Translate(), MessageTypeDefOf.RejectInput, false); }
		}

		[DebugAction(Cat, "Variant: scouts", allowedGameStates = AllowedGameStates.PlayingOnMap)]
		private static void ScoutsNow()
		{
			if (!Scouts.TryStart(Find.CurrentMap, null)) { Messages.Message("ST_DebugNoVariant".Translate(), MessageTypeDefOf.RejectInput, false); }
		}

		[DebugAction(Cat, "Variant: turncoats in raid on map", allowedGameStates = AllowedGameStates.PlayingOnMap)]
		private static void TurncoatsNow()
		{
			Map map = Find.CurrentMap;
			Lord lord = map.lordManager.lords.Where(l => l.faction != null && l.faction.HostileTo(Faction.OfPlayer) && l.ownedPawns.Count > 1).MaxByWithFallback(l => l.ownedPawns.Count);
			if (lord == null || !Turncoats.TryOffer(lord.faction, map, lord.ownedPawns.ToList())) { Messages.Message("ST_DebugNoVariant".Translate(), MessageTypeDefOf.RejectInput, false); }
		}

		[DebugAction(Cat, "Wanted: ask", allowedGameStates = AllowedGameStates.PlayingOnMap)]
		private static void WantedAsk()
		{
			if (!WantedColonist.TryStart(null, null)) { Messages.Message("ST_DebugNoWanted".Translate(), MessageTypeDefOf.RejectInput, false); }
		}

		[DebugAction(Cat, "Wanted: next stage now", allowedGameStates = AllowedGameStates.PlayingOnMap)]
		private static void WantedNow()
		{
			WantedRun run = ThreatsComponent.Get?.wanted;
			if (run == null) { return; }
			run.nextTick = run.deadlineTick = Find.TickManager.TicksGame - 1;
			WantedColonist.Tick(Find.TickManager.TicksGame);
		}

		[DebugAction(Cat, "Act problems now", allowedGameStates = AllowedGameStates.PlayingOnMap)]
		private static void ActNow()
		{
			foreach (Problem p in ThreatsComponent.Get?.problems.ToList() ?? new List<Problem>()) { p.nextActionTick = Find.TickManager.TicksGame; Problems.Act(p, Find.TickManager.TicksGame); }
		}

		[DebugAction(Cat, "End all problems", allowedGameStates = AllowedGameStates.Playing)]
		private static void EndAll()
		{
			foreach (Problem p in ThreatsComponent.Get?.problems.ToList() ?? new List<Problem>()) { ThreatsComponent.Get.EndProblem(p, "ST_DebugEnded".Translate()); }
		}

		[DebugAction(Cat, "Found settlement", allowedGameStates = AllowedGameStates.Playing)]
		private static void Found() => NewSettlements.TryFound(ThreatsComponent.Get.StartCounts);

		[DebugAction(Cat, "Start crusade", allowedGameStates = AllowedGameStates.PlayingOnMap)]
		private static void StartCrusade()
		{
			if (Crusades.Start(Candidates.MainHome()) == null) { Messages.Message("ST_DebugNoCrusade".Translate(), MessageTypeDefOf.RejectInput, false); }
		}

		[DebugAction(Cat, "Crusade arrives now", allowedGameStates = AllowedGameStates.PlayingOnMap)]
		private static void CrusadeNow()
		{
			foreach (CrusadeArmy a in Find.WorldObjects.AllWorldObjects.OfType<CrusadeArmy>().ToList()) { a.Arrive(); }
		}
	}
}
