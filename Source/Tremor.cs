using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace SettlementThreats
{
	// The earthquake a shell causes when it lands on overhead mountain. Modelled on the HSK earthquake (SK.Events.Ticker_EQcounter):
	// the same shaking, sound, messages, jolt damage and injuries. The HSK class itself is not used: its strength is random up to 9,
	// it is rolled again after a load, it may start a second full earthquake, and it burns about a fifth of the power grid.
	public class Tremor : Thing
	{
		public static readonly FloatRange Magnitude = new FloatRange(1f, 4f);
		public static readonly FloatRange Minutes = new FloatRange(5f, 20f);
		private const float TicksPerMinute = GenDate.TicksPerHour / 60f;
		private const int MaxBuildings = 10;

		public float magnitude;
		public int ticksLeft;
		public int nextJolt = 60;
		public int nextSpark;
		public int nextInjury;
		private int damaged, destroyed, sparks, hurt;

		private float Multiplier => (magnitude * 0.1f + 1f) * 1.5f;

		// One earthquake at a time: a second shell adds its time to the running one and keeps the stronger magnitude.
		public static Tremor Start(Map map, IntVec3 cell)
		{
			float magnitude = Mathf.Round(Magnitude.RandomInRange * 10f) / 10f;
			int ticks = Mathf.RoundToInt(Minutes.RandomInRange * TicksPerMinute);
			var t = (Tremor)map.listerThings.ThingsOfDef(DefOfs.ST_Tremor).FirstOrDefault();
			if (t != null)
			{
				t.magnitude = Mathf.Max(t.magnitude, magnitude);
				t.ticksLeft = Mathf.Min(t.ticksLeft + ticks, Mathf.RoundToInt(Minutes.max * TicksPerMinute));
				ThreatsComponent.Log($"earthquake goes on: magnitude {t.magnitude:F1}, {t.ticksLeft} ticks left");
				return t;
			}
			t = (Tremor)ThingMaker.MakeThing(DefOfs.ST_Tremor);
			t.magnitude = magnitude;
			t.ticksLeft = ticks;
			t.nextSpark = Mathf.RoundToInt(ticks * Rand.Range(0.3f, 0.6f));
			t.nextInjury = Mathf.RoundToInt(ticks * Rand.Range(0.3f, 0.6f));
			GenSpawn.Spawn(t, cell, map);
			ThreatsComponent.Log($"earthquake starts at {cell}: magnitude {magnitude:F1}, {ticks} ticks");
			if ("DescEQ".CanTranslate()) { Messages.Message("DescEQ".Translate(), new TargetInfo(cell, map), MessageTypeDefOf.ThreatBig); }
			Find.TickManager.slower.SignalForceNormalSpeedShort();
			if (map == Find.CurrentMap) { DefDatabase<SoundDef>.GetNamedSilentFail("EqEvent")?.PlayOneShotOnCamera(); }
			return t;
		}

		protected override void Tick()
		{
			base.Tick();
			if (Map == Find.CurrentMap) { Find.CameraDriver.shaker.DoShake(10000f); } // clamped to the player's shake setting
			if (--nextJolt <= 0) { nextJolt = Interval(70, 90); Jolt(); }
			if (--nextSpark <= 0) { nextSpark = Interval(270, 280); Spark(); }
			if (--nextInjury <= 0) { nextInjury = Interval(270, 280); Injure(); }
			if (--ticksLeft <= 0) { End(); }
		}

		private int Interval(int min, int max) => Mathf.RoundToInt(Rand.Range(min, max) * 5f / magnitude);

		private IEnumerable<Building> Buildings => Map.listerBuildings.allBuildingsColonist.Where(b => b.Spawned && b.def.useHitPoints);

		private void Jolt()
		{
			List<Building> all = Buildings.Where(b => b.HitPoints > 30 && b.Position.Roofed(Map)).ToList();
			int count = Mathf.Min(MaxBuildings, Mathf.CeilToInt(all.Count * Multiplier / 7f));
			foreach (Building b in all.InRandomOrder().Take(count).ToList())
			{
				if (b.Destroyed) { continue; }
				IntVec3 at = b.Position;
				b.TakeDamage(new DamageInfo(DamageDefOf.Bomb, Mathf.RoundToInt(Rand.Range(5f, 7f) * Multiplier)));
				FleckMaker.ThrowDustPuff(at, Map, 1.5f);
				damaged++;
				if (b.Destroyed) { destroyed++; }
			}
		}

		// Torn wiring: one or two short fires, not a share of the whole grid.
		private void Spark()
		{
			foreach (Building b in Buildings.Where(b => b.TransmitsPowerNow && b.Position.Roofed(Map) && !Immune(b.def)).InRandomOrder().Take(magnitude >= 2.5f ? 2 : 1).ToList())
			{
				GenExplosion.DoExplosion(b.Position, Map, 1.9f, DamageDefOf.Flame, null);
				sparks++;
			}
		}

		private static bool Immune(ThingDef def)
		{
			if (def.defName.Contains("Moving")) { return true; }
			DefModExtension e = def.modExtensions?.FirstOrDefault(x => x.GetType().Name == "EarthquakeExtension");
			return e != null && Traverse.Create(e).Field("immunityToDamage").GetValue<bool>();
		}

		private void Injure()
		{
			Pawn p = Map.mapPawns.FreeColonistsAndPrisonersSpawned.Where(x => x.RaceProps.IsFlesh && x.Position.Roofed(Map)).RandomElementWithFallback();
			if (p == null) { return; }
			hurt++;
			for (int i = Rand.RangeInclusive(1, 3); i > 0 && !p.Dead; i--)
			{
				var d = new DamageInfo(Rand.Chance(0.2f) ? DamageDefOf.Crush : DamageDefOf.Scratch, Rand.RangeInclusive(2, 6));
				d.SetBodyRegion(Rand.Chance(0.25f) ? BodyPartHeight.Middle : BodyPartHeight.Top, BodyPartDepth.Outside);
				p.TakeDamage(d);
			}
		}

		private void End()
		{
			ThreatsComponent.Log($"earthquake ends: magnitude {magnitude:F1}, buildings hit {damaged}, destroyed {destroyed}, fires started {sparks}, people hurt {hurt}");
			if ("LabelEQ".CanTranslate())
			{
				Find.LetterStack.ReceiveLetter("LabelEQ".Translate(), "EQMessLow".Translate() + "EQRichterScale".Translate() + magnitude.ToString("F1"), LetterDefOf.NegativeEvent, new TargetInfo(Position, Map));
			}
			Destroy();
		}

		public override void ExposeData()
		{
			base.ExposeData();
			Scribe_Values.Look(ref magnitude, "magnitude", 1f);
			Scribe_Values.Look(ref ticksLeft, "ticksLeft");
			Scribe_Values.Look(ref nextJolt, "nextJolt");
			Scribe_Values.Look(ref nextSpark, "nextSpark");
			Scribe_Values.Look(ref nextInjury, "nextInjury");
		}
	}
}
