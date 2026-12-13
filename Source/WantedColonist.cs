using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace SettlementThreats
{
	public enum WantedStage
	{
		Asked,          // the faction's letter waits for an answer
		HuntersComing,  // the bounty hunters raid at nextTick
	}

	public enum WantedReason { Deserter, Criminal, Grudge }

	// One wanted colonist: a non-hostile faction with a settlement nearby wants one colonist back. Hand them over
	// (part of the bounty, goodwill up), buy them free, or refuse: goodwill drops and bounty hunters come to down
	// the colonist and carry them off. If the faction turns hostile, its settlement also becomes a problem.
	public class WantedRun : IExposable
	{
		public WantedStage stage;
		public WantedReason reason;
		public Faction faction;
		public Settlement settlement;
		public Pawn pawn;
		public Map map;
		public int bounty;
		public int deadlineTick;
		public int nextTick;
		public Faction hunters;
		public int tries;

		public int Reward => Mathf.RoundToInt(bounty * 0.5f / 10f) * 10;
		public int Payoff => bounty;

		public void ExposeData()
		{
			Scribe_Values.Look(ref stage, "stage");
			Scribe_Values.Look(ref reason, "reason");
			Scribe_References.Look(ref faction, "faction");
			Scribe_References.Look(ref settlement, "settlement");
			Scribe_References.Look(ref pawn, "pawn");
			Scribe_References.Look(ref map, "map");
			Scribe_Values.Look(ref bounty, "bounty");
			Scribe_Values.Look(ref deadlineTick, "deadlineTick");
			Scribe_Values.Look(ref nextTick, "nextTick");
			Scribe_References.Look(ref hunters, "hunters");
			Scribe_Values.Look(ref tries, "tries");
		}
	}

	public static class WantedColonist
	{
		private const int AnswerTicks = GenDate.TicksPerDay / 2;

		private static readonly string[] CriminalWords = { "criminal", "thief", "murder", "convict", "prisoner", "gang", "smuggl", "assassin", "pirate", "raider", "bandit", "outlaw", "scammer", "con artist", "drug", "slaver", "mercenary" };

		public static bool Active => ThreatsComponent.Get?.wanted != null;

		// Non-hostile humanlike factions' settlements on the colony's layer within reach (twice the threat range).
		public static List<(Settlement s, float days)> NearFriendly(Map home)
		{
			Settings st = SettlementThreatsMod.Settings;
			var result = new List<(Settlement, float)>();
			foreach (Settlement s in Find.WorldObjects.Settlements)
			{
				Faction f = s.Faction;
				if (f == null || f.IsPlayer || f.defeated || f.temporary || f.Hidden || !f.def.humanlikeFaction || f.HostileTo(Faction.OfPlayer)) { continue; }
				if (s.Tile.Layer != home.Tile.Layer || Find.WorldGrid.ApproxDistanceInTiles(home.Tile, s.Tile) > st.maxTiles * 2f) { continue; }
				int ticks = CaravanArrivalTimeEstimator.EstimatedTicksToArrive(s.Tile, home.Tile, null);
				float days = ticks / (float)GenDate.TicksPerDay;
				if (ticks <= 0 || days > st.maxTravelDays * 2f) { continue; }
				result.Add((s, days));
			}
			return result;
		}

		public static bool IsCriminal(Pawn p)
		{
			foreach (BackstoryDef b in new[] { p.story?.Childhood, p.story?.Adulthood })
			{
				if (b == null) { continue; }
				if (b.spawnCategories != null && b.spawnCategories.Any(c => c == "Pirate" || c == "Criminal")) { return true; }
				string text = (b.defName + " " + b.title + " " + b.titleShort).ToLowerInvariant();
				if (CriminalWords.Any(w => text.Contains(w))) { return true; }
			}
			return false;
		}

		public static bool CanBeWanted(Pawn p) =>
			p != null && p.IsFreeColonist && !p.Dead && p.RaceProps.Humanlike && !p.IsQuestLodger() && p.DevelopmentalStage.Adult()
			&& ThreatsComponent.Get?.wanted?.pawn != p;

		// A recruited pawn of the faction's own kind (a deserter) first, then a colonist with a criminal past,
		// else anyone the faction holds a grudge against.
		public static Pawn PickPawn(Faction f, Map home, out WantedReason reason)
		{
			List<Pawn> pawns = home.mapPawns.FreeColonistsSpawned.Where(CanBeWanted).ToList();
			Pawn p = pawns.Where(x => x.kindDef?.defaultFactionDef == f.def).RandomElementWithFallback();
			if (p != null) { reason = WantedReason.Deserter; return p; }
			p = pawns.Where(IsCriminal).RandomElementWithFallback();
			if (p != null) { reason = WantedReason.Criminal; return p; }
			reason = WantedReason.Grudge;
			return pawns.RandomElementWithFallback();
		}

		public static int Bounty(Pawn p)
		{
			float value = p.MarketValue * SettlementThreatsMod.Settings.wantedBountyFactor;
			return Mathf.Clamp(Mathf.RoundToInt(value / 50f) * 50, 300, 6000);
		}

		// Settlement and pawn are for debug actions and tests; null picks them.
		public static bool TryStart(Settlement forced, Pawn forcedPawn)
		{
			ThreatsComponent comp = ThreatsComponent.Get;
			Map home = Candidates.MainHome();
			if (comp == null || home == null || comp.wanted != null) { return false; }
			Settlement s = forced;
			if (s == null)
			{
				List<(Settlement s, float days)> near = NearFriendly(home);
				if (near.Count == 0) { ThreatsComponent.Log("wanted: no friendly settlement in reach"); return false; }
				s = near.RandomElement().s;
			}
			WantedReason reason = WantedReason.Grudge;
			Pawn pawn = forcedPawn ?? PickPawn(s.Faction, home, out reason);
			if (forcedPawn != null) { reason = forcedPawn.kindDef?.defaultFactionDef == s.Faction.def ? WantedReason.Deserter : IsCriminal(forcedPawn) ? WantedReason.Criminal : WantedReason.Grudge; }
			if (pawn == null) { ThreatsComponent.Log("wanted: no colonist to want"); return false; }
			var run = new WantedRun
			{
				stage = WantedStage.Asked,
				reason = reason,
				faction = s.Faction,
				settlement = s,
				pawn = pawn,
				map = home,
				bounty = Bounty(pawn),
				deadlineTick = Find.TickManager.TicksGame + AnswerTicks,
			};
			comp.wanted = run;
			Variants.MarkMajor();
			comp.lastWantedTick = Find.TickManager.TicksGame;
			string why = reason switch
			{
				WantedReason.Deserter => "ST_WantedDeserter".Translate(pawn.LabelShort, s.Faction.Name),
				WantedReason.Criminal => "ST_WantedCriminal".Translate(pawn.LabelShort, s.LabelCap),
				_ => "ST_WantedGrudge".Translate(pawn.LabelShort, s.LabelCap),
			};
			string text = "ST_WantedBody".Translate(s.Faction.Name, s.LabelCap, why, pawn.LabelShort, run.Reward, run.Payoff, SettlementThreatsMod.Settings.wantedGoodwill);
			var letter = (ChoiceLetter_Wanted)LetterMaker.MakeLetter("ST_WantedTitle".Translate(pawn.LabelShort), text, DefOfs.ST_WantedChoice, new LookTargets(pawn), s.Faction);
			letter.StartTimeout(AnswerTicks);
			Find.LetterStack.ReceiveLetter(letter);
			ThreatsComponent.Log($"wanted: {s.Faction.Name} ({s.LabelCap}) wants {pawn.LabelShort} ({reason}), bounty {run.bounty}");
			return true;
		}

		public static bool CanHandOver(WantedRun run) =>
			run?.pawn != null && !run.pawn.Dead && run.pawn.Spawned && run.pawn.Map == run.map && run.pawn.IsFreeColonist;

		// The colonist goes with the faction: they hold them (vanilla kidnapped list, so a rescue is possible);
		// the colony gets part of the bounty and goodwill.
		public static void HandOver()
		{
			ThreatsComponent comp = ThreatsComponent.Get;
			WantedRun run = comp?.wanted;
			if (run == null || run.stage != WantedStage.Asked || !CanHandOver(run)) { return; }
			RemoveLetters();
			Pawn p = run.pawn;
			IntVec3 spot = DropCellFinder.TradeDropSpot(run.map);
			run.faction.kidnapped.Kidnap(p, null);
			if (run.Reward > 0)
			{
				Thing silver = ThingMaker.MakeThing(ThingDefOf.Silver);
				silver.stackCount = run.Reward;
				DropPodUtility.DropThingsNear(spot, run.map, new[] { silver }, forbid: false);
			}
			run.faction.TryAffectGoodwillWith(Faction.OfPlayer, SettlementThreatsMod.Settings.wantedGoodwill / 2, canSendMessage: true);
			comp.wanted = null;
			Messages.Message("ST_WantedHandedOver".Translate(p.LabelShort, run.faction.Name, run.Reward), new TargetInfo(spot, run.map), MessageTypeDefOf.NeutralEvent);
			ThreatsComponent.Log($"wanted: {p.LabelShort} handed to {run.faction.Name}, reward {run.Reward}");
		}

		public static void PayOff()
		{
			ThreatsComponent comp = ThreatsComponent.Get;
			WantedRun run = comp?.wanted;
			if (run == null || run.stage != WantedStage.Asked || run.map == null || Candidates.SilverOn(run.map) < run.Payoff) { return; }
			RemoveLetters();
			Candidates.TakeSilver(run.map, run.Payoff);
			comp.wanted = null;
			Messages.Message("ST_WantedPaidOff".Translate(run.faction.Name, run.Payoff, run.pawn.LabelShort), MessageTypeDefOf.PositiveEvent);
			ThreatsComponent.Log($"wanted: paid off {run.Payoff}");
		}

		// The colony keeps the colonist: goodwill drops, and bounty hunters come. The faction itself hunts if it is
		// now hostile (and its settlement becomes a problem); else the bounty goes to a hostile faction.
		public static void Refuse()
		{
			ThreatsComponent comp = ThreatsComponent.Get;
			WantedRun run = comp?.wanted;
			if (run == null || run.stage != WantedStage.Asked) { return; }
			RemoveLetters();
			Settings st = SettlementThreatsMod.Settings;
			run.faction.TryAffectGoodwillWith(Faction.OfPlayer, -st.wantedGoodwill, canSendMessage: true, canSendHostilityLetter: true);
			bool hostile = run.faction.HostileTo(Faction.OfPlayer);
			run.hunters = hostile ? run.faction : PickHunters(run.faction);
			if (hostile && st.threatsEnabled && comp.problems.Count == 0 && run.settlement != null && !run.settlement.Destroyed && Candidates.UsableFaction(run.faction))
			{
				comp.StartProblem(run.settlement, Candidates.PickKind(run.faction, run.map), run.map, Candidates.Tribute(run.map), "ST_WantedProblemWhy".Translate(run.pawn.LabelShort));
			}
			if (run.hunters == null) { End(comp, "no faction to hunt"); return; }
			run.stage = WantedStage.HuntersComing;
			run.nextTick = Find.TickManager.TicksGame + Mathf.RoundToInt(Rand.Range(2f, 4f) * GenDate.TicksPerDay);
			Find.LetterStack.ReceiveLetter("ST_WantedRefusedTitle".Translate(run.pawn.LabelShort),
				"ST_WantedRefusedBody".Translate(run.faction.Name, run.pawn.LabelShort, run.hunters.Name, run.bounty),
				LetterDefOf.ThreatSmall, new LookTargets(run.pawn), run.faction);
			ThreatsComponent.Log($"wanted: refused, hunters {run.hunters.Name} in {(run.nextTick - Find.TickManager.TicksGame) / (float)GenDate.TicksPerDay:F1} days");
		}

		// A hostile humanlike faction that takes the bounty: pirates first.
		public static Faction PickHunters(Faction not) =>
			Find.FactionManager.AllFactionsListForReading.Where(f => f != not && Candidates.UsableFaction(f))
				.OrderByDescending(f => f.def.permanentEnemy).ThenBy(_ => Rand.Value).FirstOrDefault();

		public static bool SendHunters(WantedRun run)
		{
			IncidentParms parms = StorytellerUtility.DefaultParmsNow(IncidentCategoryDefOf.ThreatBig, run.map);
			parms.faction = run.hunters;
			parms.forced = true;
			parms.points = Mathf.Max(parms.points, StorytellerUtility.GlobalPointsMin()) * SettlementThreatsMod.Settings.wantedRaidFactor;
			parms.raidStrategy = DefOfs.ST_BountyHunt;
			parms.raidArrivalMode = PawnsArrivalModeDefOf.EdgeWalkIn;
			parms.raidNeverFleeIndividual = true;
			parms.customLetterLabel = "ST_WantedHuntersTitle".Translate(run.pawn.LabelShort);
			parms.customLetterText = "ST_WantedHuntersBody".Translate(run.hunters.Name, run.pawn.LabelShort);
			RaidStrategyWorker_BountyHunt.nextTarget = run.pawn;
			bool ok;
			try { ok = RaidMotives.Silent(() => IncidentDefOf.RaidEnemy.Worker.TryExecute(parms)); }
			finally { RaidStrategyWorker_BountyHunt.nextTarget = null; }
			ThreatsComponent.Log($"wanted: hunters {run.hunters.Name} for {run.pawn.LabelShort}, points {parms.points:F0}, ok {ok}");
			return ok;
		}

		private static void End(ThreatsComponent comp, string why)
		{
			RemoveLetters();
			comp.wanted = null;
			ThreatsComponent.Log("wanted ended: " + why);
		}

		public static void Tick(int now)
		{
			ThreatsComponent comp = ThreatsComponent.Get;
			WantedRun run = comp?.wanted;
			if (run == null) { return; }
			if (run.pawn == null || run.pawn.Dead || run.pawn.Destroyed || run.pawn.Faction != Faction.OfPlayer) { End(comp, "pawn gone"); return; }
			if (run.faction == null || run.faction.defeated) { End(comp, "faction gone"); return; }
			if (run.map == null || !Find.Maps.Contains(run.map))
			{
				Map home = run.stage == WantedStage.Asked ? null : Candidates.MainHome();
				if (home == null) { End(comp, "colony map gone"); return; }
				run.map = home;
			}
			switch (run.stage)
			{
				case WantedStage.Asked:
					if (now > run.deadlineTick) { Refuse(); }
					break;
				case WantedStage.HuntersComing:
					if (now < run.nextTick) { break; }
					if (!Candidates.UsableFaction(run.hunters)) { End(comp, "hunters gone"); break; }
					// The hunters wait while the colonist is away from home (caravan, other map).
					if (!run.pawn.Spawned || run.pawn.Map != run.map) { run.nextTick = now + GenDate.TicksPerDay; break; }
					if (SendHunters(run)) { End(comp, "hunters sent"); }
					else if (++run.tries >= 3) { End(comp, "hunters raid failed 3 times"); }
					else { run.nextTick = now + GenDate.TicksPerDay; }
					break;
			}
		}

		public static void RemoveLetters() =>
			Find.LetterStack.LettersListForReading.OfType<ChoiceLetter_Wanted>().ToList().ForEach(l => Find.LetterStack.RemoveLetter(l));
	}

	// Bounty hunters: the cannibal kidnap assault aimed at one colonist; they leave once they have them (or they died).
	public class RaidStrategyWorker_BountyHunt : RaidStrategyWorker
	{
		public static Pawn nextTarget;

		protected override LordJob MakeLordJob(IncidentParms parms, Map map, List<Pawn> pawns, int raidSeed) =>
			new LordJob_CannibalRaid(parms.faction, 1) { target = nextTarget };
	}

	public class ChoiceLetter_Wanted : ChoiceLetter
	{
		public override IEnumerable<DiaOption> Choices
		{
			get
			{
				WantedRun run = ThreatsComponent.Get?.wanted;
				if (ArchivedOnly || run == null || run.stage != WantedStage.Asked)
				{
					yield return Option_Close;
					yield break;
				}
				var hand = new DiaOption("ST_WantedOptHandOver".Translate(run.pawn.LabelShort, run.Reward)) { action = WantedColonist.HandOver, resolveTree = true };
				if (!WantedColonist.CanHandOver(run)) { hand.Disable("ST_WantedNotHere".Translate(run.pawn.LabelShort)); }
				yield return hand;
				var pay = new DiaOption("ST_WantedOptPay".Translate(run.Payoff)) { action = WantedColonist.PayOff, resolveTree = true };
				if (run.map == null || Candidates.SilverOn(run.map) < run.Payoff) { pay.Disable("ST_NeedMapSilver".Translate(run.Payoff)); }
				yield return pay;
				yield return new DiaOption("ST_WantedOptRefuse".Translate()) { action = WantedColonist.Refuse, resolveTree = true };
				yield return Option_Postpone;
			}
		}

		public override bool CanShowInLetterStack => base.CanShowInLetterStack && ThreatsComponent.Get?.wanted?.stage == WantedStage.Asked;
	}
}
