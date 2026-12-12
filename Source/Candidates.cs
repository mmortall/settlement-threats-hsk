using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace SettlementThreats
{
	public static class Candidates
	{
		public static bool UsableFaction(Faction f) =>
			f != null && !f.IsPlayer && !f.defeated && !f.temporary && !f.Hidden && f.def.humanlikeFaction && f.HostileTo(Faction.OfPlayer);

		// Hostile settlements within maxTiles world tiles (cheap pre-filter) and at most maxTravelDays of
		// standard caravan travel on the real world path (mountains, rivers and roads count).
		public static List<(Settlement s, float days)> Near(Map home)
		{
			Settings st = SettlementThreatsMod.Settings;
			var result = new List<(Settlement, float)>();
			PlanetTile homeTile = home.Tile;
			foreach (Settlement s in Find.WorldObjects.Settlements)
			{
				if (!UsableFaction(s.Faction) || s.Tile.Layer != homeTile.Layer || ThreatsComponent.Get.IsProblem(s) || Outposts.Is(s)) { continue; }
				if (Find.WorldGrid.ApproxDistanceInTiles(homeTile, s.Tile) > st.maxTiles) { continue; }
				int ticks = CaravanArrivalTimeEstimator.EstimatedTicksToArrive(s.Tile, homeTile, null);
				float days = ticks / (float)GenDate.TicksPerDay;
				if (ticks <= 0 || days > st.maxTravelDays) { continue; }
				result.Add((s, days));
			}
			return result;
		}

		public static bool IsCannibal(Faction f)
		{
			Ideo ideo = f?.ideos?.PrimaryIdeo;
			if (ideo == null) { return false; }
			if (ideo.memes.Any(m => m.defName == "Cannibal")) { return true; }
			return ideo.PreceptsListForReading.Any(p => p.def.defName == "Cannibalism_Preferred" || p.def.defName.StartsWith("Cannibalism_Required"));
		}

		// The cannibal threat needs a colony big enough to lose up to half of it: at least cannibalMinColonists
		// free colonists on the map. A smaller colony gets one of the generic problems from a cannibal faction too.
		public static bool CannibalAllowed(Map home) =>
			home != null && home.mapPawns.FreeColonistsSpawnedCount >= SettlementThreatsMod.Settings.cannibalMinColonists;

		public static ProblemKind PickKind(Faction f, Map home)
		{
			if (IsCannibal(f) && CannibalAllowed(home)) { return ProblemKind.Cannibals; }
			return new[] { ProblemKind.Battery, ProblemKind.Beacon, ProblemKind.Lair }.RandomElement();
		}

		// The player home map that has the most wealth.
		public static Map MainHome() =>
			Find.Maps.Where(m => m.IsPlayerHome).OrderByDescending(m => m.wealthWatcher.WealthTotal).FirstOrDefault();

		public static int Tribute(Map map)
		{
			Settings st = SettlementThreatsMod.Settings;
			int fee = Mathf.RoundToInt(map.wealthWatcher.WealthTotal * st.tributeFactor / 50f) * 50;
			return Mathf.Clamp(fee, st.tributeMin, st.tributeMax);
		}

		// Silver the colony can hand over: any unfogged silver on the map, not only near orbital trade beacons.
		public static int SilverOn(Map map) =>
			map.listerThings.ThingsOfDef(ThingDefOf.Silver).Where(t => t.Spawned && !t.Position.Fogged(map)).Sum(t => t.stackCount);

		public static void TakeSilver(Map map, int amount)
		{
			foreach (Thing t in map.listerThings.ThingsOfDef(ThingDefOf.Silver).Where(t => t.Spawned && !t.Position.Fogged(map)).ToList())
			{
				if (amount <= 0) { break; }
				int take = Mathf.Min(amount, t.stackCount);
				t.SplitOff(take).Destroy();
				amount -= take;
			}
		}
	}
}
