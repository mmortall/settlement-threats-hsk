using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace SettlementThreats
{
	// Factions found new settlements near their existing ones, up to starting count x settlementCapFactor.
	public static class NewSettlements
	{
		private const int MinPlayerDistance = 8;

		public static Settlement TryFound(Dictionary<Faction, int> startCounts, Faction forced = null)
		{
			Settings st = SettlementThreatsMod.Settings;
			var counts = Find.WorldObjects.Settlements.Where(s => s.Faction != null).GroupBy(s => s.Faction).ToDictionary(g => g.Key, g => g.Count());
			foreach (KeyValuePair<Faction, int> kv in counts)
			{
				if (!startCounts.ContainsKey(kv.Key)) { startCounts[kv.Key] = kv.Value; }
			}
			IEnumerable<Faction> pool = forced != null ? new[] { forced } : counts.Keys.Where(f =>
				!f.IsPlayer && !f.defeated && !f.temporary && !f.Hidden && f.def.humanlikeFaction
				&& counts[f] < System.Math.Max(startCounts[f] + 1, (int)(startCounts[f] * st.settlementCapFactor)));
			foreach (Faction f in pool.InRandomOrder())
			{
				Settlement root = Find.WorldObjects.Settlements.Where(s => s.Faction == f && !Outposts.Is(s)).RandomElementWithFallback();
				if (root == null) { continue; }
				if (!TileFinder.TryFindPassableTileWithTraversalDistance(root.Tile, 3, 10, out PlanetTile tile, t => TileFinder.IsValidTileForNewSettlement(t) && FarFromPlayer(t))) { continue; }
				var s = (Settlement)WorldObjectMaker.MakeWorldObject(root.Tile.LayerDef.SettlementWorldObjectDef);
				s.SetFaction(f);
				s.Tile = tile;
				s.Name = SettlementNameGenerator.GenerateSettlementName(s);
				Find.WorldObjects.Add(s);
				Outposts.Add(s);
				Messages.Message((Outposts.Enabled ? "ST_NewOutpost" : "ST_NewSettlement").Translate(f.Name, s.LabelCap), s, MessageTypeDefOf.NeutralEvent, historical: false);
				ThreatsComponent.Log($"new settlement {s.LabelCap} of {f.Name} at {tile}, near {root.LabelCap}");
				return s;
			}
			return null;
		}

		private static bool FarFromPlayer(PlanetTile t) =>
			!Find.WorldObjects.AllWorldObjects.Any(o => o.Faction == Faction.OfPlayer && o.Tile.Layer == t.Layer && Find.WorldGrid.ApproxDistanceInTiles(o.Tile, t) < MinPlayerDistance);
	}
}
