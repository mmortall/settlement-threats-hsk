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

		public override string SettingsCategory() => "ST_SettingsTitle".Translate();

		public override void DoSettingsWindowContents(Rect inRect)
		{
			Settings s = Settings;
			var l = new Listing_Standard();
			l.ColumnWidth = (inRect.width - 68f) / 3f;
			l.Begin(inRect);
			l.CheckboxLabeled("ST_EnableTribute".Translate(), ref s.threatsEnabled);
			l.Label("ST_MinDays".Translate(s.minDaysPassed.ToString("F0")));
			s.minDaysPassed = l.Slider(s.minDaysPassed, 0f, 300f);
			l.Label("ST_MinWealth".Translate(s.minWealth.ToString("F0")));
			s.minWealth = l.Slider(s.minWealth, 0f, 1000000f);
			l.Label("ST_Cooldown".Translate(s.cooldownDays.ToString("F0")));
			s.cooldownDays = l.Slider(s.cooldownDays, 5f, 240f);
			l.Label("ST_MeanDemand".Translate(s.mtbDays.ToString("F0")));
			s.mtbDays = l.Slider(s.mtbDays, 1f, 120f);
			l.Label("ST_TileRange".Translate(s.maxTiles.ToString("F0")));
			s.maxTiles = l.Slider(s.maxTiles, 5f, 60f);
			l.Label("ST_TravelRange".Translate(s.maxTravelDays.ToString("F1")));
			s.maxTravelDays = l.Slider(s.maxTravelDays, 0.5f, 10f);
			l.Label("ST_TributeRate".Translate(s.tributeFactor.ToString("P1"), s.tributeMin, s.tributeMax, s.latePayFactor.ToString("F1")));
			s.tributeFactor = l.Slider(s.tributeFactor, 0.005f, 0.1f);
			s.latePayFactor = l.Slider(s.latePayFactor, 1f, 3f);
			l.NewColumn();
			l.Label("ST_ProblemDuration".Translate(s.problemDays.ToString("F0")));
			s.problemDays = l.Slider(s.problemDays, 5f, 120f);
			l.Label("ST_AttackIntervals".Translate(s.batteryIntervalDays.ToString("F1"), s.lairIntervalDays.ToString("F1")));
			s.batteryIntervalDays = l.Slider(s.batteryIntervalDays, 0.5f, 15f);
			s.lairIntervalDays = l.Slider(s.lairIntervalDays, 1f, 30f);
			l.Label("ST_RaidFactors".Translate(s.lairPointsFactor.ToString("F1"), s.cannibalPointsFactor.ToString("F1")));
			s.lairPointsFactor = l.Slider(s.lairPointsFactor, 0.3f, 3f);
			s.cannibalPointsFactor = l.Slider(s.cannibalPointsFactor, 1f, 5f);
			l.Label("ST_CannibalMin".Translate(s.cannibalMinColonists));
			s.cannibalMinColonists = Mathf.RoundToInt(l.Slider(s.cannibalMinColonists, 2f, 20f));
			l.Label("ST_CaptiveDuration".Translate(s.captiveDays.ToString("F0")));
			s.captiveDays = l.Slider(s.captiveDays, 1f, 30f);
			l.CheckboxLabeled("ST_EnableBadge".Translate(), ref s.worldIcon);
			l.CheckboxLabeled("ST_EnableCrusades".Translate(), ref s.crusadesEnabled);
			l.Label(s.crusadeMinFactions <= 1 ? "ST_CrusadeSolo".Translate() : "ST_CrusadeMinFactions".Translate(s.crusadeMinFactions));
			s.crusadeMinFactions = Mathf.RoundToInt(l.Slider(s.crusadeMinFactions, 1f, 4f));
			l.Label("ST_CrusadeSchedule".Translate(s.crusadeMinDays.ToString("F0"), s.crusadeMinWealth.ToString("F0"), s.crusadeCooldownDays.ToString("F0"), s.crusadeMtbDays.ToString("F0")));
			s.crusadeMinDays = l.Slider(s.crusadeMinDays, 0f, 900f);
			s.crusadeMinWealth = l.Slider(s.crusadeMinWealth, 0f, 1000000f);
			s.crusadeCooldownDays = l.Slider(s.crusadeCooldownDays, 30f, 600f);
			s.crusadeMtbDays = l.Slider(s.crusadeMtbDays, 10f, 600f);
			l.Label("ST_CrusadeFactors".Translate(s.crusadePointsFactor.ToString("F1"), s.crusadeSlowdown.ToString("F1")));
			s.crusadePointsFactor = l.Slider(s.crusadePointsFactor, 1f, 6f);
			s.crusadeSlowdown = l.Slider(s.crusadeSlowdown, 1f, 4f);
			l.Label("ST_CrusadeBattleShare".Translate(s.crusadeBattleShare.ToString("P0")));
			s.crusadeBattleShare = l.Slider(s.crusadeBattleShare, 0.1f, 1f);
			l.CheckboxLabeled("ST_EnableImperial".Translate(), ref s.imperialVariants);
			l.NewColumn();
			l.CheckboxLabeled("ST_EnableContraband".Translate(), ref s.contrabandEnabled);
			l.Label("ST_ContrabandSchedule".Translate(s.contrabandMinDays.ToString("F0"), s.contrabandCooldownDays.ToString("F0"), s.contrabandMtbDays.ToString("F0")));
			s.contrabandMinDays = l.Slider(s.contrabandMinDays, 0f, 300f);
			s.contrabandCooldownDays = l.Slider(s.contrabandCooldownDays, 5f, 240f);
			s.contrabandMtbDays = l.Slider(s.contrabandMtbDays, 1f, 120f);
			l.Label("ST_ContrabandFactors".Translate(s.contrabandValueFactor.ToString("P1"), s.contrabandPoliceGoodwill, s.contrabandRaidFactor.ToString("F1")));
			s.contrabandValueFactor = l.Slider(s.contrabandValueFactor, 0.005f, 0.1f);
			s.contrabandPoliceGoodwill = Mathf.RoundToInt(l.Slider(s.contrabandPoliceGoodwill, 5f, 100f));
			s.contrabandRaidFactor = l.Slider(s.contrabandRaidFactor, 0.3f, 3f);
			l.Label("ST_ContrabandBuyback".Translate(s.contrabandBuybackChance.ToString("P0"), s.contrabandBuybackFactor.ToString("P0")));
			s.contrabandBuybackChance = l.Slider(s.contrabandBuybackChance, 0f, 1f);
			s.contrabandBuybackFactor = l.Slider(s.contrabandBuybackFactor, 0.1f, 1f);
			l.CheckboxLabeled("ST_EnableWanted".Translate(), ref s.wantedEnabled);
			l.Label("ST_WantedSchedule".Translate(s.wantedMinDays.ToString("F0"), s.wantedCooldownDays.ToString("F0"), s.wantedMtbDays.ToString("F0")));
			s.wantedMinDays = l.Slider(s.wantedMinDays, 0f, 300f);
			s.wantedCooldownDays = l.Slider(s.wantedCooldownDays, 5f, 240f);
			s.wantedMtbDays = l.Slider(s.wantedMtbDays, 1f, 120f);
			l.Label("ST_WantedFactors".Translate(s.wantedBountyFactor.ToString("P0"), s.wantedGoodwill, s.wantedRaidFactor.ToString("F1")));
			s.wantedBountyFactor = l.Slider(s.wantedBountyFactor, 0.1f, 2f);
			s.wantedGoodwill = Mathf.RoundToInt(l.Slider(s.wantedGoodwill, 5f, 100f));
			s.wantedRaidFactor = l.Slider(s.wantedRaidFactor, 0.3f, 3f);
			l.Label("ST_LootFactor".Translate(s.lootFactor.ToString("F1")));
			s.lootFactor = l.Slider(s.lootFactor, 1f, 10f);
			l.CheckboxLabeled("ST_EnableRaidMotives".Translate(), ref s.raidMotivesEnabled);
			l.GapLine();
			l.CheckboxLabeled("ST_EnableExpansion".Translate(), ref s.newSettlementsEnabled);
			l.Label("ST_ExpansionRate".Translate(s.newSettlementDays.ToString("F0"), s.settlementCapFactor.ToString("F1")));
			s.newSettlementDays = l.Slider(s.newSettlementDays, 3f, 120f);
			s.settlementCapFactor = l.Slider(s.settlementCapFactor, 1f, 3f);
			l.Label("ST_OutpostSettings".Translate(s.outpostGrowDays.ToString("F0"), s.outpostDefenderShare.ToStringPercent()));
			s.outpostGrowDays = Mathf.Round(l.Slider(s.outpostGrowDays, 0f, 180f));
			s.outpostDefenderShare = l.Slider(s.outpostDefenderShare, 0.1f, 1f);
			l.CheckboxLabeled("ST_EnableLog".Translate(), ref s.debugLog);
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
		public bool contrabandEnabled = true;
		public float contrabandMinDays = 20f;
		public float contrabandCooldownDays = 45f;
		public float contrabandMtbDays = 30f;
		public float contrabandValueFactor = 0.03f;
		public int contrabandPoliceGoodwill = 50;
		public float contrabandRaidFactor = 1.2f;
		public float contrabandBuybackChance = 0.5f;
		public float contrabandBuybackFactor = 0.4f;
		public bool wantedEnabled = true;
		public float wantedMinDays = 30f;
		public float wantedCooldownDays = 60f;
		public float wantedMtbDays = 40f;
		public float wantedBountyFactor = 0.5f;
		public int wantedGoodwill = 30;
		public float wantedRaidFactor = 1f;
		public float crusadeBattleShare = 0.35f;
		public bool imperialVariants = true;
		public bool raidMotivesEnabled = true;
		public bool newSettlementsEnabled = true;
		public float newSettlementDays = 30f;
		public float settlementCapFactor = 1.5f;
		public float outpostGrowDays = 60f;
		public float outpostDefenderShare = 0.4f;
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
			Scribe_Values.Look(ref contrabandEnabled, "contrabandEnabled", true);
			Scribe_Values.Look(ref contrabandMinDays, "contrabandMinDays", 20f);
			Scribe_Values.Look(ref contrabandCooldownDays, "contrabandCooldownDays", 45f);
			Scribe_Values.Look(ref contrabandMtbDays, "contrabandMtbDays", 30f);
			Scribe_Values.Look(ref contrabandValueFactor, "contrabandValueFactor", 0.03f);
			Scribe_Values.Look(ref contrabandPoliceGoodwill, "contrabandPoliceGoodwill", 50);
			Scribe_Values.Look(ref contrabandRaidFactor, "contrabandRaidFactor", 1.2f);
			Scribe_Values.Look(ref contrabandBuybackChance, "contrabandBuybackChance", 0.5f);
			Scribe_Values.Look(ref contrabandBuybackFactor, "contrabandBuybackFactor", 0.4f);
			Scribe_Values.Look(ref wantedEnabled, "wantedEnabled", true);
			Scribe_Values.Look(ref wantedMinDays, "wantedMinDays", 30f);
			Scribe_Values.Look(ref wantedCooldownDays, "wantedCooldownDays", 60f);
			Scribe_Values.Look(ref wantedMtbDays, "wantedMtbDays", 40f);
			Scribe_Values.Look(ref wantedBountyFactor, "wantedBountyFactor", 0.5f);
			Scribe_Values.Look(ref wantedGoodwill, "wantedGoodwill", 30);
			Scribe_Values.Look(ref wantedRaidFactor, "wantedRaidFactor", 1f);
			Scribe_Values.Look(ref crusadeBattleShare, "crusadeBattleShare", 0.35f);
			Scribe_Values.Look(ref imperialVariants, "imperialVariants", true);
			Scribe_Values.Look(ref raidMotivesEnabled, "raidMotivesEnabled", true);
			Scribe_Values.Look(ref newSettlementsEnabled, "newSettlementsEnabled", true);
			Scribe_Values.Look(ref newSettlementDays, "newSettlementDays", 30f);
			Scribe_Values.Look(ref settlementCapFactor, "settlementCapFactor", 1.5f);
			Scribe_Values.Look(ref outpostGrowDays, "outpostGrowDays", 60f);
			Scribe_Values.Look(ref outpostDefenderShare, "outpostDefenderShare", 0.4f);
			Scribe_Values.Look(ref debugLog, "debugLog", false);
		}
	}
}
