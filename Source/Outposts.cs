using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace SettlementThreats
{
	// A settlement founded during the game starts as an outpost: fewer defenders and less loot on its map, no
	// demands or problems from it, no new settlements from it. After outpostGrowDays it becomes a normal base.
	// Generator-independent (Realistic Bases owns the layout): defenders are trimmed after the map is made.
	public static class Outposts
	{
		public static bool Enabled => SettlementThreatsMod.Settings.outpostGrowDays > 0f;

		public static bool Is(Settlement s) => s != null && Enabled && ThreatsComponent.Get?.outposts.ContainsKey(s) == true;

		public static float DaysLeft(Settlement s)
		{
			if (!Is(s)) { return 0f; }
			int grown = ThreatsComponent.Get.outposts[s] + Mathf.RoundToInt(SettlementThreatsMod.Settings.outpostGrowDays * GenDate.TicksPerDay);
			return Mathf.Max(0f, (grown - Find.TickManager.TicksGame) / (float)GenDate.TicksPerDay);
		}

		public static void Add(Settlement s)
		{
			if (s != null && Enabled) { ThreatsComponent.Get.outposts[s] = Find.TickManager.TicksGame; }
		}

		// Once a day: outposts past their growth time become normal settlements.
		public static void Tick(Dictionary<Settlement, int> outposts)
		{
			outposts.RemoveAll(kv => kv.Key == null || kv.Key.Destroyed);
			if (!Enabled) { return; }
			foreach (Settlement s in outposts.Keys.ToList())
			{
				if (DaysLeft(s) > 0f) { continue; }
				outposts.Remove(s);
				Messages.Message("ST_OutpostGrown".Translate(s.LabelCap, s.Faction?.Name ?? ""), s, MessageTypeDefOf.NeutralEvent, historical: false);
				ThreatsComponent.Log($"outpost {s.LabelCap} grew into a settlement");
			}
		}

		// The outpost map was just generated: keep outpostDefenderShare of the faction's fighters (at least 2).
		public static void Trim(Settlement s, Map map)
		{
			if (!Is(s) || map == null) { return; }
			List<Pawn> fighters = map.mapPawns.SpawnedPawnsInFaction(s.Faction)
				.Where(p => !p.Dead && !p.IsPrisoner && (p.RaceProps.Humanlike || p.RaceProps.IsMechanoid)).ToList();
			int keep = Mathf.Max(2, Mathf.RoundToInt(fighters.Count * SettlementThreatsMod.Settings.outpostDefenderShare));
			int removed = 0;
			foreach (Pawn p in fighters.InRandomOrder().Skip(keep).ToList())
			{
				p.DeSpawn();
				Find.WorldPawns.PassToWorld(p, PawnDiscardDecideMode.Decide);
				removed++;
			}
			ThreatsComponent.Log($"outpost {s.LabelCap}: defenders {fighters.Count} -> {fighters.Count - removed}");
		}
	}
}
