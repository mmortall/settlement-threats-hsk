using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace SettlementThreats
{
	// Raid motives: a short coloured line at the end of a hostile raid letter that says why they came.
	// Texts are Keyed "HSK_RaidMotive_<Id>": {0} = raiding faction, {1} = colony name.
	// Ported from the owner's IncidentWorker_RaidMotive.cs (HSK.Watcher.Content.Incident).

	public class RaidContext
	{
		public Faction Faction;
		public Map Map;
		public bool IsSiege;
		public TechLevel Tech;
		public bool IsTribal => Tech <= TechLevel.Neolithic;
		public bool IsIndustrial => Tech >= TechLevel.Industrial;
		// Pirates by name, or a permanent enemy past the tribal age. Savage tribes are permanent
		// enemies too, but organ trade and slaving fit them badly.
		public bool IsPirate => Faction.def.defName.IndexOf("Pirate", StringComparison.OrdinalIgnoreCase) >= 0
			|| (Faction.def.permanentEnemy && Tech >= TechLevel.Industrial);
		public float Wealth;
		public int Colonists;
		public int Animals;
		public int Days;
		public bool HasColonyName;
	}

	public class RaidMotive
	{
		public string Id;
		public float Weight = 1f;
		public Func<RaidContext, bool> Condition;

		public string Key => "HSK_RaidMotive_" + Id;

		// Active language first, then English, so the other six languages still get motives.
		public bool TryGetRaw(out TaggedString raw)
		{
			raw = default;
			LoadedLanguage active = LanguageDatabase.activeLanguage, en = LanguageDatabase.defaultLanguage;
			return (active != null && active.TryGetTextFromKey(Key, out raw))
				|| (en != null && en != active && en.TryGetTextFromKey(Key, out raw));
		}
	}

	public static class RaidMotives
	{
		public const string MotiveColor = "#E0B060";
		public const string Marker = "<color=" + MotiveColor + ">";

		// Raids this mod starts itself already have a reason (tribute, contraband, inquisition).
		[ThreadStatic] private static int silent;

		public static bool IsSilent => silent > 0;

		public static bool Silent(Func<bool> raid)
		{
			silent++;
			try { return raid(); }
			finally { silent--; }
		}

		private static RaidMotive M(string id, float weight = 1f, Func<RaidContext, bool> cond = null) =>
			new RaidMotive { Id = id, Weight = weight, Condition = cond };

		private static bool Tribal(RaidContext c) => c.IsTribal;
		private static bool Industrial(RaidContext c) => c.IsIndustrial;
		private static bool Pirate(RaidContext c) => c.IsPirate;
		private static bool NotPirate(RaidContext c) => !c.IsPirate;
		private static bool Siege(RaidContext c) => c.IsSiege;
		private static bool PirateOrIndustrial(RaidContext c) => c.IsPirate || c.IsIndustrial;

		public static readonly List<RaidMotive> All = new List<RaidMotive>
		{
			// Land and territory (14)
			M("NewBase", 1.5f),
			M("TradeRoute", 1.2f, Industrial),
			M("Outpost", 1.5f, Siege),
			M("Resources", 1.2f),
			M("FertileSoil", 1.2f, Tribal),
			M("HuntingGround", 1f, Tribal),
			M("Wreckage", 0.8f),
			M("WaterSource", 1f),
			M("AncestralGraves", 0.8f, Tribal),
			M("MountainPass", 1f, Industrial),
			M("Fortress", 0.9f, Siege),
			M("GeothermalVent", 0.7f, Industrial),
			M("Border", 0.8f, NotPirate),
			M("LandingSite", 0.7f, Industrial),

			// Greed (16)
			M("RumoredWealth", 1.8f, c => c.Wealth > 40000f),
			M("Slavers", 1.5f, c => c.IsPirate && c.Colonists >= 4),
			M("Livestock", 1.3f, c => c.Animals >= 6),
			M("Famine", 1.2f, NotPirate),
			M("TechRumor", 1.2f, c => c.IsIndustrial && c.Wealth > 25000f),
			M("MedicineStock", 1f, Industrial),
			M("Silver", 1f),
			M("Components", 0.9f, Industrial),
			M("Artifacts", 0.8f, c => c.Wealth > 30000f),
			M("Organs", 1f, Pirate),
			M("FoodStock", 1f, c => c.Colonists >= 8),
			M("Hides", 0.8f, Tribal),
			M("Weapons", 1f, PirateOrIndustrial),
			M("Gold", 0.7f, c => c.Wealth > 60000f),
			M("Ransom", 1f, c => c.IsPirate && c.Colonists >= 3),
			M("Harvest", 1f),

			// Revenge and honour (14)
			M("Vengeance", 1.8f),
			M("Bounty", 1.2f, Industrial),
			M("Contract", 1f, Industrial),
			M("Insult", 0.9f),
			M("RefusedTrade", 0.9f, NotPirate),
			M("Fugitive", 0.8f),
			M("StolenGoods", 0.9f),
			M("BrokenOath", 0.8f),
			M("DuelChallenge", 0.7f, Tribal),
			M("BloodFeud", 0.8f, Tribal),
			M("CaravanClash", 0.9f),
			M("Defector", 0.8f),
			M("PrisonerKin", 0.9f),
			M("Debt", 0.8f, Industrial),

			// Faith and superstition (12)
			M("Prophecy", 1.2f, Tribal),
			M("Plague", 0.9f, Tribal),
			M("RiteOfPassage", 1f, Tribal),
			M("Eclipse", 0.8f, Tribal),
			M("Sacrifice", 0.7f, Tribal),
			M("HolyGround", 0.8f, Tribal),
			M("Heresy", 0.8f, Industrial),
			M("Cult", 0.7f, Industrial),
			M("WorldEnd", 0.6f, Industrial),
			M("Totem", 0.8f, Tribal),
			M("SacredBeast", 0.7f, Tribal),
			M("AncientWrath", 0.7f, Tribal),

			// Weakness and chance (12)
			M("WeakColony", 1.6f, c => c.Colonists <= 4),
			M("PowerVacuum", 0.8f),
			M("NoWalls", 0.6f),
			M("FreshColony", 1f, c => c.Days < 30),
			M("SickRumor", 0.7f),
			M("DeadLeader", 0.6f),
			M("FewGuards", 0.9f, c => c.Colonists <= 6),
			M("RichAndWeak", 1f, c => c.Wealth > 20000f && c.Colonists <= 6),
			M("TooQuiet", 0.8f, c => c.Days >= 300),
			M("BattleRumor", 0.8f),
			M("Distracted", 0.6f),
			M("Isolated", 0.7f),

			// Politics and orders (12)
			M("Warlord", 1f, Pirate),
			M("Tribute", 1f, NotPirate),
			M("Conscription", 0.8f, Industrial),
			M("CivilWar", 0.7f, Industrial),
			M("ProxyWar", 0.8f, Industrial),
			M("Rivalry", 0.8f, NotPirate),
			M("Propaganda", 0.7f, Industrial),
			M("NewChief", 0.9f, Tribal),
			M("Mercenaries", 0.8f, Pirate),
			M("OldMap", 0.7f, Industrial),
			M("Registry", 0.7f, Industrial),
			M("Embargo", 0.7f, Industrial),

			// Disaster and survival (10)
			M("Drought", 1f),
			M("Flood", 0.8f),
			M("HarshWinter", 0.8f),
			M("Wildfire", 0.8f),
			M("Fallout", 0.7f, Industrial),
			M("Swarm", 0.8f),
			M("MechRaid", 0.8f),
			M("Shipwreck", 0.7f, Industrial),
			M("Exiled", 0.8f),
			M("PoisonedWells", 0.8f),

			// Odd and personal (10)
			M("Mistake", 0.5f),
			M("Bet", 0.5f),
			M("Boredom", 0.6f, Pirate),
			M("Fame", 0.7f),
			M("Madness", 0.5f),
			M("WeddingFeast", 0.5f, Tribal),
			M("TreasureMap", 0.6f),
			M("Psychoid", 0.8f, Pirate),
			M("Trophy", 0.6f, Pirate),
			M("Training", 0.6f, Industrial),
		};

		public static RaidContext ContextFor(IncidentParms parms)
		{
			Faction faction = parms?.faction;
			if (faction?.def == null || !faction.def.humanlikeFaction || faction.IsPlayer || !faction.HostileTo(Faction.OfPlayer))
				return null; // mechanoids, insects and friends get no motive
			Map map = parms.target as Map;
			return new RaidContext
			{
				Faction = faction,
				Map = map,
				IsSiege = parms.raidStrategy != null && string.Equals(parms.raidStrategy.defName, "Siege", StringComparison.OrdinalIgnoreCase),
				Tech = faction.def.techLevel,
				Wealth = map?.wealthWatcher?.WealthTotal ?? 0f,
				Colonists = map?.mapPawns.FreeColonistsCount ?? 0,
				Animals = map?.mapPawns.SpawnedColonyAnimals.Count ?? 0,
				Days = GenDate.DaysPassed,
				HasColonyName = Faction.OfPlayer.HasName && !Faction.OfPlayer.Name.NullOrEmpty(),
			};
		}

		public static string PickText(IncidentParms parms)
		{
			RaidContext ctx = ContextFor(parms);
			if (ctx == null) return null;
			var pool = new List<(RaidMotive m, TaggedString raw)>();
			foreach (RaidMotive m in All)
			{
				if (m.Condition != null && !m.Condition(ctx)) continue;
				if (!m.TryGetRaw(out TaggedString raw) || raw.NullOrEmpty()) continue;
				// Without a colony name, skip texts that need one instead of printing an empty slot.
				if (!ctx.HasColonyName && raw.RawText.Contains("{1}")) continue;
				pool.Add((m, raw));
			}
			if (!pool.TryRandomElementByWeight(p => p.m.Weight, out var pick)) return null;
			return pick.raw.Formatted(ctx.Faction.Name, Faction.OfPlayer.Name ?? "").Resolve();
		}

		// Called from every patched GetLetterText. The marker check also covers an override that
		// calls base: the inner call adds the line, the outer one sees it and stays quiet.
		public static void Postfix(ref string __result, IncidentParms __0)
		{
			try
			{
				if (silent > 0 || __0 == null || __result == null) return;
				if (!(SettlementThreatsMod.Settings?.raidMotivesEnabled ?? true)) return;
				if (__result.Contains(Marker)) return;
				string motive = PickText(__0);
				if (!motive.NullOrEmpty())
				{
					__result = __result + "\n\n" + Marker + motive + "</color>";
					ThreatsComponent.Log($"raid motive for {__0.faction?.Name}: {motive}");
				}
			}
			catch (Exception e)
			{
				Log.ErrorOnce("[SettlementThreats] raid motive failed: " + e, 0x5E7A11);
			}
		}

		public static int Patched;

		public static void Patch(Harmony harmony)
		{
			var postfix = new HarmonyMethod(typeof(RaidMotives).GetMethod(nameof(Postfix), BindingFlags.Static | BindingFlags.Public));
			var types = new List<Type> { typeof(IncidentWorker_Raid) };
			types.AddRange(typeof(IncidentWorker_Raid).AllSubclassesNonAbstract());
			const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
			foreach (Type type in types.Distinct())
			{
				foreach (MethodInfo original in type.GetMethods(flags))
				{
					if (original.Name != "GetLetterText" || original.ReturnType != typeof(string) || original.IsAbstract) continue;
					ParameterInfo[] ps = original.GetParameters();
					if (ps.Length == 0 || ps[0].ParameterType != typeof(IncidentParms)) continue;
					try { harmony.Patch(original, postfix: postfix); Patched++; }
					catch (Exception e) { Log.Error($"[SettlementThreats] cannot patch {type.FullName}.{original.Name}: {e}"); }
				}
			}
			if (Patched == 0) Log.Warning("[SettlementThreats] no raid GetLetterText found, raid motives are off.");
		}
	}

	// Subclasses of IncidentWorker_Raid from other mods exist only after all assemblies load.
	[StaticConstructorOnStartup]
	public static class RaidMotivePatcher
	{
		static RaidMotivePatcher()
		{
			try { RaidMotives.Patch(new Harmony("rimmodding.settlementthreats.motives")); }
			catch (Exception e) { Log.Error("[SettlementThreats] raid motive patch failed: " + e); }
		}
	}
}
