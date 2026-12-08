using System.Collections.Generic;
using System.Linq;
using LudeonTK;
using RimWorld;
using RimWorld.Planet;
using Verse;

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
			if (s == null) { Messages.Message("No hostile settlement.", MessageTypeDefOf.RejectInput, false); return; }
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

		[DebugAction(Cat, "Act problems now", allowedGameStates = AllowedGameStates.PlayingOnMap)]
		private static void ActNow()
		{
			foreach (Problem p in ThreatsComponent.Get?.problems.ToList() ?? new List<Problem>()) { p.nextActionTick = Find.TickManager.TicksGame; Problems.Act(p, Find.TickManager.TicksGame); }
		}

		[DebugAction(Cat, "End all problems", allowedGameStates = AllowedGameStates.Playing)]
		private static void EndAll()
		{
			foreach (Problem p in ThreatsComponent.Get?.problems.ToList() ?? new List<Problem>()) { ThreatsComponent.Get.EndProblem(p, "debug"); }
		}

		[DebugAction(Cat, "Found settlement", allowedGameStates = AllowedGameStates.Playing)]
		private static void Found() => NewSettlements.TryFound(ThreatsComponent.Get.StartCounts);

		[DebugAction(Cat, "Start crusade", allowedGameStates = AllowedGameStates.PlayingOnMap)]
		private static void StartCrusade()
		{
			if (Crusades.Start(Candidates.MainHome()) == null) { Messages.Message("No crusade: need enough hostile factions at peace with each other and a world path (see the log with debug log on).", MessageTypeDefOf.RejectInput, false); }
		}

		[DebugAction(Cat, "Crusade arrives now", allowedGameStates = AllowedGameStates.PlayingOnMap)]
		private static void CrusadeNow()
		{
			foreach (CrusadeArmy a in Find.WorldObjects.AllWorldObjects.OfType<CrusadeArmy>().ToList()) { a.Arrive(); }
		}
	}
}
