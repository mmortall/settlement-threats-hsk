using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace SettlementThreats
{
	// What a shell of this mod's shelling does on impact. The vanilla Bombardment ignores overhead mountain, and Combat Extended
	// hardcodes 546 damage per explosion, so one shelling could level a base dug into a mountain. Here a shell does a third of
	// that, and a shell that lands on overhead mountain does not explode inside: it shakes the base like an earthquake.
	// Bombardments of the game and of other mods are left alone.
	public static class Shelling
	{
		public const float DamageFactor = 1f / 3f;
		private const int CeDamage = 546;
		private const float CePenetration = 180f;
		private const int JoltBuildings = 4;
		private const int RumbleGapTicks = 2500;
		private static readonly IntRange JoltDamage = new IntRange(8, 16);
		private static readonly IntRange RubbleDamage = new IntRange(2, 5);
		private static int lastRumbleTick = -99999;

		// Marks the bombardment as ours and sets its shells. A shell falls for 60 ticks and the strike ends after interval x count,
		// so a shorter interval would lose the last shell in the air.
		public static void Prepare(Bombardment b)
		{
			b.weaponDef = DefOfs.ST_ProblemBattery;
			b.explosionCount = Rand.RangeInclusive(1, 2);
			b.bombIntervalTicks = 120;
		}

		// The second case is a shelling saved by 0.4.2 or older, before the mark: no owner, and the fire radius of 1 that only this mod sets.
		public static bool IsOurs(Bombardment b) =>
			b.weaponDef == DefOfs.ST_ProblemBattery || (b.weaponDef == null && b.instigator == null && b.randomFireRadius == 1);

		public static bool UnderMountain(IntVec3 c, Map map) => c.InBounds(map) && (c.GetRoof(map)?.isThickRoof ?? false);

		public static int Damage => Mathf.RoundToInt((CombatExtended ? CeDamage : DamageDefOf.Bomb.defaultDamage) * DamageFactor);
		public static float Penetration => CombatExtended ? CePenetration * DamageFactor : -1f;
		private static bool CombatExtended => ModsConfig.IsActive("CETeam.CombatExtended");

		public static void Impact(Bombardment b, IntVec3 cell)
		{
			bool old = b.weaponDef == null;
			Hit(b, cell);
			if (old && !b.Destroyed) { b.Destroy(); } // saved by an older version with up to 12 shells: one is enough
		}

		private static void Hit(Bombardment b, IntVec3 cell)
		{
			Map map = b.Map;
			float radius = b.explosionRadiusRange.RandomInRange;
			if (UnderMountain(cell, map)) { Quake(cell, map, radius); return; }
			// A hit outside must not reach the rooms under the mountain next to it.
			List<Thing> sheltered = GenRadial.RadialCellsAround(cell, radius + 1f, true).Where(c => UnderMountain(c, map))
				.SelectMany(c => c.GetThingList(map)).Distinct().ToList();
			GenExplosion.DoExplosion(cell, map, radius, DamageDefOf.Bomb, b.instigator, Damage, Penetration, projectile: b.def, ignoredThings: sheltered);
			ThreatsComponent.Log($"shell at {cell}: explosion radius {radius:F1}, damage {Damage}, sheltered things {sheltered.Count}");
		}

		private static void Quake(IntVec3 cell, Map map, float radius)
		{
			if (map == Find.CurrentMap)
			{
				Find.CameraDriver.shaker.DoShake(0.04f * radius, 50);
				int now = Find.TickManager.TicksGame;
				SoundDef rumble = DefDatabase<SoundDef>.GetNamedSilentFail("EqEvent"); // the HSK earthquake
				if (rumble != null && Math.Abs(now - lastRumbleTick) > RumbleGapTicks) { lastRumbleTick = now; rumble.PlayOneShotOnCamera(); }
			}
			SoundDefOf.Roof_Collapse.PlayOneShot(new TargetInfo(cell, map));

			List<IntVec3> cells = GenRadial.RadialCellsAround(cell, radius + 3f, true).Where(c => UnderMountain(c, map)).ToList();
			foreach (IntVec3 c in cells.Where(c => !c.Impassable(map)).InRandomOrder().Take(6).ToList())
			{
				FleckMaker.ThrowDustPuff(c, map, 1.5f);
				if (Rand.Chance(0.3f)) { FilthMaker.TryMakeFilth(c, map, ThingDefOf.Filth_RubbleRock); }
			}

			// Cracks only: never enough to destroy anything.
			List<Building> jolted = cells.SelectMany(c => c.GetThingList(map)).OfType<Building>().Distinct()
				.Where(x => x.Faction == Faction.OfPlayer && x.def.useHitPoints && x.HitPoints > JoltDamage.max * 3).InRandomOrder().Take(JoltBuildings).ToList();
			foreach (Building x in jolted)
			{
				DamageDef bomb = DamageDefOf.Bomb;
				float factor = bomb.buildingDamageFactor * (x.def.passability == Traversability.Impassable ? bomb.buildingDamageFactorImpassable : bomb.buildingDamageFactorPassable);
				x.TakeDamage(new DamageInfo(bomb, Mathf.Max(1f, JoltDamage.RandomInRange / Mathf.Max(factor, 0.1f))));
			}

			int hurt = 0;
			foreach (Pawn p in cells.SelectMany(c => c.GetThingList(map)).OfType<Pawn>().Distinct().ToList())
			{
				p.stances?.stagger?.StaggerFor(95);
				if (p.RaceProps.IsFlesh && Rand.Chance(0.1f)) { p.TakeDamage(new DamageInfo(DamageDefOf.Blunt, RubbleDamage.RandomInRange)); hurt++; }
			}
			ThreatsComponent.Log($"shell at {cell}: overhead mountain, tremor radius {radius + 3f:F1}, buildings jolted {jolted.Count}, pawns hurt {hurt}");
		}
	}

	[HarmonyPatch(typeof(Bombardment), "TryDoExplosion")]
	public static class Patch_Bombardment_TryDoExplosion
	{
		public static bool Prefix(Bombardment __instance, Bombardment.BombardmentProjectile proj)
		{
			if (!Shelling.IsOurs(__instance)) { return true; }
			if (__instance.Destroyed) { return false; } // shells still in the air after an old strike was cut short
			foreach (Thing t in __instance.Map.listerThings.ThingsInGroup(ThingRequestGroup.ProjectileInterceptor).ToList())
			{
				if (t.TryGetComp<CompProjectileInterceptor>().CheckBombardmentIntercept(__instance, proj)) { return false; }
			}
			Shelling.Impact(__instance, proj.targetCell);
			return false;
		}
	}
}
