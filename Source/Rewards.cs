using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace SettlementThreats
{
	// Rewards of a problem settlement besides its bigger stockpile (Patch_ProblemLoot): a trophy from the
	// destroyed battery or beacon, and wounded captives of another faction on the settlement map.
	public static class Rewards
	{
		public static List<Thing> Trophy(Faction f, IntVec3 pos, Map map)
		{
			var loot = new List<(ThingDef def, int count)>();
			TechLevel tech = f?.def.techLevel ?? TechLevel.Industrial;
			if (tech <= TechLevel.Medieval) { loot.Add((ThingDefOf.Gold, Rand.RangeInclusive(25, 50))); loot.Add((ThingDefOf.Silver, Rand.RangeInclusive(300, 600))); }
			else if (tech == TechLevel.Industrial) { loot.Add((ThingDefOf.ComponentIndustrial, Rand.RangeInclusive(5, 10))); loot.Add((ThingDefOf.Silver, Rand.RangeInclusive(300, 600))); }
			else if (tech == TechLevel.Spacer) { loot.Add((ThingDefOf.ComponentSpacer, Rand.RangeInclusive(2, 4))); loot.Add((ThingDefOf.ComponentIndustrial, Rand.RangeInclusive(5, 8))); }
			else { loot.Add((ThingDefOf.AIPersonaCore, 1)); loot.Add((ThingDefOf.ComponentSpacer, Rand.RangeInclusive(3, 5))); }
			var placed = new List<Thing>();
			foreach ((ThingDef def, int count) in loot)
			{
				if (def == null) { continue; }
				Thing t = ThingMaker.MakeThing(def);
				t.stackCount = Mathf.Min(count, def.stackLimit);
				if (GenPlace.TryPlaceThing(t, pos, map, ThingPlaceMode.Near)) { placed.Add(t); }
			}
			if (placed.Count > 0)
			{
				Messages.Message("ST_Trophies".Translate(string.Join(", ", placed.Select(t => t.LabelCap))), new LookTargets(placed), MessageTypeDefOf.PositiveEvent);
			}
			return placed;
		}

		// 2-3 wounded captives of another humanlike faction, downed near the center of the settlement map.
		// Rescue them (non-hostile faction: guests, goodwill when they go home) or capture them (prisoners to recruit).
		public static List<Pawn> SpawnCaptives(Settlement s, Map map)
		{
			var spawned = new List<Pawn>();
			List<Faction> others = Find.FactionManager.AllFactionsVisible
				.Where(f => f != s.Faction && !f.IsPlayer && !f.defeated && f.def.humanlikeFaction && !f.def.hidden).ToList();
			Faction from = others.Where(f => !f.HostileTo(Faction.OfPlayer)).RandomElementWithFallback() ?? others.RandomElementWithFallback();
			if (from == null) { ThreatsComponent.Log($"no other faction for captives on {s.LabelCap}"); return spawned; }
			PawnKindDef kind = from.def.basicMemberKind ?? from.RandomPawnKind();
			int n = Rand.RangeInclusive(2, 3);
			for (int i = 0; i < n; i++)
			{
				if (!CellFinder.TryFindRandomCellNear(map.Center, map, 15, c => c.Standable(map) && c.GetFirstPawn(map) == null && c.GetFirstBuilding(map) == null, out IntVec3 cell)) { ThreatsComponent.Log($"no free cell for captives on {s.LabelCap}"); break; }
				Pawn p = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, from, PawnGenerationContext.NonPlayer, forceGenerateNewPawn: true));
				p.equipment?.DestroyAllEquipment();
				GenSpawn.Spawn(p, cell, map);
				HealthUtility.DamageUntilDowned(p, allowBleedingWounds: false);
				spawned.Add(p);
			}
			if (spawned.Count > 0)
			{
				string how = from.HostileTo(Faction.OfPlayer) ? "ST_CaptureReward".Translate() : "ST_RescueReward".Translate(from.Name);
				var body = "ST_RewardBody".Translate(s.Faction.Name, spawned.Count, from.Name,
					string.Join(", ", spawned.Select(x => x.LabelShort)), how);
				Find.LetterStack.ReceiveLetter("ST_RewardTitle".Translate(s.LabelCap), body,
					LetterDefOf.PositiveEvent, new LookTargets(spawned));
			}
			ThreatsComponent.Log($"captives of {from.Name} on {s.LabelCap}: {spawned.Count}");
			return spawned;
		}
	}
}
