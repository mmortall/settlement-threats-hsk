using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace SettlementThreats
{
	// A raid owed for something the colony did (refused ransom, let scouts report back). Fired later if the
	// faction is still hostile and the map is still a player home.
	public class DelayedRaid : IExposable
	{
		public Faction faction;
		public Map map;
		public int tick;
		public float factor = 1f;
		public string label;

		public void ExposeData()
		{
			Scribe_References.Look(ref faction, "faction");
			Scribe_References.Look(ref map, "map");
			Scribe_Values.Look(ref tick, "tick");
			Scribe_Values.Look(ref factor, "factor", 1f);
			Scribe_Values.Look(ref label, "label");
		}
	}

	public class TurncoatOffer : IExposable
	{
		public Faction faction;
		public Map map;
		public List<Pawn> pawns = new List<Pawn>();
		// The raid lord of each pawn when the offer was made (same order): a pawn that left it is not a turncoat any more.
		public List<Lord> lords = new List<Lord>();
		public int price;
		public int letterTick;
		public int deadlineTick;
		public bool asked;
		public int HalfPrice => Mathf.Max(1, price / 2);

		public void ExposeData()
		{
			Scribe_References.Look(ref faction, "faction");
			Scribe_References.Look(ref map, "map");
			Scribe_Collections.Look(ref pawns, "pawns", LookMode.Reference);
			Scribe_Collections.Look(ref lords, "lords", LookMode.Reference);
			Scribe_Values.Look(ref price, "price");
			Scribe_Values.Look(ref letterTick, "letterTick");
			Scribe_Values.Look(ref deadlineTick, "deadlineTick");
			Scribe_Values.Look(ref asked, "asked");
			if (Scribe.mode == LoadSaveMode.PostLoadInit)
			{
				pawns ??= new List<Pawn>();
				lords ??= new List<Lord>();
				// Keep the two lists aligned: a pawn or lord that did not load drops out of the offer.
				for (int i = pawns.Count - 1; i >= 0; i--)
				{
					if (pawns[i] == null || i >= lords.Count || lords[i] == null)
					{
						pawns.RemoveAt(i);
						if (i < lords.Count) { lords.RemoveAt(i); }
					}
				}
				if (lords.Count > pawns.Count) { lords.RemoveRange(pawns.Count, lords.Count - pawns.Count); }
			}
		}

		public bool InRaidLord(Pawn p)
		{
			int i = pawns.IndexOf(p);
			return i >= 0 && i < lords.Count && lords[i] != null && p.GetLord() == lords[i];
		}
	}

	public class BlockadeRun : IExposable
	{
		public Faction faction;
		public Map map;
		public Lord lord;
		public int toll;
		public bool broken;
		public bool paid;
		public bool asked;
		// Hard stop: the run is dropped after this even if the camp never left.
		public int endTick;

		public void ExposeData()
		{
			Scribe_References.Look(ref faction, "faction");
			Scribe_References.Look(ref map, "map");
			Scribe_References.Look(ref lord, "lord");
			Scribe_Values.Look(ref endTick, "endTick");
			if (Scribe.mode == LoadSaveMode.PostLoadInit && endTick <= 0) { endTick = Find.TickManager.TicksGame + GenDate.TicksPerDay * 2; }
			Scribe_Values.Look(ref toll, "toll");
			Scribe_Values.Look(ref broken, "broken");
			Scribe_Values.Look(ref paid, "paid");
			Scribe_Values.Look(ref asked, "asked");
		}
	}

	public class RansomRun : IExposable
	{
		public Faction faction;
		public Map map;
		public Pawn prisoner;
		public Pawn messenger;
		public int price;
		public int deadlineTick;

		public void ExposeData()
		{
			Scribe_References.Look(ref faction, "faction");
			Scribe_References.Look(ref map, "map");
			Scribe_References.Look(ref prisoner, "prisoner");
			Scribe_References.Look(ref messenger, "messenger");
			Scribe_Values.Look(ref price, "price");
			Scribe_Values.Look(ref deadlineTick, "deadlineTick");
		}
	}

	// State of the 0.4 raid variants, saved as one block in the game component.
	public class VariantsData : IExposable
	{
		public List<DelayedRaid> delayed = new List<DelayedRaid>();
		public int lastMajorTick = -999999;
		public int lastSaboteurTick = -999999;
		public int nextSaboteurRoll;
		public int saboteurTick = -1;
		public Faction saboteurFaction;
		public Map saboteurMap;
		public int lastBlockadeTick = -999999;
		public int lastScoutTick = -999999;
		public int lastRansomTick = -999999;
		public List<string> ransomedIds = new List<string>();
		// Silver paid to the colony that found no room yet; placed again every check.
		public int owedSilver;
		public Map owedSilverMap;
		// Released ransom prisoners still walking off the map, and when they were released.
		public List<Pawn> departing = new List<Pawn>();
		public List<int> departingTicks = new List<int>();
		public TurncoatOffer turncoats;
		public BlockadeRun blockade;
		public RansomRun ransom;

		public void ExposeData()
		{
			Scribe_Collections.Look(ref delayed, "delayed", LookMode.Deep);
			Scribe_Values.Look(ref lastMajorTick, "lastMajorTick", -999999);
			Scribe_Values.Look(ref lastSaboteurTick, "lastSaboteurTick", -999999);
			Scribe_Values.Look(ref nextSaboteurRoll, "nextSaboteurRoll");
			Scribe_Values.Look(ref saboteurTick, "saboteurTick", -1);
			Scribe_References.Look(ref saboteurFaction, "saboteurFaction");
			Scribe_References.Look(ref saboteurMap, "saboteurMap");
			Scribe_Values.Look(ref lastBlockadeTick, "lastBlockadeTick", -999999);
			Scribe_Values.Look(ref lastScoutTick, "lastScoutTick", -999999);
			Scribe_Values.Look(ref lastRansomTick, "lastRansomTick", -999999);
			Scribe_Collections.Look(ref ransomedIds, "ransomedIds", LookMode.Value);
			Scribe_Values.Look(ref owedSilver, "owedSilver");
			Scribe_References.Look(ref owedSilverMap, "owedSilverMap");
			Scribe_Collections.Look(ref departing, "departing", LookMode.Reference);
			Scribe_Collections.Look(ref departingTicks, "departingTicks", LookMode.Value);
			Scribe_Deep.Look(ref turncoats, "turncoats");
			Scribe_Deep.Look(ref blockade, "blockade");
			Scribe_Deep.Look(ref ransom, "ransom");
			if (Scribe.mode == LoadSaveMode.PostLoadInit)
			{
				delayed ??= new List<DelayedRaid>();
				delayed.RemoveAll(d => d == null || d.faction == null || d.map == null);
				ransomedIds ??= new List<string>();
				departing ??= new List<Pawn>();
				departingTicks ??= new List<int>();
				if (departing.Count != departingTicks.Count) { departing.Clear(); departingTicks.Clear(); }
			}
		}
	}

	public static class Variants
	{
		public const int AnswerTicks = GenDate.TicksPerHour * 6;

		public static VariantsData Data => ThreatsComponent.Get?.variants;

		public static bool ValidHome(Map map) => map != null && Find.Maps.Contains(map) && map.IsPlayerHome;

		// One gap for every player-facing mod event: a tribute demand, contraband, a wanted case and the variants
		// (saboteurs, blockade, ransom, scouts) all start it and all wait for it, variantGapDays apart.
		public static void MarkMajor() { if (Data != null) { Data.lastMajorTick = Find.TickManager.TicksGame; } }

		public static bool GapOk(int now) => Data != null && now - Data.lastMajorTick >= SettlementThreatsMod.Settings.variantGapDays * ThreatsComponent.StorytellerFactor() * GenDate.TicksPerDay;

		public static bool HasCombatGroup(Faction f) => f?.def.pawnGroupMakers?.Any(g => g.kindDef == PawnGroupKindDefOf.Combat) == true;

		// A hostile humanlike faction that can send fighters: a near settlement first, else any.
		public static Faction PickHostile(Map home)
		{
			List<(Settlement s, float days)> near = Candidates.Near(home).Where(n => HasCombatGroup(n.s.Faction)).ToList();
			if (near.Count > 0) { return near.RandomElement().s.Faction; }
			return Find.FactionManager.AllFactionsListForReading.Where(f => Candidates.UsableFaction(f) && HasCombatGroup(f)).RandomElementWithFallback();
		}

		// A small group of real fighters of the faction: count pawns at most, from points × factor.
		// The cheapest combat group. Vanilla judges options against parms.points itself, so a small budget gives
		// float.MaxValue: ask with no budget (vanilla then uses 100000).
		public static float MinCombatPoints(Faction f, PlanetTile tile)
		{
			var probe = new PawnGroupMakerParms { groupKind = PawnGroupKindDefOf.Combat, tile = tile, faction = f, points = 0f, generateFightersOnly = true };
			float min = f.def.MinPointsToGeneratePawnGroup(PawnGroupKindDefOf.Combat, probe);
			return min < 100000f ? min : 0f;
		}

		public static List<Pawn> SmallGroup(Faction f, Map map, float factor, int min, int max)
		{
			float points = Mathf.Max(StorytellerUtility.DefaultThreatPointsNow(map) * factor, 120f);
			var parms = new PawnGroupMakerParms { groupKind = PawnGroupKindDefOf.Combat, tile = map.Tile, faction = f, points = points, generateFightersOnly = true };
			// Some factions' cheapest combat group costs more than a small share of the threat points.
			parms.points = Mathf.Max(points, MinCombatPoints(f, map.Tile) * 1.05f);
			if (!PawnGroupMakerUtility.TryGetRandomPawnGroupMaker(parms, out _)) { ThreatsComponent.Log($"small group: {f.Name} has no combat group for {parms.points:F0} points"); return new List<Pawn>(); }
			List<Pawn> pawns = new List<Pawn>();
			for (int i = 0; i < 3 && pawns.Count == 0; i++)
			{
				List<Pawn> all = PawnGroupMakerUtility.GeneratePawns(parms, warnOnZeroResults: false).ToList();
				foreach (Pawn p in all) { if (p.RaceProps.Humanlike) { pawns.Add(p); } else { Find.WorldPawns.PassToWorld(p, PawnDiscardDecideMode.Decide); } }
				if (pawns.Count == 0) { ThreatsComponent.Log($"small group: {f.Name} gave {all.Count} pawns, none humanlike, try {i + 1}"); }
			}
			int keep = Mathf.Min(pawns.Count, Rand.RangeInclusive(min, max));
			foreach (Pawn extra in pawns.Skip(keep).ToList()) { Find.WorldPawns.PassToWorld(extra, PawnDiscardDecideMode.Decide); }
			return pawns.Take(keep).ToList();
		}

		public static List<Pawn> SpawnAtEdge(List<Pawn> pawns, Map map)
		{
			IntVec3 entry = IntVec3.Invalid;
			bool found = pawns.Count > 0 && (RCellFinder.TryFindRandomPawnEntryCell(out entry, map, CellFinder.EdgeRoadChance_Hostile)
				|| CellFinder.TryFindRandomEdgeCellWith(c => c.Standable(map) && !c.Fogged(map), map, CellFinder.EdgeRoadChance_Neutral, out entry));
			if (!found)
			{
				if (pawns.Count > 0) { ThreatsComponent.Log($"spawn at edge: no entry cell for {pawns.Count} pawns"); }
				foreach (Pawn p in pawns) { Find.WorldPawns.PassToWorld(p, PawnDiscardDecideMode.Decide); }
				return new List<Pawn>();
			}
			foreach (Pawn p in pawns) { GenSpawn.Spawn(p, CellFinder.RandomClosewalkCellNear(entry, map, 5), map); }
			return pawns;
		}

		// Silver on the ground near a cell. Whatever finds no room is owed and placed at the trade spot later.
		public static void GiveSilver(Map map, IntVec3 near, int amount)
		{
			int left = PlaceSilver(map, near, amount);
			if (left <= 0 || Data == null) { return; }
			// One balance: silver owed on another map is paid here too, never dropped.
			Data.owedSilver += left;
			Data.owedSilverMap = map;
			ThreatsComponent.Log($"silver owed: {Data.owedSilver}");
		}

		// Returns the amount that found no room.
		public static int PlaceSilver(Map map, IntVec3 near, int amount)
		{
			while (amount > 0)
			{
				Thing silver = ThingMaker.MakeThing(ThingDefOf.Silver);
				int count = Mathf.Min(amount, ThingDefOf.Silver.stackLimit);
				silver.stackCount = count;
				if (!GenPlace.TryPlaceThing(silver, near, map, ThingPlaceMode.Near))
				{
					// Part of the stack may have merged into silver nearby.
					int placed = count - (silver.Destroyed ? 0 : silver.stackCount);
					if (!silver.Destroyed && !silver.Spawned) { silver.Destroy(); }
					return amount - placed;
				}
				amount -= count;
			}
			return 0;
		}

		// Released ransom prisoners: still on the map half a day later (walled in, or the way closed after payment),
		// they slip away like any envoy.
		private static void Departures(VariantsData d, int now)
		{
			for (int i = d.departing.Count - 1; i >= 0; i--)
			{
				Pawn p = d.departing[i];
				if (p == null || p.Dead || p.Destroyed || p.guest?.Released != true)
				{
					// Recaptured (or gone): no longer an envoy, doors and peace end with the release.
					if (p != null && ThreatsComponent.Get != null && ThreatsComponent.Get.envoys.Remove(p)) { p.MapHeld?.reachability.ClearCache(); }
					Forget(d, i);
					continue;
				}
				if (p.MapHeld == null) { Forget(d, i); continue; }
				if (now - d.departingTicks[i] < GenDate.TicksPerDay / 2) { continue; }
				// Carried or downed: wait until on its feet again.
				if (p.Spawned && !p.Downed) { p.ExitMap(false, Rot4.Invalid); Forget(d, i); }
			}
		}

		private static void Forget(VariantsData d, int i)
		{
			d.departing.RemoveAt(i);
			d.departingTicks.RemoveAt(i);
		}

		private static void PayOwedSilver(VariantsData d)
		{
			if (d.owedSilver <= 0) { return; }
			// The home it was owed to is gone: pay it at the main home instead.
			if (!ValidHome(d.owedSilverMap)) { d.owedSilverMap = Candidates.MainHome(); }
			if (d.owedSilverMap == null) { return; }
			d.owedSilver = PlaceSilver(d.owedSilverMap, DropCellFinder.TradeDropSpot(d.owedSilverMap), d.owedSilver);
			if (d.owedSilver <= 0) { d.owedSilverMap = null; }
		}

		public static void Schedule(Faction f, Map map, float delayDays, float factor, string label)
		{
			Data?.delayed.Add(new DelayedRaid { faction = f, map = map, tick = Find.TickManager.TicksGame + Mathf.RoundToInt(delayDays * GenDate.TicksPerDay), factor = factor, label = label });
			ThreatsComponent.Log($"delayed raid by {f.Name} in {delayDays:F1} days, factor {factor:F1}");
		}

		public static void Tick(int now)
		{
			VariantsData d = Data;
			if (d == null) { return; }
			Settings st = SettlementThreatsMod.Settings;
			PayOwedSilver(d);
			Departures(d, now);
			foreach (DelayedRaid r in d.delayed.Where(r => now >= r.tick).ToList())
			{
				d.delayed.Remove(r);
				if (!Candidates.UsableFaction(r.faction) || !ValidHome(r.map)) { ThreatsComponent.Log($"delayed raid by {r.faction?.Name} dropped"); continue; }
				Contraband.Raid(r.faction, r.map, r.factor, r.label);
			}
			Turncoats.Tick(now);
			Saboteurs.Tick(now);
			Blockade.Tick(now);
			Ransom.Tick(now);
		}

		// The variants the event director may pick now (ThreatsComponent.TryEvent); each kind keeps its earliest day and cooldown.
		public static void AddPicks(int now, List<ThreatsComponent.EventPick> picks)
		{
			Settings st = SettlementThreatsMod.Settings;
			VariantsData d = Data;
			Map home = Candidates.MainHome();
			if (d == null || home == null) { return; }
			float days = GenDate.DaysPassedSinceSettleFloat;
			if (st.saboteursEnabled && d.saboteurTick < 0 && days >= st.saboteurMinDays && now - d.lastSaboteurTick >= st.saboteurCooldownDays * GenDate.TicksPerDay)
			{
				picks.Add(new ThreatsComponent.EventPick { name = "saboteurs", weight = 1f / st.saboteurMtbDays, start = () => Saboteurs.TrySchedule(home, null) });
			}
			if (st.blockadeEnabled && d.blockade == null && days >= st.blockadeMinDays && now - d.lastBlockadeTick >= st.blockadeCooldownDays * GenDate.TicksPerDay)
			{
				picks.Add(new ThreatsComponent.EventPick { name = "blockade", weight = 1f / st.blockadeMtbDays, start = () => Blockade.TryStart(home, null) });
			}
			if (st.ransomEnabled && d.ransom == null && days >= st.ransomMinDays && now - d.lastRansomTick >= st.ransomCooldownDays * GenDate.TicksPerDay)
			{
				picks.Add(new ThreatsComponent.EventPick { name = "ransom", weight = 1f / st.ransomMtbDays, start = () => Ransom.TryStart(home, null) });
			}
			if (st.scoutsEnabled && days >= st.scoutMinDays && now - d.lastScoutTick >= st.scoutCooldownDays * GenDate.TicksPerDay)
			{
				picks.Add(new ThreatsComponent.EventPick { name = "scouts", weight = 1f / st.scoutMtbDays, start = () => Scouts.TryStart(home, null) });
			}
		}

		public static void EnvoyAttacked(Pawn envoy)
		{
			RansomRun r = Data?.ransom;
			if (r != null && (r.messenger == envoy || r.prisoner == envoy)) { Ransom.Refuse("ST_RansomAttacked".Translate()); }
		}

		public static void RemoveLetters(string kind) =>
			Find.LetterStack.LettersListForReading.OfType<ChoiceLetter_Variant>().Where(l => l.kind == kind).ToList().ForEach(l => Find.LetterStack.RemoveLetter(l));

		public static void SendChoice(string kind, string title, string text, LookTargets look, Faction f, int timeout)
		{
			var letter = (ChoiceLetter_Variant)LetterMaker.MakeLetter(title, text, DefOfs.ST_VariantChoice, look, f);
			letter.kind = kind;
			letter.StartTimeout(timeout);
			Find.LetterStack.ReceiveLetter(letter);
		}
	}

	// ---------------------------------------------------------------- Turncoats

	// Some raiders of a big raid offer to switch sides for silver (or to just walk away for half).
	public static class Turncoats
	{
		public const string Kind = "Turncoats";
		public const int LetterDelay = 1000;
		public const int LandingWait = 5000;

		// requireSpawned false: drop-pod raiders are still in their pods when the lords are made.
		public static bool Eligible(Pawn p, Faction f, bool requireSpawned = true) =>
			p != null && (p.Spawned || !requireSpawned) && !p.Dead && !p.Destroyed && !p.Downed && f != null && p.Faction == f
			&& f.HostileTo(Faction.OfPlayer) && !f.defeated && p.RaceProps.Humanlike && !p.IsPrisoner && !p.IsSlave
			&& f.leader != p && p.royalty?.AllTitlesForReading.Any() != true && (p.guest == null || p.guest.Recruitable)
			&& !p.IsQuestLodger() && !p.IsQuestHelper() && !QuestUtility.IsReservedByQuestOrQuestBeingGenerated(p)
			&& !ThreatsComponent.Envoys.Contains(p);

		public static int PriceOf(IEnumerable<Pawn> pawns) =>
			Mathf.RoundToInt(pawns.Sum(p => p.MarketValue) * SettlementThreatsMod.Settings.turncoatPriceFactor / 10f) * 10;

		// From the MakeLords postfix: the raid is on the map and has its lords.
		public static void Notify_RaidLords(IncidentParms parms, List<Pawn> pawns)
		{
			Settings st = SettlementThreatsMod.Settings;
			VariantsData d = Variants.Data;
			Map map = parms?.target as Map;
			Faction f = parms?.faction;
			if (!st.turncoatsEnabled || d == null || d.turncoats != null || RaidMotives.IsSilent || map == null || !map.IsPlayerHome
				|| f == null || !f.HostileTo(Faction.OfPlayer) || !f.def.humanlikeFaction || pawns == null) { return; }
			List<Pawn> humans = pawns.Where(p => p.RaceProps.Humanlike).ToList();
			if (humans.Count < 5 || !Rand.Chance(st.turncoatChance)) { return; }
			TryOffer(f, map, humans);
		}

		public static bool TryOffer(Faction f, Map map, List<Pawn> raiders)
		{
			VariantsData d = Variants.Data;
			if (d == null || d.turncoats != null) { return false; }
			List<Pawn> pool = raiders.Where(p => Eligible(p, f, requireSpawned: false)).InRandomOrder().ToList();
			int share = Mathf.RoundToInt(raiders.Count * Rand.Range(0.2f, 0.35f));
			int n = Mathf.Min(3, share, pool.Count, raiders.Count - 1);
			if (n < 1) { return false; }
			List<Pawn> pick = pool.Where(p => p.GetLord() != null).Take(n).ToList();
			if (pick.Count == 0) { return false; }
			int now = Find.TickManager.TicksGame;
			d.turncoats = new TurncoatOffer { faction = f, map = map, pawns = pick, lords = pick.Select(p => p.GetLord()).ToList(), price = PriceOf(pick), letterTick = now + LetterDelay };
			ThreatsComponent.Log($"turncoats in raid of {f.Name}: {string.Join(", ", pick.Select(p => p.LabelShort))}, price {d.turncoats.price}");
			return true;
		}

		// Never the whole raid: if no other able raider is left in their lords (landed or still in a pod), one turncoat stays an attacker.
		public static List<Pawn> Valid(TurncoatOffer o)
		{
			if (!Variants.ValidHome(o.map)) { return new List<Pawn>(); }
			List<Pawn> v = o.pawns.Where(p => Eligible(p, o.faction) && p.Map == o.map && o.InRaidLord(p)).ToList();
			bool others = o.lords.Where(l => l != null).SelectMany(l => l.ownedPawns).Distinct()
				.Any(p => !v.Contains(p) && p.MapHeld == o.map && !p.Dead && !p.Downed && p.Faction == o.faction); // MapHeld: still in a drop pod counts
			if (!others && v.Count > 0) { v.RemoveAt(v.Count - 1); }
			return v;
		}

		// Still on their way in (drop pods) or on the map: not dead, not gone, still of the raiding faction.
		private static bool AnyPending(TurncoatOffer o) => o.pawns.Any(p => Eligible(p, o.faction, requireSpawned: false) && p.MapHeld == o.map && o.InRaidLord(p));

		public static void Tick(int now)
		{
			VariantsData d = Variants.Data;
			TurncoatOffer o = d?.turncoats;
			if (o == null) { return; }
			if (!Variants.ValidHome(o.map)) { End("map gone"); return; }
			List<Pawn> v = Valid(o);
			if (!o.asked)
			{
				if (now < o.letterTick) { return; }
				if (v.Count == 0)
				{
					if (!AnyPending(o) || now > o.letterTick + LandingWait) { End("no turncoats left"); }
					return;
				}
				o.asked = true;
				o.deadlineTick = now + Variants.AnswerTicks;
				o.price = PriceOf(v);
				string names = string.Join(", ", v.Select(p => p.LabelShort));
				Variants.SendChoice(Kind, "ST_TurncoatTitle".Translate(), "ST_TurncoatBody".Translate(o.faction.Name, v.Count, names, o.price, o.HalfPrice), new LookTargets(v), o.faction, Variants.AnswerTicks);
				return;
			}
			if (v.Count == 0) { End("no turncoats left"); return; }
			if (now > o.deadlineTick) { End("no answer"); }
		}

		public static void End(string why)
		{
			VariantsData d = Variants.Data;
			if (d?.turncoats == null) { return; }
			d.turncoats = null;
			Variants.RemoveLetters(Kind);
			ThreatsComponent.Log("turncoats ended: " + why);
		}

		public static void Recruit()
		{
			TurncoatOffer o = Variants.Data?.turncoats;
			if (o == null) { return; }
			List<Pawn> v = Valid(o);
			int price = PriceOf(v);
			if (v.Count == 0 || !o.asked || Find.TickManager.TicksGame > o.deadlineTick || Candidates.SilverOn(o.map) < price) { return; }
			Candidates.TakeSilver(o.map, price);
			foreach (Pawn p in v)
			{
				p.jobs?.EndCurrentJob(JobCondition.InterruptForced);
				p.SetFaction(Faction.OfPlayer);
			}
			Messages.Message("ST_TurncoatJoined".Translate(v.Count, price), new LookTargets(v), MessageTypeDefOf.PositiveEvent);
			End($"{v.Count} joined for {price}");
		}

		public static void Leave()
		{
			TurncoatOffer o = Variants.Data?.turncoats;
			if (o == null) { return; }
			List<Pawn> v = Valid(o);
			int price = Mathf.Max(1, PriceOf(v) / 2);
			if (v.Count == 0 || !o.asked || Find.TickManager.TicksGame > o.deadlineTick || Candidates.SilverOn(o.map) < price) { return; }
			Candidates.TakeSilver(o.map, price);
			foreach (Pawn p in v)
			{
				// Notify_PawnLost, not RemovePawn: the raid's lord must notice, and end if no one is left.
				p.GetLord()?.Notify_PawnLost(p, PawnLostCondition.ForcedToJoinOtherLord);
				p.jobs?.EndCurrentJob(JobCondition.InterruptForced);
				ThreatsComponent.Get.envoys.Add(p);
			}
			LordMaker.MakeNewLord(o.faction, new LordJob_LeaveInPeace(), o.map, v);
			Messages.Message("ST_TurncoatLeft".Translate(v.Count, price), new LookTargets(v), MessageTypeDefOf.PositiveEvent);
			End($"{v.Count} left for {price}");
		}
	}

	// Every MakeLords: the base one and the overrides that do not call it. An override that calls base runs this twice
	// for one raid; the parms reference tells the second call apart.
	[HarmonyPatch]
	public static class Patch_RaidMakeLords
	{
		private static IncidentParms lastParms;

		public static IEnumerable<System.Reflection.MethodBase> TargetMethods()
		{
			var args = new[] { typeof(IncidentParms), typeof(List<Pawn>) };
			foreach (System.Type t in AccessTools.AllTypes())
			{
				if (!typeof(RaidStrategyWorker).IsAssignableFrom(t)) { continue; }
				System.Reflection.MethodInfo m = AccessTools.DeclaredMethod(t, nameof(RaidStrategyWorker.MakeLords), args);
				if (m != null && !m.IsAbstract) { yield return m; }
			}
		}

		// Bound by position: overrides may name their parameters differently.
		public static void Postfix(IncidentParms __0, List<Pawn> __1)
		{
			IncidentParms parms = __0;
			List<Pawn> pawns = __1;
			if (parms == null || ReferenceEquals(parms, lastParms)) { return; }
			lastParms = parms;
			try { Turncoats.Notify_RaidLords(parms, pawns); }
			catch (System.Exception e) { Log.ErrorOnce("[SettlementThreats] turncoats failed: " + e, 0x5E7A21); }
		}
	}

	// ---------------------------------------------------------------- Saboteurs

	// A few raiders sneak in at night, set fire to power and stockpiles, and run.
	public static class Saboteurs
	{
		public static void Tick(int now)
		{
			Settings st = SettlementThreatsMod.Settings;
			VariantsData d = Variants.Data;
			if (d.saboteurTick >= 0)
			{
				if (now < d.saboteurTick) { return; }
				Faction f = d.saboteurFaction;
				Map map = d.saboteurMap;
				d.saboteurTick = -1;
				d.saboteurFaction = null;
				d.saboteurMap = null;
				if (!Candidates.UsableFaction(f) || !Variants.ValidHome(map)) { ThreatsComponent.Log("saboteurs: faction or map gone"); return; }
				Arrive(f, map);
				return;
			}
			// A new night is picked by the event director (Variants.AddPicks).
		}

		// The night after: around 23h plus 0..3 hours, local time.
		public static bool TrySchedule(Map home, Faction forced)
		{
			VariantsData d = Variants.Data;
			Faction f = forced ?? Variants.PickHostile(home);
			if (d == null || f == null || d.saboteurTick >= 0) { return false; }
			int now = Find.TickManager.TicksGame;
			float hour = GenLocalDate.HourFloat(home);
			float wait = (23f - hour + 24f) % 24f + Rand.Range(0f, 3f);
			d.saboteurTick = now + Mathf.RoundToInt(wait * GenDate.TicksPerHour);
			d.saboteurFaction = f;
			d.saboteurMap = home;
			d.lastSaboteurTick = now;
			d.lastMajorTick = now;
			ThreatsComponent.Log($"saboteurs of {f.Name} in {wait:F1} h");
			return true;
		}

		// Producers by power draw, not by comp class: HSK replaces CompPowerPlant with its own fueled comps.
		private static bool IsPowerTarget(Building b) =>
			b.TryGetComp<CompPowerBattery>() != null || (b.PowerComp is CompPowerTrader t && t.Props.PowerConsumption < 0f);

		public static List<Thing> Targets(Map map)
		{
			var power = map.listerBuildings.allBuildingsColonist.Where(b => IsPowerTarget(b) && (b.FlammableNow || b.TryGetComp<CompBreakdownable>()?.BrokenDown == false)).Cast<Thing>();
			var stock = map.listerThings.ThingsInGroup(ThingRequestGroup.HaulableEver).Where(t => t.Spawned && t.IsInAnyStorage() && t.FlammableNow && t.MarketValue * t.stackCount >= 50f)
				.OrderByDescending(t => t.MarketValue * t.stackCount).Take(20);
			return power.InRandomOrder().Concat(stock.InRandomOrder()).ToList();
		}

		public static bool Arrive(Faction f, Map map)
		{
			Settings st = SettlementThreatsMod.Settings;
			List<Thing> targets = Targets(map);
			if (targets.Count == 0) { ThreatsComponent.Log("saboteurs: nothing to burn"); return false; }
			List<Pawn> pawns = Variants.SpawnAtEdge(Variants.SmallGroup(f, map, st.saboteurPointsFactor, 1, 3), map);
			if (pawns.Count == 0) { ThreatsComponent.Log("saboteurs: no pawns"); return false; }
			LordMaker.MakeNewLord(f, new LordJob_Sabotage(targets), map, pawns);
			Find.LetterStack.ReceiveLetter("ST_SaboteursTitle".Translate(), "ST_SaboteursBody".Translate(f.Name, pawns.Count), LetterDefOf.ThreatSmall, new LookTargets(pawns), f);
			ThreatsComponent.Log($"saboteurs of {f.Name}: {pawns.Count} pawns, {targets.Count} targets");
			return true;
		}
	}

	public class LordJob_Sabotage : LordJob
	{
		public const int MaxIgnitions = 2;
		public List<Thing> targets = new List<Thing>();
		public List<Thing> done = new List<Thing>();
		public int ignitions;
		// Hit points of a non-flammable target when a smashing saboteur was sent: only damage dealt since then counts.
		// Saved, so a reload in the middle of the smashing keeps the progress.
		public Dictionary<Thing, int> startHp = new Dictionary<Thing, int>();
		private List<Thing> hpKeys;
		private List<int> hpValues;

		public LordJob_Sabotage() { }
		public LordJob_Sabotage(List<Thing> targets) { this.targets = targets; }

		public override bool AddFleeToil => false;

		public bool Finished => ignitions >= MaxIgnitions || targets.All(t => t == null || t.Destroyed || done.Contains(t));

		public override StateGraph CreateGraph()
		{
			var graph = new StateGraph();
			var sabotage = new LordToil_Sabotage();
			graph.AddToil(sabotage);
			graph.StartingToil = sabotage;
			var exit = new LordToil_ExitMap(LocomotionUrgency.Jog, canDig: false, interruptCurrentJob: true);
			graph.AddToil(exit);
			var leave = new Transition(sabotage, exit);
			leave.AddTrigger(new Trigger_Memo(LordToil_Sabotage.DoneMemo));
			leave.AddTrigger(new Trigger_TicksPassed(GenDate.TicksPerHour * 3));
			leave.AddTrigger(new Trigger_PawnHarmed());
			leave.AddPostAction(new TransitionAction_EndAllJobs());
			graph.AddTransition(leave);
			// Walled in, or too slow: dig out like any raider.
			var digOut = new LordToil_ExitMap(LocomotionUrgency.Jog, canDig: true, interruptCurrentJob: true);
			graph.AddToil(digOut);
			CargoThieves.AddStuckExit(graph, exit, digOut);
			return graph;
		}

		public override void ExposeData()
		{
			Scribe_Collections.Look(ref targets, "targets", LookMode.Reference);
			Scribe_Collections.Look(ref done, "done", LookMode.Reference);
			Scribe_Values.Look(ref ignitions, "ignitions");
			Scribe_Collections.Look(ref startHp, "startHp", LookMode.Reference, LookMode.Value, ref hpKeys, ref hpValues);
			if (Scribe.mode == LoadSaveMode.PostLoadInit)
			{
				startHp ??= new Dictionary<Thing, int>();
				startHp.RemoveAll(kv => kv.Key == null);
				targets ??= new List<Thing>();
				targets.RemoveAll(t => t == null);
				done ??= new List<Thing>();
				done.RemoveAll(t => t == null);
			}
		}
	}

	public class LordToil_Sabotage : LordToil
	{
		public const string DoneMemo = "ST_SabotageDone";
		private const int Interval = 120;
		private Dictionary<Pawn, Thing> current = new Dictionary<Pawn, Thing>();
		private Dictionary<Thing, int> tries = new Dictionary<Thing, int>();

		private LordJob_Sabotage Job => (LordJob_Sabotage)lord.LordJob;

		public override bool AllowSatisfyLongNeeds => false;

		public override void UpdateAllDuties()
		{
			foreach (Pawn p in lord.ownedPawns) { p.mindState.duty = new PawnDuty(DutyDefOf.Defend, p.Position, 4f); }
		}

		// A smashed target: lost a quarter of its hit points to the saboteurs since they were sent.
		private bool Wrecked(Thing t) =>
			!t.FlammableNow && Job.startHp.TryGetValue(t, out int hp) && hp - t.HitPoints >= t.MaxHitPoints / 4;

		private static bool Broken(Thing t) => t.TryGetComp<CompBreakdownable>()?.BrokenDown == true;

		public override void LordToilTick()
		{
			if (Find.TickManager.TicksGame % Interval != 0) { return; }
			LordJob_Sabotage job = Job;
			foreach (KeyValuePair<Pawn, Thing> kv in current.ToList())
			{
				Thing t = kv.Value;
				if (t.Destroyed || t.IsBurning() || Wrecked(t) || (!t.FlammableNow && Broken(t)))
				{
					if (!job.done.Contains(t))
					{
						job.done.Add(t); job.ignitions++;
						if (!t.Destroyed && !t.IsBurning()) { CompBreakdownable bd = t.TryGetComp<CompBreakdownable>(); if (bd != null && !bd.BrokenDown) { bd.DoBreakdown(); } }
						// Broken is enough: stop smashing (a melee job never ends on its own).
						if (kv.Key.CurJobDef == JobDefOf.AttackMelee && kv.Key.CurJob.targetA.Thing == t) { kv.Key.jobs.EndCurrentJob(JobCondition.InterruptForced); }
						ThreatsComponent.Log($"saboteur {(t.IsBurning() ? "set fire to" : "wrecked")} {t.LabelShort}");
					}
					current.Remove(kv.Key);
				}
				else if (kv.Key.CurJobDef != JobDefOf.Ignite && kv.Key.CurJobDef != JobDefOf.AttackMelee)
				{
					current.Remove(kv.Key);
					// Abandoned: damage from anyone else until the next saboteur comes does not count.
					job.startHp.Remove(t);
					tries[t] = tries.TryGetValue(t) + 1;
					if (tries[t] >= 2) { job.done.Add(t); }
				}
			}
			if (job.Finished) { lord.ReceiveMemo(DoneMemo); return; }
			foreach (Pawn p in lord.ownedPawns)
			{
				if (!p.Spawned || p.Downed || current.ContainsKey(p)) { continue; }
				Thing target = job.targets.Where(t => t != null && t.Spawned && !t.IsBurning() && (t.FlammableNow || !Broken(t)) && !job.done.Contains(t) && !current.ContainsValue(t)
					&& p.CanReach(t, PathEndMode.Touch, Danger.Deadly)).OrderBy(t => t.Position.DistanceToSquared(p.Position)).FirstOrDefault();
				if (target == null) { continue; }
				// Steel generators (HSK) do not burn: those are smashed until they break down.
				Job ignite = JobMaker.MakeJob(target.FlammableNow ? JobDefOf.Ignite : JobDefOf.AttackMelee, target);
				ignite.expiryInterval = GenDate.TicksPerHour;
				p.jobs.StartJob(ignite, JobCondition.InterruptForced);
				current[p] = target;
				if (!target.FlammableNow && !job.startHp.ContainsKey(target)) { job.startHp[target] = target.HitPoints; }
				p.mindState.duty = new PawnDuty(DutyDefOf.Defend, target.Position, 4f);
			}
			if (current.Count == 0 && lord.ownedPawns.All(p => !p.Spawned || p.Downed || !job.targets.Any(t => t != null && t.Spawned && !t.IsBurning() && (t.FlammableNow || !Broken(t)) && !job.done.Contains(t) && p.CanReach(t, PathEndMode.Touch, Danger.Deadly))))
			{
				lord.ReceiveMemo(DoneMemo);
			}
		}
	}

	// ---------------------------------------------------------------- Blockade

	// A camp near the colony: no traders or visitors until they leave, are paid off or are broken.
	public static class Blockade
	{
		public const string Kind = "Blockade";
		public const string TollMemo = "ST_TollPaid";

		public static bool Blocks(Map map)
		{
			BlockadeRun b = Variants.Data?.blockade;
			return b != null && b.map == map && Variants.ValidHome(map) && !b.paid && !b.broken && Hostile(b) && b.lord != null && map.lordManager.lords.Contains(b.lord)
				&& b.lord.CurLordToil is LordToil_DefendPoint;
		}

		public static bool Hostile(BlockadeRun b) => b.faction != null && !b.faction.defeated && b.faction.HostileTo(Faction.OfPlayer);

		public static int TollFor(Map map) => Mathf.Clamp(Mathf.RoundToInt(map.wealthWatcher.WealthTotal * 0.01f / 10f) * 10, 300, 3000);

		public static bool TryStart(Map home, Faction forced)
		{
			VariantsData d = Variants.Data;
			Faction f = forced ?? Variants.PickHostile(home);
			if (d == null || f == null || d.blockade != null) { return false; }
			int now = Find.TickManager.TicksGame;
			int lasts = Mathf.RoundToInt(SettlementThreatsMod.Settings.blockadeDays * GenDate.TicksPerDay);
			d.blockade = new BlockadeRun { faction = f, map = home, toll = TollFor(home), endTick = now + lasts + GenDate.TicksPerDay * 2 };
			RaidStrategyWorker_Blockade.next = d.blockade;
			bool ok;
			try { ok = Contraband.Raid(f, home, SettlementThreatsMod.Settings.blockadePointsFactor, "ST_BlockadeTitle".Translate(f.Name), DefOfs.ST_Blockade); }
			finally { RaidStrategyWorker_Blockade.next = null; }
			if (!ok || d.blockade.lord == null) { d.blockade = null; ThreatsComponent.Log("blockade: raid failed"); return false; }
			d.lastBlockadeTick = now;
			d.lastMajorTick = now;
			return true;
		}

		public static void Tick(int now)
		{
			VariantsData d = Variants.Data;
			BlockadeRun b = d.blockade;
			if (b == null) { return; }
			if (!Variants.ValidHome(b.map)) { End("map gone"); return; }
			if (b.lord == null || !b.map.lordManager.lords.Contains(b.lord))
			{
				if (!b.paid && !b.broken) { Messages.Message("ST_BlockadeLifted".Translate(b.faction?.Name), MessageTypeDefOf.NeutralEvent); }
				End(b.broken ? "broken" : b.paid ? "paid" : "time");
				return;
			}
			if (now > b.endTick) { End("stuck"); return; }
			if (!b.paid && !b.broken && !Hostile(b))
			{
				// Peace or a defeated faction: the camp packs up and leaves, no reward and no toll.
				b.lord.ReceiveMemo(TollMemo);
				Messages.Message("ST_BlockadeLifted".Translate(b.faction?.Name), MessageTypeDefOf.NeutralEvent);
				End("peace");
				return;
			}
			if (!b.asked && b.lord.ownedPawns.Any(p => p.Spawned))
			{
				b.asked = true;
				Variants.SendChoice(Kind, "ST_BlockadeTollTitle".Translate(b.faction.Name), "ST_BlockadeTollBody".Translate(b.faction.Name, b.toll, SettlementThreatsMod.Settings.blockadeDays.ToString("F0")),
					new LookTargets(b.lord.ownedPawns), b.faction, GenDate.TicksPerDay);
			}
		}

		public static void Pay()
		{
			BlockadeRun b = Variants.Data?.blockade;
			if (b == null || b.paid || !Blocks(b.map) || Candidates.SilverOn(b.map) < b.toll) { return; }
			Candidates.TakeSilver(b.map, b.toll);
			b.paid = true;
			b.lord.ReceiveMemo(TollMemo);
			Variants.RemoveLetters(Kind);
			Messages.Message("ST_BlockadePaid".Translate(b.faction.Name, b.toll), MessageTypeDefOf.NeutralEvent);
		}

		public static void Notify_Broken(Lord lord)
		{
			BlockadeRun b = Variants.Data?.blockade;
			if (b == null || b.lord != lord || b.broken || b.paid) { return; }
			b.broken = true;
			Variants.RemoveLetters(Kind);
			// Queued now, not when the camp is gone: the reward must not hang on a lord that a save could lose.
			if (Variants.ValidHome(b.map))
			{
				IncidentParms parms = StorytellerUtility.DefaultParmsNow(IncidentCategoryDefOf.Misc, b.map);
				parms.forced = true;
				Find.Storyteller.incidentQueue.Add(IncidentDefOf.TraderCaravanArrival, Find.TickManager.TicksGame + GenDate.TicksPerDay, parms, GenDate.TicksPerDay);
			}
			Messages.Message("ST_BlockadeBroken".Translate(b.faction?.Name), MessageTypeDefOf.PositiveEvent);
		}

		public static void End(string why)
		{
			VariantsData d = Variants.Data;
			if (d?.blockade == null) { return; }
			d.blockade = null;
			Variants.RemoveLetters(Kind);
			ThreatsComponent.Log("blockade ended: " + why);
		}
	}

	public class RaidStrategyWorker_Blockade : RaidStrategyWorker
	{
		public static BlockadeRun next;

		protected override LordJob MakeLordJob(IncidentParms parms, Map map, List<Pawn> pawns, int raidSeed)
		{
			IntVec3 from = parms.spawnCenter.IsValid ? parms.spawnCenter : pawns[0].PositionHeld;
			IntVec3 camp = RCellFinder.FindSiegePositionFrom(from, map);
			return new LordJob_Blockade(camp, Mathf.RoundToInt(SettlementThreatsMod.Settings.blockadeDays * GenDate.TicksPerDay));
		}

		public override void MakeLords(IncidentParms parms, List<Pawn> pawns)
		{
			base.MakeLords(parms, pawns);
			Lord lord = pawns.FirstOrDefault()?.GetLord();
			if (next != null && lord?.LordJob is LordJob_Blockade) { next.lord = lord; }
			ThingDef meal = ThingDefOf.MealSurvivalPack;
			foreach (Pawn p in pawns)
			{
				if (p.inventory == null) { continue; }
				Thing food = ThingMaker.MakeThing(meal);
				food.stackCount = 4;
				p.inventory.innerContainer.TryAdd(food);
			}
		}
	}

	public class LordJob_Blockade : LordJob
	{
		private IntVec3 camp;
		private int durationTicks;

		public LordJob_Blockade() { }
		public LordJob_Blockade(IntVec3 camp, int durationTicks) { this.camp = camp; this.durationTicks = durationTicks; }

		public override bool AddFleeToil => false;

		// A camp that loses its last pawns is destroyed before the fraction trigger can fire.
		public override void Notify_PawnLost(Pawn p, PawnLostCondition condition)
		{
			if (condition != PawnLostCondition.Incapped && condition != PawnLostCondition.Killed && condition != PawnLostCondition.MadePrisoner) { return; }
			if (!(lord.CurLordToil is LordToil_DefendPoint) || lord.numPawnsEverGained <= 0) { return; }
			if (lord.numPawnsLostViolently * 2 >= lord.numPawnsEverGained) { Blockade.Notify_Broken(lord); }
		}

		public override StateGraph CreateGraph()
		{
			var graph = new StateGraph();
			var hold = new LordToil_DefendPoint(camp, 14f, 8f);
			graph.AddToil(hold);
			graph.StartingToil = hold;
			var exit = new LordToil_ExitMap(LocomotionUrgency.Jog, canDig: true, interruptCurrentJob: true);
			graph.AddToil(exit);

			var done = new Transition(hold, exit);
			done.AddTrigger(new Trigger_TicksPassed(durationTicks));
			done.AddTrigger(new Trigger_Memo(Blockade.TollMemo));
			done.AddTrigger(new Trigger_BecameNonHostileToPlayer());
			done.AddPostAction(new TransitionAction_EndAllJobs());
			graph.AddTransition(done);

			var broken = new Transition(hold, exit);
			broken.AddTrigger(new Trigger_FractionPawnsLost(0.5f));
			broken.AddPreAction(new TransitionAction_Custom(() => Blockade.Notify_Broken(lord)));
			broken.AddPostAction(new TransitionAction_EndAllJobs());
			graph.AddTransition(broken);
			return graph;
		}

		public override void ExposeData()
		{
			Scribe_Values.Look(ref camp, "camp");
			Scribe_Values.Look(ref durationTicks, "durationTicks");
		}
	}

	// No trader caravans, visitors or travellers while a blockade holds the map.
	[HarmonyPatch(typeof(IncidentWorker), nameof(IncidentWorker.CanFireNow))]
	public static class Patch_BlockadeNoVisitors
	{
		public static void Postfix(IncidentWorker __instance, IncidentParms parms, ref bool __result)
		{
			if (!__result || !(__instance is IncidentWorker_NeutralGroup) || !(parms?.target is Map map)) { return; }
			if (Blockade.Blocks(map)) { __result = false; }
		}
	}

	// ---------------------------------------------------------------- Ransom

	// A prisoner's faction sends a messenger with silver for them.
	public static class Ransom
	{
		public const string Kind = "Ransom";

		public static bool Eligible(Pawn p, VariantsData d) =>
			p.IsPrisonerOfColony && p.guest?.Released != true && !p.Dead && !p.Downed && p.Spawned && p.RaceProps.Humanlike
			&& p.Faction != null && !p.Faction.IsPlayer && !p.Faction.defeated && !p.Faction.Hidden && p.Faction.def.humanlikeFaction
			&& Find.WorldObjects.Settlements.Any(s => s.Faction == p.Faction)
			&& !p.IsQuestLodger() && !QuestUtility.IsReservedByQuestOrQuestBeingGenerated(p)
			&& !d.ransomedIds.Contains(p.ThingID) && !ThreatsComponent.Envoys.Contains(p)
			&& ThreatsComponent.Get.wanted?.pawn != p;

		public static int PriceOf(Pawn p) => Mathf.Max(50, Mathf.RoundToInt(p.MarketValue * SettlementThreatsMod.Settings.ransomPriceFactor / 10f) * 10);

		public static bool TryStart(Map home, Pawn forced)
		{
			VariantsData d = Variants.Data;
			if (d == null || d.ransom != null) { return false; }
			Pawn prisoner = forced ?? home.mapPawns.PrisonersOfColonySpawned.Where(p => Eligible(p, d)).RandomElementWithFallback();
			if (prisoner == null || !Eligible(prisoner, d)) { ThreatsComponent.Log("ransom: no prisoner"); return false; }
			// He stays two checks past the deadline, so a timeout is always seen as "no answer" while he is still here.
			Pawn messenger = Messenger.Spawn(prisoner.Faction, home, Variants.AnswerTicks * 2 + 2 * 2500);
			if (messenger == null) { ThreatsComponent.Log("ransom: no entry cell"); return false; }
			int now = Find.TickManager.TicksGame;
			d.ransom = new RansomRun { faction = prisoner.Faction, map = home, prisoner = prisoner, messenger = messenger, price = PriceOf(prisoner), deadlineTick = now + Variants.AnswerTicks * 2 };
			d.lastRansomTick = now;
			d.lastMajorTick = now;
			Variants.SendChoice(Kind, "ST_RansomTitle".Translate(prisoner.LabelShort), "ST_RansomBody".Translate(prisoner.Faction.Name, prisoner.LabelShort, d.ransom.price, messenger.LabelShort),
				new LookTargets(messenger, prisoner), prisoner.Faction, Variants.AnswerTicks * 2);
			ThreatsComponent.Log($"ransom for {prisoner.LabelShort} from {prisoner.Faction.Name}: {d.ransom.price}");
			return true;
		}

		// The offer still stands: the prisoner is held, the messenger waits, the answer is not late.
		// Shared by the letter, both answers and Tick.
		public static bool Live(RansomRun r) => Standing(r) && Find.TickManager.TicksGame <= r.deadlineTick;

		// Everything but the deadline: a run that breaks before its deadline ends quietly, with no retaliation.
		public static bool Standing(RansomRun r) =>
			r != null && r.faction != null && !r.faction.defeated && Variants.ValidHome(r.map)
			// An imperial messenger is still in his drop pod when the letter comes: MapHeld, not Spawned.
			&& r.messenger != null && !r.messenger.Dead && !r.messenger.IsPrisoner
			&& r.messenger.Faction == r.faction && r.messenger.MapHeld == r.map && r.messenger.GetLord()?.LordJob is LordJob_Messenger mj && !mj.Leaving
			&& r.prisoner != null && !r.prisoner.Dead && r.prisoner.IsPrisonerOfColony && r.prisoner.guest?.Released != true
			&& r.prisoner.Faction == r.faction && r.prisoner.MapHeld == r.map;

		// Which part of Standing failed, for the log.
		private static string Why(RansomRun r)
		{
			Pawn m = r.messenger, q = r.prisoner;
			string prisoner = q == null ? "no prisoner" : $"prisoner dead {q.Dead}, held {q.IsPrisonerOfColony}, released {q.guest?.Released == true}, faction {q.Faction?.Name}, on map {q.MapHeld == r.map}";
			string messenger = m == null ? "no messenger" : $"messenger dead {m.Dead}, prisoner {m.IsPrisoner}, faction {m.Faction?.Name}, on map {m.MapHeld == r.map}, lord {m.GetLord()?.LordJob?.GetType().Name ?? "none"}, leaving {(m.GetLord()?.LordJob as LordJob_Messenger)?.Leaving}";
			return $"{messenger}; {prisoner}; run faction {r.faction?.Name}, defeated {r.faction?.defeated}, home {Variants.ValidHome(r.map)}";
		}

		// Accept also needs both on their feet and the prisoner on the map.
		public static bool CanAccept(RansomRun r) =>
			Live(r) && r.messenger.Spawned && !r.messenger.Downed && r.prisoner.Spawned && !r.prisoner.Downed;

		public static void Tick(int now)
		{
			RansomRun r = Variants.Data.ransom;
			if (r == null) { return; }
			if (!Variants.ValidHome(r.map) || r.prisoner == null || r.prisoner.Dead || !r.prisoner.IsPrisonerOfColony) { Close("prisoner gone"); return; }
			if (r.prisoner.guest?.Released == true) { Close("prisoner released by the colony"); return; }
			if (r.prisoner.Faction != r.faction || r.faction.defeated) { Close("prisoner's faction changed"); return; }
			if (r.messenger != null && r.messenger.IsPrisonerOfColony) { Refuse("ST_RansomAttacked".Translate()); return; }
			// The offer must still stand (prisoner here, messenger alive); he stays past the deadline, so a timeout
			// is still seen as "no answer" (retaliation roll, prisoner remembered).
			if (!Standing(r)) { Close("offer gone: " + Why(r)); return; }
			if (now >= r.deadlineTick) { Refuse("ST_NoAnswer".Translate()); }
		}

		// The player's "no" from the letter: only while the offer stands.
		public static void RefuseByPlayer()
		{
			if (Live(Variants.Data?.ransom)) { Refuse("ST_RansomNo".Translate()); }
		}

		public static void Accept()
		{
			VariantsData d = Variants.Data;
			RansomRun r = d?.ransom;
			if (!CanAccept(r)) { return; }
			Pawn p = r.prisoner;
			// As an envoy the prisoner may open the colony's doors, prison doors too. He must be able to walk off
			// the map that way, or the deal cannot be done.
			ThreatsComponent.Get.envoys.Add(p);
			IntVec3 at = r.messenger.Position;
			Messenger.releasing = p;
			try
			{
				r.map.reachability.ClearCache();
				// The whole map edge, not a sample of exit spots: a far edge counts too.
				if (!r.map.reachability.CanReachMapEdge(p.Position, TraverseParms.For(p, Danger.Deadly, TraverseMode.ByPawn, canBashDoors: false)))
				{
					ThreatsComponent.Get.envoys.Remove(p);
					Messages.Message("ST_RansomNoExit".Translate(p.LabelShort), p, MessageTypeDefOf.RejectInput, false);
					return;
				}
				Variants.GiveSilver(r.map, at, r.price);
				// Released like a vanilla prisoner and walks off the map; walled in later, he slips away (Variants.Tick).
				GenGuest.PrisonerRelease(p);
			}
			finally
			{
				Messenger.releasing = null;
				r.map.reachability.ClearCache();
			}
			d.departing.Add(p);
			d.departingTicks.Add(Find.TickManager.TicksGame);
			// The messenger leaves in peace: he stays an envoy until he is off the map.
			r.messenger.GetLord()?.ReceiveMemo(Messenger.LeaveMemo);
			// Goodwill comes from vanilla when the freed prisoner leaves the map.
			d.ransomedIds.Add(p.ThingID);
			Messages.Message("ST_RansomPaid".Translate(r.faction.Name, p.LabelShort, r.price), new LookTargets(at, r.map), MessageTypeDefOf.PositiveEvent);
			Close("paid");
		}

		public static void Refuse(string why)
		{
			VariantsData d = Variants.Data;
			RansomRun r = d?.ransom;
			if (r == null) { return; }
			Messenger.SendAway(r.messenger);
			Messages.Message("ST_RansomRefused".Translate(r.faction.Name, r.prisoner?.LabelShort ?? "?", why), MessageTypeDefOf.NeutralEvent);
			if (Candidates.UsableFaction(r.faction) && Rand.Chance(0.35f))
			{
				Variants.Schedule(r.faction, r.map, Rand.Range(2f, 4f), 1f, "ST_RansomRaid".Translate(r.faction.Name, r.prisoner?.LabelShort ?? "?"));
			}
			if (r.prisoner != null) { d.ransomedIds.Add(r.prisoner.ThingID); }
			Close("refused: " + why);
		}

		private static void Close(string why)
		{
			VariantsData d = Variants.Data;
			if (d?.ransom == null) { return; }
			d.ransom = null;
			Variants.RemoveLetters(Kind);
			ThreatsComponent.Log("ransom ended: " + why);
		}
	}

	// ---------------------------------------------------------------- Scouts

	// A few scouts look the colony over and leave. If they get home, a raid follows.
	public static class Scouts
	{
		public static bool TryStart(Map home, Faction forced)
		{
			VariantsData d = Variants.Data;
			Faction f = forced ?? Variants.PickHostile(home);
			if (d == null || f == null) { return false; }
			if (!RCellFinder.TryFindRandomSpotJustOutsideColony(home.Center, home, out IntVec3 spot)) { spot = home.Center; }
			List<Pawn> pawns = Variants.SpawnAtEdge(Variants.SmallGroup(f, home, 0.3f, 2, 4), home);
			if (pawns.Count == 0) { ThreatsComponent.Log("scouts: no pawns"); return false; }
			int observe = Mathf.RoundToInt(Rand.Range(2f, 4f) * GenDate.TicksPerHour);
			LordMaker.MakeNewLord(f, new LordJob_Scout(f, home, spot, observe), home, pawns);
			int now = Find.TickManager.TicksGame;
			d.lastScoutTick = now;
			d.lastMajorTick = now;
			Find.LetterStack.ReceiveLetter("ST_ScoutsTitle".Translate(f.Name), "ST_ScoutsBody".Translate(f.Name, pawns.Count), LetterDefOf.ThreatSmall, new LookTargets(pawns), f);
			ThreatsComponent.Log($"scouts of {f.Name}: {pawns.Count}, observe {observe} ticks at {spot}");
			return true;
		}

		public static void Report(LordJob_Scout job)
		{
			Settings st = SettlementThreatsMod.Settings;
			ThreatsComponent.Log($"scouts of {job.faction?.Name}: observed {job.observed}, escaped {job.escaped}");
			if (job.observed && job.escaped > 0 && Candidates.UsableFaction(job.faction) && Variants.ValidHome(job.map))
			{
				if (Rand.Chance(st.scoutRaidChance)) { Variants.Schedule(job.faction, job.map, Rand.Range(1f, 2f), st.scoutRaidFactor, "ST_ScoutsRaid".Translate(job.faction.Name)); }
				return;
			}
			if (job.faction != null) { Messages.Message("ST_ScoutsLost".Translate(job.faction.Name), MessageTypeDefOf.PositiveEvent, false); }
		}
	}

	public class LordJob_Scout : LordJob
	{
		public Faction faction;
		public Map map;
		private IntVec3 spot;
		private int observeTicks;
		public bool observed;
		public int escaped;
		private bool reported;

		public LordJob_Scout() { }
		public LordJob_Scout(Faction faction, Map map, IntVec3 spot, int observeTicks)
		{
			this.faction = faction;
			this.map = map;
			this.spot = spot;
			this.observeTicks = observeTicks;
		}

		public override bool AddFleeToil => false;

		public override StateGraph CreateGraph()
		{
			var graph = new StateGraph();
			var travel = new LordToil_Travel(spot);
			graph.AddToil(travel);
			graph.StartingToil = travel;
			var watch = new LordToil_DefendPoint(spot, 6f, 4f);
			graph.AddToil(watch);
			var exit = new LordToil_ExitMap(LocomotionUrgency.Jog, canDig: false, interruptCurrentJob: true);
			graph.AddToil(exit);

			var arrived = new Transition(travel, watch);
			arrived.AddTrigger(new Trigger_Memo("TravelArrived"));
			graph.AddTransition(arrived);

			var seen = new Transition(watch, exit);
			seen.AddTrigger(new Trigger_TicksPassed(observeTicks));
			seen.AddPreAction(new TransitionAction_Custom(() => observed = true));
			seen.AddPostAction(new TransitionAction_EndAllJobs());
			graph.AddTransition(seen);

			// The spot is out of reach, or the walk takes too long: watch from where they stand.
			var late = new Transition(travel, watch);
			late.AddTrigger(new Trigger_TicksPassed(GenDate.TicksPerHour * 8));
			late.AddPreAction(new TransitionAction_Custom(() =>
			{
				Pawn any = lord?.ownedPawns.FirstOrDefault(p => p.Spawned);
				if (any != null) { watch.SetDefendPoint(any.Position); }
			}));
			late.AddPostAction(new TransitionAction_EndAllJobs());
			graph.AddTransition(late);

			var flee = new Transition(travel, exit);
			flee.AddSources(watch);
			flee.AddTrigger(new Trigger_PawnHarmed());
			flee.AddPostAction(new TransitionAction_EndAllJobs());
			graph.AddTransition(flee);
			// Walled in, or too slow: dig out like any raider.
			var digOut = new LordToil_ExitMap(LocomotionUrgency.Jog, canDig: true, interruptCurrentJob: true);
			graph.AddToil(digOut);
			CargoThieves.AddStuckExit(graph, exit, digOut);
			return graph;
		}

		public override void Notify_PawnLost(Pawn p, PawnLostCondition condition)
		{
			if (condition == PawnLostCondition.ExitedMap) { escaped++; }
		}

		public override void Notify_LordDestroyed()
		{
			if (reported) { return; }
			reported = true;
			Scouts.Report(this);
		}

		public override void ExposeData()
		{
			Scribe_References.Look(ref faction, "faction");
			Scribe_References.Look(ref map, "map");
			Scribe_Values.Look(ref spot, "spot");
			Scribe_Values.Look(ref observeTicks, "observeTicks");
			Scribe_Values.Look(ref observed, "observed");
			Scribe_Values.Look(ref escaped, "escaped");
			Scribe_Values.Look(ref reported, "reported");
		}
	}

	// ---------------------------------------------------------------- Letter

	public class ChoiceLetter_Variant : ChoiceLetter
	{
		public string kind;

		private bool Live
		{
			get
			{
				VariantsData d = Variants.Data;
				if (d == null) { return false; }
				switch (kind)
				{
					case Turncoats.Kind: return d.turncoats != null && d.turncoats.asked && Turncoats.Valid(d.turncoats).Count > 0;
					case Blockade.Kind: return d.blockade != null && Blockade.Blocks(d.blockade.map);
					case Ransom.Kind: return Ransom.Live(d.ransom);
					default: return false;
				}
			}
		}

		public override IEnumerable<DiaOption> Choices
		{
			get
			{
				if (ArchivedOnly || !Live)
				{
					yield return Option_Close;
					yield break;
				}
				VariantsData d = Variants.Data;
				switch (kind)
				{
					case Turncoats.Kind:
					{
						TurncoatOffer o = d.turncoats;
						int price = Turncoats.PriceOf(Turncoats.Valid(o));
						var join = new DiaOption("ST_TurncoatOptJoin".Translate(price)) { action = Turncoats.Recruit, resolveTree = true };
						if (Candidates.SilverOn(o.map) < price) { join.Disable("ST_NeedMapSilver".Translate(price)); }
						yield return join;
						var leave = new DiaOption("ST_TurncoatOptLeave".Translate(Mathf.Max(1, price / 2))) { action = Turncoats.Leave, resolveTree = true };
						if (Candidates.SilverOn(o.map) < Mathf.Max(1, price / 2)) { leave.Disable("ST_NeedMapSilver".Translate(Mathf.Max(1, price / 2))); }
						yield return leave;
						yield return new DiaOption("ST_TurncoatOptRefuse".Translate()) { action = () => Turncoats.End("refused"), resolveTree = true };
						break;
					}
					case Blockade.Kind:
					{
						BlockadeRun b = d.blockade;
						var pay = new DiaOption("ST_BlockadeOptPay".Translate(b.toll)) { action = Blockade.Pay, resolveTree = true };
						if (Candidates.SilverOn(b.map) < b.toll) { pay.Disable("ST_NeedMapSilver".Translate(b.toll)); }
						yield return pay;
						yield return new DiaOption("ST_BlockadeOptRefuse".Translate()) { action = () => Variants.RemoveLetters(Blockade.Kind), resolveTree = true };
						break;
					}
					case Ransom.Kind:
					{
						RansomRun r = d.ransom;
						var accept = new DiaOption("ST_RansomOptAccept".Translate(r.price)) { action = Ransom.Accept, resolveTree = true };
						if (!Ransom.CanAccept(r)) { accept.Disable("ST_RansomNotReady".Translate()); }
						yield return accept;
						yield return new DiaOption("ST_RansomOptRefuse".Translate()) { action = Ransom.RefuseByPlayer, resolveTree = true };
						break;
					}
				}
				yield return Option_Postpone;
			}
		}

		public override bool CanShowInLetterStack => base.CanShowInLetterStack && Live;

		public override void ExposeData()
		{
			base.ExposeData();
			Scribe_Values.Look(ref kind, "kind");
		}
	}
}
