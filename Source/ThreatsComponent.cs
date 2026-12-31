using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace SettlementThreats
{
	public class ThreatsComponent : GameComponent
	{
		private const int CheckInterval = 2500;
		private static readonly HashSet<Pawn> NoEnvoys = new HashSet<Pawn>();
		private static ThreatsComponent instance;

		public static ThreatsComponent Get => instance;
		public static HashSet<Pawn> Envoys => instance?.envoys ?? NoEnvoys;

		public PendingDemand pending;
		public List<Problem> problems = new List<Problem>();
		public HashSet<Pawn> envoys = new HashSet<Pawn>();
		public List<Captive> captives = new List<Captive>();
		public int lastDemandTick = -999999;
		public int lastCrusadeTick = -999999;
		public ContrabandRun contraband;
		public int lastContrabandTick = -999999;
		public WantedRun wanted;
		public int lastWantedTick = -999999;
		public VariantsData variants = new VariantsData();
		private int nextNewSettlementCheck;
		private Dictionary<Faction, int> startCounts = new Dictionary<Faction, int>();
		public Dictionary<Faction, int> StartCounts => startCounts;
		private List<Faction> tmpFactions;
		private List<int> tmpCounts;
		public Dictionary<Settlement, int> outposts = new Dictionary<Settlement, int>();
		private List<Settlement> tmpOutposts;
		private List<int> tmpOutpostTicks;

		public ThreatsComponent(Game game) { instance = this; }

		public bool IsProblem(Settlement s) => problems.Any(p => p.settlement == s);
		public Problem ProblemOf(Settlement s) => problems.FirstOrDefault(p => p.settlement == s);

		public override void GameComponentTick()
		{
			int now = Find.TickManager.TicksGame;
			if (now % CheckInterval != 0) { return; }
			Settings st = SettlementThreatsMod.Settings;

			if (pending != null)
			{
				if (pending.messenger == null || pending.messenger.Dead || pending.messenger.Destroyed) { Refuse("ST_MessengerDied".Translate()); }
				else if (now > pending.deadlineTick) { Refuse("ST_NoAnswer".Translate()); }
			}
			envoys.RemoveWhere(p => p == null || p.Destroyed || p.Dead || !p.SpawnedOrAnyParentSpawned);

			foreach (Problem p in problems.ToList()) { TickProblem(p, now); }
			TickCaptives(now);
			Contraband.Tick(now);
			Variants.Tick(now);
			WantedColonist.Tick(now);
			TryEvent(now);
			if (st.crusadesEnabled && BigThreatsAllowed() && CanCrusadeNow(now) && Rand.MTBEventOccurs(st.crusadeMtbDays, GenDate.TicksPerDay, CheckInterval))
			{
				Crusades.Start(Candidates.MainHome());
			}
			if (st.newSettlementsEnabled && now >= nextNewSettlementCheck)
			{
				nextNewSettlementCheck = now + GenDate.TicksPerDay;
				Outposts.Tick(outposts);
				if (Rand.MTBEventOccurs(st.newSettlementDays, GenDate.TicksPerDay, GenDate.TicksPerDay)) { NewSettlements.TryFound(startCounts); }
			}
		}

		public class EventPick
		{
			public string name;
			public float weight;
			public System.Func<bool> start;
		}

		// The event director: player-facing events come one at a time. After the gap (variantGapDays) one roll with
		// mean eventMtbDays; then a kind is picked among those allowed now, weighted 1/its mean days, so a kind with a
		// shorter mean comes more often. If the pick cannot start, the next one is tried. The storyteller: Peaceful (no big threats) leaves only the peaceful ransom offer; Phoebe makes the gap and the
		// mean StorytellerFactor times longer; a storyteller big threat holds the director for storyThreatGapDays.
		private void TryEvent(int now)
		{
			Settings st = SettlementThreatsMod.Settings;
			if (!Variants.GapOk(now) || !Rand.MTBEventOccurs(st.eventMtbDays * StorytellerFactor(), GenDate.TicksPerDay, CheckInterval)) { return; }
			float since = DaysSinceStoryThreat(now);
			if (since < st.storyThreatGapDays) { Log($"director: storyteller big threat {since:F1} days ago, waiting"); return; }
			List<EventPick> picks = DirectorPicks(now);
			while (picks.Count > 0)
			{
				EventPick pick = picks.RandomElementByWeight(x => x.weight);
				if (pick.start()) { Log($"director: {pick.name}"); return; }
				Log($"director: {pick.name} could not start");
				picks.Remove(pick);
			}
		}

		// The kinds the director may start now. Peaceful keeps only the ransom offer. Public for tests.
		public List<EventPick> DirectorPicks(int now)
		{
			Settings st = SettlementThreatsMod.Settings;
			var picks = new List<EventPick>();
			if (st.threatsEnabled && pending == null && problems.Count == 0 && CanDemandNow(now))
			{
				picks.Add(new EventPick { name = "demand", weight = 1f / st.mtbDays, start = () => TryStartDemand(null, null) });
			}
			if (st.contrabandEnabled && contraband == null && pending == null && CanContrabandNow(now))
			{
				picks.Add(new EventPick { name = "contraband", weight = 1f / st.contrabandMtbDays, start = () => Contraband.TryStart(null, null) });
			}
			if (st.wantedEnabled && wanted == null && CanWantedNow(now))
			{
				picks.Add(new EventPick { name = "wanted", weight = 1f / st.wantedMtbDays, start = () => WantedColonist.TryStart(null, null) });
			}
			Variants.AddPicks(now, picks);
			if (!BigThreatsAllowed()) { picks.RemoveAll(x => x.name != "ransom"); }
			return picks;
		}

		public static bool BigThreatsAllowed() => Find.Storyteller?.difficulty?.allowBigThreats != false;

		// Phoebe gives longer quiet spells; other storytellers (modded ones too) keep the base pace.
		public static float StorytellerFactor() => Find.Storyteller?.def?.defName == "Phoebe" ? SettlementThreatsMod.Settings.phoebeFactor : 1f;

		// Raids the mod starts itself bypass the storyteller, so they are not counted here: only the storyteller's own.
		public static float DaysSinceStoryThreat(int now)
		{
			int last = -1;
			foreach (Map m in Find.Maps)
			{
				if (m.IsPlayerHome && m.storyState != null) { last = Mathf.Max(last, m.storyState.LastThreatBigTick); }
			}
			return last < 0 ? 9999f : (now - last) / (float)GenDate.TicksPerDay;
		}

		public bool CanDemandNow(int now)
		{
			Settings st = SettlementThreatsMod.Settings;
			Map home = Candidates.MainHome();
			return home != null
				&& GenDate.DaysPassedSinceSettleFloat >= st.minDaysPassed
				&& home.wealthWatcher.WealthTotal >= st.minWealth
				&& now - lastDemandTick >= st.cooldownDays * GenDate.TicksPerDay;
		}

		// Earlier and smaller than tribute demands: after contrabandMinDays, contrabandCooldownDays apart, one at a time.
		public bool CanContrabandNow(int now)
		{
			Settings st = SettlementThreatsMod.Settings;
			return Candidates.MainHome() != null
				&& GenDate.DaysPassedSinceSettleFloat >= st.contrabandMinDays
				&& now - lastContrabandTick >= st.contrabandCooldownDays * GenDate.TicksPerDay;
		}

		public bool CanWantedNow(int now)
		{
			Settings st = SettlementThreatsMod.Settings;
			return Candidates.MainHome() != null
				&& GenDate.DaysPassedSinceSettleFloat >= st.wantedMinDays
				&& now - lastWantedTick >= st.wantedCooldownDays * GenDate.TicksPerDay;
		}

		// Late and very rare: after crusadeMinDays and crusadeMinWealth, one at a time, crusadeCooldownDays apart.
		public bool CanCrusadeNow(int now)
		{
			Settings st = SettlementThreatsMod.Settings;
			Map home = Candidates.MainHome();
			return home != null
				&& GenDate.DaysPassedSinceSettleFloat >= st.crusadeMinDays
				&& home.wealthWatcher.WealthTotal >= st.crusadeMinWealth
				&& now - lastCrusadeTick >= st.crusadeCooldownDays * GenDate.TicksPerDay
				&& !Find.WorldObjects.AllWorldObjects.Any(o => o is CrusadeArmy);
		}

		// settlement and kind are for debug actions and tests; null picks them.
		public bool TryStartDemand(Settlement forced, ProblemKind? forcedKind)
		{
			Map home = Candidates.MainHome();
			if (home == null || pending != null) { return false; }
			Settlement s = forced;
			if (s == null)
			{
				List<(Settlement s, float days)> near = Candidates.Near(home);
				if (near.Count == 0) { Log("no hostile settlement in reach"); return false; }
				s = near.RandomElement().s;
			}
			ProblemKind kind = forcedKind ?? Candidates.PickKind(s.Faction, home);
			int stay = GenDate.TicksPerDay / 2;
			Pawn messenger = Messenger.Spawn(s.Faction, home, stay);
			if (messenger == null) { Log("no entry cell for the messenger"); return false; }
			lastDemandTick = Find.TickManager.TicksGame;
			Variants.MarkMajor();
			pending = new PendingDemand { settlement = s, faction = s.Faction, kind = kind, messenger = messenger, map = home, fee = Candidates.Tribute(home), deadlineTick = Find.TickManager.TicksGame + stay };

			string threat = kind switch
			{
				ProblemKind.Battery => "ST_WarningBattery".Translate(),
				ProblemKind.Beacon => "ST_WarningBeacon".Translate(),
				ProblemKind.Lair => "ST_WarningLair".Translate(),
				_ => "ST_WarningCannibals".Translate(),
			};
			string demand = kind == ProblemKind.Cannibals ? "ST_DemandPerson".Translate() : "ST_DemandSilver".Translate(pending.fee);
			string text = "ST_DemandBody".Translate(
				s.Faction.Name, s.LabelCap, DaysTo(s, home).ToString("F1"), messenger.LabelShort, demand, threat,
				SettlementThreatsMod.Settings.problemDays.ToString("F0"));
			var letter = (ChoiceLetter_Tribute)LetterMaker.MakeLetter("ST_DemandTitle".Translate(s.Faction.Name), text, DefOfs.ST_TributeDemand, new LookTargets(messenger), s.Faction);
			letter.StartTimeout(stay);
			Find.LetterStack.ReceiveLetter(letter);
			Log($"demand from {s.LabelCap} ({s.Faction.Name}), kind {kind}, fee {pending.fee}");
			return true;
		}

		private static float DaysTo(Settlement s, Map home) => CaravanArrivalTimeEstimator.EstimatedTicksToArrive(s.Tile, home.Tile, null) / (float)GenDate.TicksPerDay;

		public void Pay()
		{
			if (pending == null) { return; }
			Candidates.TakeSilver(pending.map, pending.fee);
			Messages.Message("ST_TributeTaken".Translate(pending.faction.Name), MessageTypeDefOf.NeutralEvent);
			Messenger.SendAway(pending.messenger);
			pending = null;
		}

		public void HandOver(Pawn victim)
		{
			if (pending == null) { return; }
			Pawn messenger = pending.messenger;
			if (victim.Spawned && messenger != null && messenger.Spawned)
			{
				if (victim.IsPrisonerOfColony) { victim.guest.SetGuestStatus(null); }
				pending.faction.kidnapped.Kidnap(victim, messenger);
			}
			Messages.Message("ST_VictimTaken".Translate(pending.faction.Name, victim.LabelShort), MessageTypeDefOf.NegativeEvent);
			Messenger.SendAway(messenger);
			pending = null;
		}

		public void EnvoyAttacked(Pawn envoy)
		{
			envoys.Remove(envoy);
			if (pending != null && pending.messenger == envoy) { Refuse("ST_AttackedMessenger".Translate()); }
			Variants.EnvoyAttacked(envoy);
		}

		public void Refuse(string why)
		{
			PendingDemand d = pending;
			if (d == null) { return; }
			pending = null;
			Messenger.SendAway(d.messenger);
			Find.LetterStack.LettersListForReading.OfType<ChoiceLetter_Tribute>().ToList().ForEach(l => Find.LetterStack.RemoveLetter(l));
			if (d.settlement == null || d.settlement.Destroyed || !Candidates.UsableFaction(d.faction)) { return; }
			StartProblem(d.settlement, d.kind, d.map, d.fee, why);
		}

		public Problem StartProblem(Settlement s, ProblemKind kind, Map map, int fee, string why)
		{
			Settings st = SettlementThreatsMod.Settings;
			int now = Find.TickManager.TicksGame;
			var p = new Problem { settlement = s, faction = s.Faction, kind = kind, map = map, fee = fee, startTick = now, endTick = now + Mathf.RoundToInt(st.problemDays * GenDate.TicksPerDay) };
			p.nextActionTick = now + FirstDelay(kind);
			problems.Add(p);
			Problems.OnStart(p);
			string resolution = Problems.BuildingDef(p) is ThingDef building
				? "ST_DestroyEither".Translate(building.label)
				: "ST_DestroySettlement".Translate();
			var body = "ST_ProblemBody".Translate(s.Faction.Name, why, s.LabelCap, Problems.Describe(kind),
				st.problemDays.ToString("F0"), resolution);
			Find.LetterStack.ReceiveLetter("ST_ProblemTitle".Translate(s.LabelCap), body,
				LetterDefOf.ThreatBig, new LookTargets(s));
			return p;
		}

		private static int FirstDelay(ProblemKind kind)
		{
			Settings st = SettlementThreatsMod.Settings;
			float days = kind switch
			{
				ProblemKind.Battery => st.batteryIntervalDays * Rand.Range(0.3f, 0.7f),
				ProblemKind.Lair => st.lairIntervalDays * Rand.Range(0.3f, 0.7f),
				ProblemKind.Cannibals => Rand.Range(1f, 2f),
				_ => 0f,
			};
			return Mathf.RoundToInt(days * GenDate.TicksPerDay);
		}

		private void TickProblem(Problem p, int now)
		{
			if (p.settlement == null || p.settlement.Destroyed) { EndProblem(p, "ST_SettlementGone".Translate()); return; }
			if (!Candidates.UsableFaction(p.faction)) { EndProblem(p, "ST_FactionPacified".Translate(p.faction?.Name)); return; }
			if (now >= p.endTick) { EndProblem(p, "ST_TimeExpired".Translate()); return; }
			if (p.map == null || !Find.Maps.Contains(p.map)) { p.map = Candidates.MainHome(); if (p.map == null) { return; } }
			if (now >= p.nextActionTick) { Problems.Act(p, now); }
		}

		public void TakeCaptive(Pawn pawn, Faction f)
		{
			if (captives.Any(c => c.pawn == pawn)) { return; }
			Settlement s = Captives.HoldingSettlement(f);
			float days = SettlementThreatsMod.Settings.captiveDays;
			captives.Add(new Captive { pawn = pawn, faction = f, settlement = s, eatTick = Find.TickManager.TicksGame + Mathf.RoundToInt(days * GenDate.TicksPerDay) });
			Log($"captive {pawn.LabelShort} held at {s?.LabelCap}");
			if (s != null)
			{
				Find.LetterStack.ReceiveLetter("ST_CaptiveTakenTitle".Translate(pawn.LabelShort, s.LabelCap),
					"ST_CaptiveTakenBody".Translate(f.Name, pawn.LabelShort, s.LabelCap, days.ToString("F0")),
					LetterDefOf.ThreatBig, new LookTargets(s), f);
			}
		}

		private void TickCaptives(int now)
		{
			foreach (Captive c in captives.ToList())
			{
				if (c.pawn == null || c.pawn.Dead || c.pawn.Spawned || c.faction == null || !c.faction.kidnapped.KidnappedPawnsListForReading.Contains(c.pawn)) { captives.Remove(c); continue; }
				if (now >= c.eatTick) { captives.Remove(c); Captives.Eat(c); }
			}
		}

		public void EndProblem(Problem p, string why)
		{
			if (!problems.Remove(p)) { return; }
			Problems.OnEnd(p);
			Messages.Message("ST_ProblemEnded".Translate(p.settlement == null ? "ST_ProblemFallback".Translate() : p.settlement.LabelCap, why), MessageTypeDefOf.PositiveEvent);
		}

		public void PayLater(Problem p)
		{
			Map map = p.map ?? Candidates.MainHome();
			int fee = Mathf.RoundToInt(p.fee * SettlementThreatsMod.Settings.latePayFactor);
			if (map == null || Candidates.SilverOn(map) < fee) { return; }
			Candidates.TakeSilver(map, fee);
			EndProblem(p, "ST_PaidLate".Translate(fee));
		}

		public static void Log(string msg)
		{
			if (SettlementThreatsMod.Settings.debugLog) { Verse.Log.Message("[SettlementThreats] " + msg); }
		}

		public override void ExposeData()
		{
			Scribe_Deep.Look(ref pending, "pending");
			Scribe_Collections.Look(ref problems, "problems", LookMode.Deep);
			Scribe_Collections.Look(ref envoys, "envoys", LookMode.Reference);
			Scribe_Collections.Look(ref captives, "captives", LookMode.Deep);
			Scribe_Values.Look(ref lastDemandTick, "lastDemandTick", -999999);
			Scribe_Values.Look(ref lastCrusadeTick, "lastCrusadeTick", -999999);
			Scribe_Deep.Look(ref contraband, "contraband");
			Scribe_Values.Look(ref lastContrabandTick, "lastContrabandTick", -999999);
			Scribe_Deep.Look(ref wanted, "wanted");
			Scribe_Values.Look(ref lastWantedTick, "lastWantedTick", -999999);
			Scribe_Deep.Look(ref variants, "variants");
			Scribe_Values.Look(ref nextNewSettlementCheck, "nextNewSettlementCheck");
			Scribe_Collections.Look(ref startCounts, "startCounts", LookMode.Reference, LookMode.Value, ref tmpFactions, ref tmpCounts);
			Scribe_Collections.Look(ref outposts, "outposts", LookMode.Reference, LookMode.Value, ref tmpOutposts, ref tmpOutpostTicks);
			if (Scribe.mode == LoadSaveMode.PostLoadInit)
			{
				problems ??= new List<Problem>();
				problems.RemoveAll(p => p.settlement == null);
				envoys ??= new HashSet<Pawn>();
				captives ??= new List<Captive>();
				captives.RemoveAll(c => c.pawn == null || c.faction == null);
				envoys.RemoveWhere(p => p == null);
				startCounts ??= new Dictionary<Faction, int>();
				startCounts.RemoveAll(kv => kv.Key == null);
				outposts ??= new Dictionary<Settlement, int>();
				outposts.RemoveAll(kv => kv.Key == null);
				variants ??= new VariantsData();
			}
		}
	}

	[DefOf]
	public static class DefOfs
	{
		public static LetterDef ST_TributeDemand;
		public static LetterDef ST_ContrabandChoice;
		public static LetterDef ST_CrusadeHerald;
		public static LetterDef ST_WantedChoice;
		public static RaidStrategyDef ST_BountyHunt;
		public static RaidStrategyDef ST_GrabCargo;
		public static RaidStrategyDef ST_Blockade;
		public static LetterDef ST_VariantChoice;
		public static ThingDef ST_ContrabandCrate;
		public static ThingDef ST_FireBarrage;
		public static ThingDef ST_Tremor;
		public static GameConditionDef ST_HostileBeacon;
		public static ThingDef ST_ProblemBattery;
		public static ThingDef ST_ProblemBeacon;
		public static RaidStrategyDef ST_CannibalKidnap;
		public static WorldObjectDef ST_CrusadeArmy;
		static DefOfs() { DefOfHelper.EnsureInitializedInCtor(typeof(DefOfs)); }
	}
}
