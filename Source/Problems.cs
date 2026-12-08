using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace SettlementThreats
{
	public static class Problems
	{
		public static string Describe(ProblemKind kind) => kind switch
		{
			ProblemKind.Battery => "its guns shell your colony from time to time.",
			ProblemKind.Beacon => "its psychic emitter weighs on the mood of your colonists while it stands.",
			ProblemKind.Lair => "its raiders come more often.",
			_ => "its warband is coming for your people.",
		};

		public static string Short(ProblemKind kind) => kind switch
		{
			ProblemKind.Battery => "battery",
			ProblemKind.Beacon => "psychic beacon",
			ProblemKind.Lair => "raider lair",
			_ => "cannibal warband",
		};

		public static ThingDef BuildingDef(ProblemKind kind) => kind switch
		{
			ProblemKind.Battery => DefOfs.ST_ProblemBattery,
			ProblemKind.Beacon => DefOfs.ST_ProblemBeacon,
			_ => null,
		};

		// Puts the problem building on the settlement's map, near the middle of the base, owned by the faction.
		public static Building SpawnBuilding(Problem p)
		{
			Settlement s = p.settlement;
			ThingDef def = BuildingDef(p.kind);
			Map map = s?.Map;
			if (def == null || map == null) { return null; }
			Building existing = map.listerBuildings.AllBuildingsNonColonistOfDef(def).FirstOrDefault();
			if (existing != null) { return existing; }
			foreach (IntVec3 c in GenRadial.RadialCellsAround(map.Center, 40f, true))
			{
				CellRect rect = GenAdj.OccupiedRect(c, Rot4.North, def.size);
				if (!rect.All(x => x.InBounds(map) && x.Standable(map) && x.GetEdifice(map) == null && x.GetFirstPawn(map) == null && x.GetFirstItem(map) == null)) { continue; }
				var b = (Building)ThingMaker.MakeThing(def);
				b.SetFaction(s.Faction);
				GenSpawn.Spawn(b, c, map);
				ThreatsComponent.Log($"{def.defName} spawned at {c} on {s.LabelCap}");
				return b;
			}
			ThreatsComponent.Log($"no room for {def.defName} on {s.LabelCap}");
			return null;
		}

		public static void OnStart(Problem p)
		{
			if (p.settlement?.HasMap == true) { SpawnBuilding(p); }
			if (p.kind == ProblemKind.Beacon && p.map != null && !p.map.gameConditionManager.ConditionIsActive(DefOfs.ST_HostileBeacon))
			{
				GameCondition c = GameConditionMaker.MakeConditionPermanent(DefOfs.ST_HostileBeacon);
				p.map.gameConditionManager.RegisterCondition(c);
			}
		}

		public static void OnEnd(Problem p)
		{
			if (p.kind == ProblemKind.Beacon && p.map != null && Find.Maps.Contains(p.map))
			{
				p.map.gameConditionManager.GetActiveCondition(DefOfs.ST_HostileBeacon)?.End();
			}
		}

		public static void Act(Problem p, int now)
		{
			Settings st = SettlementThreatsMod.Settings;
			switch (p.kind)
			{
				case ProblemKind.Battery:
					Shell(p);
					p.nextActionTick = now + Mathf.RoundToInt(st.batteryIntervalDays * Rand.Range(0.6f, 1.4f) * GenDate.TicksPerDay);
					break;
				case ProblemKind.Lair:
					Raid(p, st.lairPointsFactor, null);
					p.nextActionTick = now + Mathf.RoundToInt(st.lairIntervalDays * Rand.Range(0.6f, 1.4f) * GenDate.TicksPerDay);
					break;
				case ProblemKind.Cannibals:
					if (!p.raidDone && Raid(p, st.cannibalPointsFactor, RaidStrategyDefOf.ImmediateAttack)) { p.raidDone = true; }
					p.nextActionTick = p.raidDone ? int.MaxValue : now + GenDate.TicksPerHour * 6;
					break;
				default:
					p.nextActionTick = int.MaxValue;
					break;
			}
		}

		// Off-map fire: a short bombardment on a random colony building, scaled by the faction's tech level.
		public static bool Shell(Problem p)
		{
			Map map = p.map;
			Building target = map.listerBuildings.allBuildingsColonist.Where(b => b.Spawned).RandomElementWithFallback();
			if (target == null) { return false; }
			TechLevel tech = p.faction.def.techLevel;
			var b = (Bombardment)GenSpawn.Spawn(ThingDefOf.Bombardment, target.Position, map);
			if (tech <= TechLevel.Medieval)
			{
				b.impactAreaRadius = 10f; b.explosionRadiusRange = new FloatRange(1.5f, 2.5f); b.explosionCount = 4; b.bombIntervalTicks = 90;
			}
			else if (tech == TechLevel.Industrial)
			{
				b.impactAreaRadius = 12f; b.explosionRadiusRange = new FloatRange(2.5f, 3.5f); b.explosionCount = 8; b.bombIntervalTicks = 45;
			}
			else
			{
				b.impactAreaRadius = 14f; b.explosionRadiusRange = new FloatRange(3.5f, 5f); b.explosionCount = 12; b.bombIntervalTicks = 30;
			}
			b.randomFireRadius = 1;
			b.warmupTicks = 600;
			Find.LetterStack.ReceiveLetter($"Shelling from {p.settlement.LabelCap}", $"The guns of {p.settlement.LabelCap} ({p.faction.Name}) are firing at your colony. Take cover.", LetterDefOf.ThreatBig, new TargetInfo(target.Position, map), p.faction);
			return true;
		}

		public static bool Raid(Problem p, float pointsFactor, RaidStrategyDef strategy)
		{
			IncidentParms parms = StorytellerUtility.DefaultParmsNow(IncidentCategoryDefOf.ThreatBig, p.map);
			parms.faction = p.faction;
			parms.forced = true;
			parms.points = Mathf.Max(parms.points, StorytellerUtility.GlobalPointsMin()) * pointsFactor;
			if (strategy != null)
			{
				parms.raidStrategy = strategy;
				parms.raidNeverFleeIndividual = true;
			}
			parms.customLetterLabel = $"Raid from {p.settlement.LabelCap}";
			bool ok = IncidentDefOf.RaidEnemy.Worker.TryExecute(parms);
			ThreatsComponent.Log($"raid from {p.settlement.LabelCap}, points {parms.points:F0}, ok {ok}");
			return ok;
		}
	}
}
