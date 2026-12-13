using System;
using System.Collections.Generic;
using HarmonyLib;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace SettlementThreats
{
	public enum CrusadeReason
	{
		Heresy,      // the colony's faith (Ideology conflict, or no other reason): penance in silver
		Witch,       // a colonist with a psylink (Royalty)
		BloodWitch,  // a sanguophage or other hemogenic colonist (Biotech)
		Mechanitor,  // a colonist with a mechlink (Biotech)
	}

	// Why a crusade marches, and what it takes to turn it back: the named colonist to burn, or penance.
	public static class CrusadeReasons
	{
		public static CrusadeReason? ReasonOf(Pawn p)
		{
			if (p == null || p.Dead) { return null; }
			if (ModsConfig.RoyaltyActive && p.HasPsylink) { return CrusadeReason.Witch; }
			if (ModsConfig.BiotechActive && p.genes != null)
			{
				GeneDef hemogenic = DefDatabase<GeneDef>.GetNamedSilentFail("Hemogenic");
				if (p.genes.Xenotype?.defName == "Sanguophage" || (hemogenic != null && p.genes.HasActiveGene(hemogenic))) { return CrusadeReason.BloodWitch; }
				if (MechanitorUtility.IsMechanitor(p)) { return CrusadeReason.Mechanitor; }
			}
			return null;
		}

		// A colonist that gives the crusade a reason, picked at random among those found; else heresy.
		public static CrusadeReason Pick(Map home, out Pawn target)
		{
			target = null;
			List<Pawn> found = home?.mapPawns.FreeColonistsSpawned.Where(p => ReasonOf(p) != null).ToList() ?? new List<Pawn>();
			if (found.Count == 0) { return CrusadeReason.Heresy; }
			target = found.RandomElement();
			return ReasonOf(target).Value;
		}

		public static int Penance(Map home)
		{
			Settings st = SettlementThreatsMod.Settings;
			return Mathf.Clamp(Candidates.Tribute(home) * 2, st.tributeMin * 2, st.tributeMax * 2);
		}

		public static string Title(CrusadeReason r) => r switch
		{
			CrusadeReason.Witch => "ST_CrusadeTitleWitch".Translate(),
			CrusadeReason.BloodWitch => "ST_CrusadeTitleBlood".Translate(),
			CrusadeReason.Mechanitor => "ST_CrusadeTitleMech".Translate(),
			_ => "ST_CrusadeTitle".Translate(),
		};

		public static string Accusation(CrusadeReason r, Pawn target) => r switch
		{
			CrusadeReason.Witch => "ST_CrusadeWitch".Translate(target.LabelShort),
			CrusadeReason.BloodWitch => "ST_CrusadeBlood".Translate(target.LabelShort),
			CrusadeReason.Mechanitor => "ST_CrusadeMech".Translate(target.LabelShort),
			_ => "",
		};

		// The crusaders burn the colonist they came for: gone from the map, dead, with a letter.
		public static void Burn(Pawn victim, Faction by)
		{
			if (victim == null || victim.Dead) { return; }
			if (victim.Spawned) { victim.DeSpawn(); }
			if (!Find.WorldPawns.Contains(victim)) { Find.WorldPawns.PassToWorld(victim); }
			victim.Kill(null);
			Find.LetterStack.ReceiveLetter("ST_BurnedTitle".Translate(victim.LabelShort), "ST_BurnedBody".Translate(by.Name, victim.LabelShort), LetterDefOf.Death, null, by);
		}

		// Combat Extended: a gun made after spawn starts with an empty magazine. Fill it, if CE is there.
		// Also puts two more magazines of the same ammo in the pawn's inventory, so a launcher is not empty after one load.
		private static void LoadCeAmmo(ThingWithComps w, Pawn holder)
		{
			ThingComp ammo = w.AllComps.FirstOrDefault(c => c.GetType().Name == "CompAmmoUser");
			if (ammo == null) { return; }
			try
			{
				AccessTools.GetDeclaredMethods(ammo.GetType()).FirstOrDefault(m => m.Name == "ResetAmmoCount" && m.GetParameters().Length == 1)?.Invoke(ammo, new object[] { null });
				var type = ammo.GetType();
				ThingDef ammoDef = AccessTools.Property(type, "CurrentAmmo")?.GetValue(ammo) as ThingDef;
				object mag = AccessTools.Property(type, "MagSize")?.GetValue(ammo);
				int count = Mathf.Max(1, mag is int m ? m : 1) * 2;
				if (ammoDef != null && holder?.inventory != null)
				{
					Thing spare = ThingMaker.MakeThing(ammoDef);
					spare.stackCount = Mathf.Min(count, Mathf.Max(1, ammoDef.stackLimit));
					holder.inventory.innerContainer.TryAdd(spare);
				}
			}
			catch (Exception e) { ThreatsComponent.Log("CE ammo setup failed: " + e.Message); }
		}

		// Part of the leader's raiders get incendiary weapons: molotovs, or an incendiary launcher where the tech allows.
		public static int ArmWithFire(IEnumerable<Pawn> raiders, TechLevel tech)
		{
			ThingDef molotov = DefDatabase<ThingDef>.GetNamedSilentFail("Weapon_GrenadeMolotov");
			ThingDef launcher = DefDatabase<ThingDef>.GetNamedSilentFail("Gun_IncendiaryLauncher");
			int armed = 0;
			// About a third get fire, and at least one when anyone can fight.
			List<Pawn> able = raiders.Where(p => p.equipment != null && !p.WorkTagIsDisabled(WorkTags.Violent)).ToList();
			Pawn sure = able.RandomElementWithFallback();
			foreach (Pawn p in able)
			{
				if (p != sure && !Rand.Chance(0.35f)) { continue; }
				ThingDef def = tech >= TechLevel.Industrial && launcher != null && Rand.Chance(0.4f) ? launcher : molotov;
				if (def == null) { continue; }
				p.equipment.DestroyAllEquipment();
				var w = (ThingWithComps)ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
				p.equipment.AddEquipment(w);
				LoadCeAmmo(w, p);
				armed++;
			}
			return armed;
		}
	}

	// Incendiary barrage that opens a crusade's assault: flame explosions around a colony building.
	public class FireBarrage : Thing
	{
		public int shots = 10;
		public int intervalTicks = 40;
		public float radius = 10f;
		public Faction by;
		private int nextTick;

		public override void SpawnSetup(Map map, bool respawningAfterLoad)
		{
			base.SpawnSetup(map, respawningAfterLoad);
			if (!respawningAfterLoad) { nextTick = Find.TickManager.TicksGame + 300; }
		}

		protected override void Tick()
		{
			base.Tick();
			if (shots <= 0) { Destroy(); return; }
			if (Find.TickManager.TicksGame < nextTick) { return; }
			nextTick = Find.TickManager.TicksGame + intervalTicks;
			IntVec3 c = (Position.ToVector3Shifted() + Rand.InsideUnitCircleVec3 * radius).ToIntVec3();
			if (c.InBounds(Map)) { GenExplosion.DoExplosion(c, Map, Rand.Range(1.9f, 2.9f), DamageDefOf.Flame, null); }
			if (--shots <= 0) { Destroy(); }
		}

		public override void ExposeData()
		{
			base.ExposeData();
			Scribe_Values.Look(ref shots, "shots");
			Scribe_Values.Look(ref intervalTicks, "intervalTicks");
			Scribe_Values.Look(ref radius, "radius");
			Scribe_Values.Look(ref nextTick, "nextTick");
			Scribe_References.Look(ref by, "by");
		}

		public static FireBarrage Start(Map map, Faction by, TechLevel tech)
		{
			Building target = map.listerBuildings.allBuildingsColonist.Where(b => b.Spawned).RandomElementWithFallback();
			if (target == null || DefOfs.ST_FireBarrage == null) { ThreatsComponent.Log($"fire barrage by {by?.Name} skipped: colony building {target != null}, def {DefOfs.ST_FireBarrage != null}"); return null; }
			var b = (FireBarrage)ThingMaker.MakeThing(DefOfs.ST_FireBarrage);
			b.by = by;
			b.shots = tech <= TechLevel.Medieval ? 8 : tech == TechLevel.Industrial ? 12 : 16;
			GenSpawn.Spawn(b, target.Position, map);
			return b;
		}
	}

	// The crusade's herald: hand over the colonist they came for, or do penance (heresy), and the army turns back.
	public class ChoiceLetter_Crusade : ChoiceLetter
	{
		public CrusadeArmy army;

		public override IEnumerable<DiaOption> Choices
		{
			get
			{
				if (ArchivedOnly || army == null || army.Destroyed || army.arrived)
				{
					yield return Option_Close;
					yield break;
				}
				CrusadeArmy a = army;
				if (a.reason != CrusadeReason.Heresy && a.accused != null && !a.accused.Dead)
				{
					var give = new DiaOption("ST_CrusadeGiveUp".Translate(a.accused.LabelShort))
					{
						action = () => { a.HandOverAccused(); Find.LetterStack.RemoveLetter(this); },
						resolveTree = true,
					};
					if (!a.CanHandOverAccused) { give.Disable("ST_CrusadeAccusedAway".Translate(a.accused.LabelShort)); }
					yield return give;
				}
				Map map = a.target;
				var pay = new DiaOption("ST_CrusadePenance".Translate(a.penance))
				{
					action = () => { a.PayPenance(); Find.LetterStack.RemoveLetter(this); },
					resolveTree = true,
				};
				if (map == null || Candidates.SilverOn(map) < a.penance) { pay.Disable("ST_NeedMapSilver".Translate(a.penance)); }
				yield return pay;
				yield return new DiaOption("ST_CrusadeDefy".Translate()) { action = () => Find.LetterStack.RemoveLetter(this), resolveTree = true };
				yield return Option_Postpone;
			}
		}

		public override void ExposeData()
		{
			base.ExposeData();
			Scribe_References.Look(ref army, "army");
		}
	}
}
