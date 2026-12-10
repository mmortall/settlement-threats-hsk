using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace SettlementThreats
{
	public class SettlementThreatsMod : Mod
	{
		public static Settings Settings;

		public SettlementThreatsMod(ModContentPack content) : base(content)
		{
			Settings = GetSettings<Settings>();
			string infoVersion = typeof(SettlementThreatsMod).Assembly
				.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
				?.InformationalVersion ?? "dev";
			string modVersion = content?.ModMetaData?.ModVersion ?? "unknown";
			Log.Message($"[SettlementThreats] Loaded modVersion={modVersion} build={infoVersion}");
			new Harmony("rimmodding.settlementthreats").PatchAll(typeof(SettlementThreatsMod).Assembly);
		}

		public override string SettingsCategory() => "Settlement Threats";

		public override void DoSettingsWindowContents(Rect inRect)
		{
			Settings s = Settings;
			var l = new Listing_Standard();
			l.ColumnWidth = (inRect.width - 34f) / 2f;
			l.Begin(inRect);
			l.CheckboxLabeled("Tribute demands and problem settlements", ref s.threatsEnabled);
			l.Label($"Not before day {s.minDaysPassed:F0} since settling (a year is 60 days)");
			s.minDaysPassed = l.Slider(s.minDaysPassed, 0f, 300f);
			l.Label($"Not below colony wealth {s.minWealth:F0}");
			s.minWealth = l.Slider(s.minWealth, 0f, 1000000f);
			l.Label($"Days between demands, at least: {s.cooldownDays:F0}");
			s.cooldownDays = l.Slider(s.cooldownDays, 5f, 240f);
			l.Label($"Mean days until a demand once allowed: {s.mtbDays:F0}");
			s.mtbDays = l.Slider(s.mtbDays, 1f, 120f);
			l.Label($"Candidate settlements within {s.maxTiles:F0} world tiles");
			s.maxTiles = l.Slider(s.maxTiles, 5f, 60f);
			l.Label($"and at most {s.maxTravelDays:F1} days of caravan travel");
			s.maxTravelDays = l.Slider(s.maxTravelDays, 0.5f, 10f);
			l.Label($"Tribute = colony wealth x {s.tributeFactor:P1} ({s.tributeMin}-{s.tributeMax} silver); paying later costs x {s.latePayFactor:F1}");
			s.tributeFactor = l.Slider(s.tributeFactor, 0.005f, 0.1f);
			s.latePayFactor = l.Slider(s.latePayFactor, 1f, 3f);
			l.NewColumn();
			l.Label($"Problem lasts {s.problemDays:F0} days");
			s.problemDays = l.Slider(s.problemDays, 5f, 120f);
			l.Label($"Battery fires every {s.batteryIntervalDays:F1} days; lair raids every {s.lairIntervalDays:F1} days");
			s.batteryIntervalDays = l.Slider(s.batteryIntervalDays, 0.5f, 15f);
			s.lairIntervalDays = l.Slider(s.lairIntervalDays, 1f, 30f);
			l.Label($"Lair raid points x {s.lairPointsFactor:F1}; cannibal raid points x {s.cannibalPointsFactor:F1}");
			s.lairPointsFactor = l.Slider(s.lairPointsFactor, 0.3f, 3f);
			s.cannibalPointsFactor = l.Slider(s.cannibalPointsFactor, 1f, 5f);
			l.Label($"Cannibal threat only with at least {s.cannibalMinColonists} colonists");
			s.cannibalMinColonists = Mathf.RoundToInt(l.Slider(s.cannibalMinColonists, 2f, 20f));
			l.Label($"Cannibals eat a captive after {s.captiveDays:F0} days");
			s.captiveDays = l.Slider(s.captiveDays, 1f, 30f);
			l.CheckboxLabeled("Problem badge on the world map", ref s.worldIcon);
			l.CheckboxLabeled("Crusades", ref s.crusadesEnabled);
			l.Label(s.crusadeMinFactions <= 1 ? "Crusade: allies join when at peace with the leader; the leader may march alone" : $"Crusade needs at least {s.crusadeMinFactions} hostile factions at peace with each other");
			s.crusadeMinFactions = Mathf.RoundToInt(l.Slider(s.crusadeMinFactions, 1f, 4f));
			l.Label($"Crusade: not before day {s.crusadeMinDays:F0}, wealth {s.crusadeMinWealth:F0}, {s.crusadeCooldownDays:F0} days apart, mean {s.crusadeMtbDays:F0} days");
			s.crusadeMinDays = l.Slider(s.crusadeMinDays, 0f, 900f);
			s.crusadeMinWealth = l.Slider(s.crusadeMinWealth, 0f, 1000000f);
			s.crusadeCooldownDays = l.Slider(s.crusadeCooldownDays, 30f, 600f);
			s.crusadeMtbDays = l.Slider(s.crusadeMtbDays, 10f, 600f);
			l.Label($"Crusade raid points x {s.crusadePointsFactor:F1}; march time x {s.crusadeSlowdown:F1} of a caravan's");
			s.crusadePointsFactor = l.Slider(s.crusadePointsFactor, 1f, 6f);
			s.crusadeSlowdown = l.Slider(s.crusadeSlowdown, 1f, 4f);
			l.Label($"Loot on a problem settlement x {s.lootFactor:F1}");
			s.lootFactor = l.Slider(s.lootFactor, 1f, 10f);
			l.GapLine();
			l.CheckboxLabeled("Factions found new settlements", ref s.newSettlementsEnabled);
			l.Label($"A new settlement every {s.newSettlementDays:F0} days on average, up to starting count x {s.settlementCapFactor:F1}");
			s.newSettlementDays = l.Slider(s.newSettlementDays, 3f, 120f);
			s.settlementCapFactor = l.Slider(s.settlementCapFactor, 1f, 3f);
			l.CheckboxLabeled("Log decisions (dev)", ref s.debugLog);
			l.End();
		}
	}

	public class Settings : ModSettings
	{
		public bool threatsEnabled = true;
		public float minDaysPassed = 60f;
		public float minWealth = 150000f;
		public float cooldownDays = 75f;
		public float mtbDays = 20f;
		public float maxTiles = 30f;
		public float maxTravelDays = 3f;
		public float tributeFactor = 0.02f;
		public int tributeMin = 500;
		public int tributeMax = 10000;
		public float latePayFactor = 1.5f;
		public float problemDays = 30f;
		public float batteryIntervalDays = 3f;
		public float lairIntervalDays = 6f;
		public float lairPointsFactor = 1f;
		public float cannibalPointsFactor = 2.5f;
		public float lootFactor = 3f;
		public bool worldIcon = true;
		public float captiveDays = 5f;
		public int cannibalMinColonists = 6;
		public bool crusadesEnabled = true;
		public int crusadeMinFactions = 1;
		public float crusadeMinDays = 300f;
		public float crusadeMinWealth = 300000f;
		public float crusadeCooldownDays = 240f;
		public float crusadeMtbDays = 120f;
		public float crusadePointsFactor = 3f;
		public float crusadeSlowdown = 2f;
		public bool newSettlementsEnabled = true;
		public float newSettlementDays = 30f;
		public float settlementCapFactor = 1.5f;
		public bool debugLog = false;

		public override void ExposeData()
		{
			Scribe_Values.Look(ref threatsEnabled, "threatsEnabled", true);
			Scribe_Values.Look(ref minDaysPassed, "minDaysPassed", 60f);
			Scribe_Values.Look(ref minWealth, "minWealth", 150000f);
			Scribe_Values.Look(ref cooldownDays, "cooldownDays", 75f);
			Scribe_Values.Look(ref mtbDays, "mtbDays", 20f);
			Scribe_Values.Look(ref maxTiles, "maxTiles", 30f);
			Scribe_Values.Look(ref maxTravelDays, "maxTravelDays", 3f);
			Scribe_Values.Look(ref tributeFactor, "tributeFactor", 0.02f);
			Scribe_Values.Look(ref tributeMin, "tributeMin", 500);
			Scribe_Values.Look(ref tributeMax, "tributeMax", 10000);
			Scribe_Values.Look(ref latePayFactor, "latePayFactor", 1.5f);
			Scribe_Values.Look(ref problemDays, "problemDays", 30f);
			Scribe_Values.Look(ref batteryIntervalDays, "batteryIntervalDays", 3f);
			Scribe_Values.Look(ref lairIntervalDays, "lairIntervalDays", 6f);
			Scribe_Values.Look(ref lairPointsFactor, "lairPointsFactor", 1f);
			Scribe_Values.Look(ref cannibalPointsFactor, "cannibalPointsFactor", 2.5f);
			Scribe_Values.Look(ref lootFactor, "lootFactor", 3f);
			Scribe_Values.Look(ref worldIcon, "worldIcon", true);
			Scribe_Values.Look(ref captiveDays, "captiveDays", 5f);
			Scribe_Values.Look(ref cannibalMinColonists, "cannibalMinColonists", 6);
			Scribe_Values.Look(ref crusadesEnabled, "crusadesEnabled", true);
			Scribe_Values.Look(ref crusadeMinFactions, "crusadeMinFactions", 1);
			Scribe_Values.Look(ref crusadeMinDays, "crusadeMinDays", 300f);
			Scribe_Values.Look(ref crusadeMinWealth, "crusadeMinWealth", 300000f);
			Scribe_Values.Look(ref crusadeCooldownDays, "crusadeCooldownDays", 240f);
			Scribe_Values.Look(ref crusadeMtbDays, "crusadeMtbDays", 120f);
			Scribe_Values.Look(ref crusadePointsFactor, "crusadePointsFactor", 3f);
			Scribe_Values.Look(ref crusadeSlowdown, "crusadeSlowdown", 2f);
			Scribe_Values.Look(ref newSettlementsEnabled, "newSettlementsEnabled", true);
			Scribe_Values.Look(ref newSettlementDays, "newSettlementDays", 30f);
			Scribe_Values.Look(ref settlementCapFactor, "settlementCapFactor", 1.5f);
			Scribe_Values.Look(ref debugLog, "debugLog", false);
		}
	}
}
