using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace SettlementThreats
{
	public enum ContrabandKind { Organs, Cybernetics, Drugs, Weapons }

	public enum ContrabandStage
	{
		Offered,      // the smuggler's letter waits for an answer
		Waiting,      // the cargo is down; the police come at nextTick
		PoliceAsked,  // the police letter waits for an answer
		OwnersComing, // the owners raid at nextTick
		OwnersOffer,  // the owners' courier offers to buy the cargo back; waits for an answer
	}

	// One contraband drop: a smuggler's cargo stolen from a hostile faction (the owners), wanted by a
	// non-hostile lawful faction (the police). Accepting brings the cargo down; the police then ask for it,
	// and the owners come for it if the colony kept it.
	public class ContrabandRun : IExposable
	{
		public ContrabandStage stage;
		public ContrabandKind kind;
		public Faction owners;
		public Faction police;
		public Settlement ownersHome;
		public Map map;
		public List<Thing> cargo = new List<Thing>();
		public int value;
		public int deadlineTick;
		public int nextTick;
		public bool policeFought;
		// What was dropped, by def: the police want this much back, whatever stacks it ended up in.
		public List<ThingDef> needDefs = new List<ThingDef>();
		public List<int> needCounts = new List<int>();
		public int goodwill;
		public int ownersTries;
		public bool buybackAsked;
		public int Buyback => Mathf.RoundToInt(value * SettlementThreatsMod.Settings.contrabandBuybackFactor / 10f) * 10;

		public void ExposeData()
		{
			Scribe_Values.Look(ref stage, "stage");
			Scribe_Values.Look(ref kind, "kind");
			Scribe_References.Look(ref owners, "owners");
			Scribe_References.Look(ref police, "police");
			Scribe_References.Look(ref ownersHome, "ownersHome");
			Scribe_References.Look(ref map, "map");
			Scribe_Collections.Look(ref cargo, "cargo", LookMode.Reference);
			Scribe_Values.Look(ref value, "value");
			Scribe_Values.Look(ref deadlineTick, "deadlineTick");
			Scribe_Values.Look(ref nextTick, "nextTick");
			Scribe_Values.Look(ref policeFought, "policeFought");
			Scribe_Collections.Look(ref needDefs, "needDefs", LookMode.Def);
			Scribe_Collections.Look(ref needCounts, "needCounts", LookMode.Value);
			Scribe_Values.Look(ref goodwill, "goodwill");
			Scribe_Values.Look(ref ownersTries, "ownersTries");
			Scribe_Values.Look(ref buybackAsked, "buybackAsked");
			if (Scribe.mode == LoadSaveMode.PostLoadInit)
			{
				cargo ??= new List<Thing>();
				cargo.RemoveAll(t => t == null);
				needDefs ??= new List<ThingDef>();
				needCounts ??= new List<int>();
				if (needCounts.Count != needDefs.Count) { needDefs.Clear(); needCounts.Clear(); }
			}
		}
	}

	public static class Contraband
	{
		private const int AnswerTicks = GenDate.TicksPerDay / 2;

		private static readonly string[] OrganDefs = { "Heart", "Lung", "Kidney", "Liver" };
		private static readonly string[] ProstheticDefs = { "SimpleProstheticArm", "SimpleProstheticLeg", "SimpleProstheticHeart", "CochlearImplant", "DenturesSimple" };
		private static readonly string[] BionicDefs = { "BionicArm", "BionicLeg", "BionicEye", "BionicEar", "BionicSpine", "BionicHeart", "BionicStomach", "BionicJaw" };
		private static readonly string[] LowDrugDefs = { "SmokeleafJoint", "PsychiteTea", "Beer", "Ambrosia" };
		private static readonly string[] HighDrugDefs = { "Yayo", "Flake", "GoJuice", "WakeUp", "Luciferium", "Ambrosia" };

		public static bool Active => ThreatsComponent.Get?.contraband != null;

		// Lawful faction that wants the cargo: not hostile to the player, not the owners, highest tech first.
		public static Faction PickPolice(Faction owners) =>
			Find.FactionManager.AllFactionsListForReading
				.Where(f => f != owners && !f.IsPlayer && !f.defeated && !f.temporary && !f.Hidden && f.def.humanlikeFaction && !f.def.permanentEnemy && !f.HostileTo(Faction.OfPlayer))
				.OrderByDescending(f => (int)f.def.techLevel).ThenByDescending(f => f.PlayerGoodwill).FirstOrDefault();

		// Owners: a hostile faction with a settlement in reach, else any hostile faction with a settlement.
		public static Settlement PickOwnersHome(Map home)
		{
			List<(Settlement s, float days)> near = Candidates.Near(home);
			if (near.Count > 0) { return near.RandomElement().s; }
			return Find.WorldObjects.Settlements.Where(s => Candidates.UsableFaction(s.Faction) && s.Tile.Layer == home.Tile.Layer).RandomElementWithFallback();
		}

		public static int CargoValue(Map map)
		{
			Settings st = SettlementThreatsMod.Settings;
			return Mathf.Clamp(Mathf.RoundToInt(map.wealthWatcher.WealthTotal * st.contrabandValueFactor / 100f) * 100, 1500, 20000);
		}

		public static List<ContrabandKind> KindsFor(TechLevel tech)
		{
			var kinds = new List<ContrabandKind> { ContrabandKind.Organs, ContrabandKind.Drugs, ContrabandKind.Weapons };
			if (tech >= TechLevel.Industrial) { kinds.Add(ContrabandKind.Cybernetics); }
			return kinds.Where(k => Candidates_(k, tech).Count > 0).ToList();
		}

		private static List<ThingDef> Named(IEnumerable<string> names) =>
			names.Select(n => DefDatabase<ThingDef>.GetNamedSilentFail(n)).Where(d => d != null).ToList();

		// The defs a cargo of this kind is made from, for the owners' tech level.
		private static List<ThingDef> Candidates_(ContrabandKind kind, TechLevel tech)
		{
			switch (kind)
			{
				case ContrabandKind.Organs: return Named(OrganDefs);
				case ContrabandKind.Cybernetics: return Named(tech >= TechLevel.Spacer ? BionicDefs : ProstheticDefs);
				case ContrabandKind.Drugs: return Named(tech >= TechLevel.Industrial ? HighDrugDefs : LowDrugDefs);
				default:
					return DefDatabase<ThingDef>.AllDefsListForReading.Where(d => d.IsWeapon && d.category == ThingCategory.Item && d.tradeability != Tradeability.None
						&& !d.destroyOnDrop && d.techLevel <= tech && d.techLevel >= TechLevel.Neolithic && d.BaseMarketValue >= 100f && d.BaseMarketValue <= 3000f
						&& d.weaponTags != null && !d.weaponTags.Contains("TurretGun") && d.thingSetMakerTags?.Contains("SingleUseWeapon") != true).ToList();
			}
		}

		public static List<Thing> MakeCargo(ContrabandKind kind, TechLevel tech, int value)
		{
			var result = new List<Thing>();
			List<ThingDef> defs = Candidates_(kind, tech);
			if (defs.Count == 0) { return result; }
			float left = value;
			for (int i = 0; i < 40 && left > 0f; i++)
			{
				ThingDef def = defs.RandomElement();
				ThingDef stuff = def.MadeFromStuff ? GenStuff.RandomStuffByCommonalityFor(def) : null;
				Thing t = ThingMaker.MakeThing(def, stuff);
				t.TryGetComp<CompQuality>()?.SetQuality(QualityUtility.GenerateQualityTraderItem(), ArtGenerationContext.Outsider);
				float unit = Mathf.Max(1f, t.MarketValue);
				// Skip single items far above what is left (a masterwork rifle on a 1500 cargo), unless nothing fits.
				if (unit > Mathf.Max(left, value * 0.25f) * 1.5f && (i < 39 || result.Count > 0)) { t.Destroy(); continue; }
				if (def.stackLimit > 1) { t.stackCount = Mathf.Clamp(Mathf.CeilToInt(Mathf.Min(left, value / 3f) / unit), 1, def.stackLimit); }
				left -= unit * t.stackCount;
				result.Add(t);
			}
			return result;
		}

		// ownersHome and kind are for debug actions and tests; null picks them.
		public static bool TryStart(Settlement forcedOwners, ContrabandKind? forcedKind)
		{
			ThreatsComponent comp = ThreatsComponent.Get;
			Map home = Candidates.MainHome();
			if (comp == null || home == null || comp.contraband != null) { return false; }
			Settlement ownersHome = forcedOwners ?? PickOwnersHome(home);
			if (ownersHome == null) { ThreatsComponent.Log("contraband: no hostile owners"); return false; }
			TechLevel tech = ownersHome.Faction.def.techLevel;
			List<ContrabandKind> kinds = KindsFor(tech);
			if (kinds.Count == 0) { ThreatsComponent.Log("contraband: no cargo defs"); return false; }
			var run = new ContrabandRun
			{
				stage = ContrabandStage.Offered,
				kind = forcedKind ?? kinds.RandomElement(),
				owners = ownersHome.Faction,
				ownersHome = ownersHome,
				police = PickPolice(ownersHome.Faction),
				map = home,
				value = CargoValue(home),
				deadlineTick = Find.TickManager.TicksGame + AnswerTicks,
			};
			comp.contraband = run;
			comp.lastContrabandTick = Find.TickManager.TicksGame;
			string law = run.police == null ? "ST_ContrabandNoPolice".Translate() : "ST_ContrabandPolice".Translate(run.police.Name);
			string text = "ST_ContrabandOfferBody".Translate(KindLabel(run.kind), run.value, run.owners.Name, ownersHome.LabelCap, law);
			var letter = (ChoiceLetter_Contraband)LetterMaker.MakeLetter("ST_ContrabandOfferTitle".Translate(), text, DefOfs.ST_ContrabandChoice, LookTargets.Invalid, null);
			letter.stage = ContrabandStage.Offered;
			letter.StartTimeout(AnswerTicks);
			Find.LetterStack.ReceiveLetter(letter);
			ThreatsComponent.Log($"contraband offer: {run.kind} worth {run.value}, owners {run.owners.Name} ({ownersHome.LabelCap}), police {run.police?.Name ?? "none"}");
			return true;
		}

		public static string KindLabel(ContrabandKind kind) => kind switch
		{
			ContrabandKind.Organs => "ST_CargoOrgans".Translate(),
			ContrabandKind.Cybernetics => "ST_CargoCybernetics".Translate(),
			ContrabandKind.Drugs => "ST_CargoDrugs".Translate(),
			_ => "ST_CargoWeapons".Translate(),
		};

		public static void Accept()
		{
			ContrabandRun run = ThreatsComponent.Get?.contraband;
			if (run == null || run.stage != ContrabandStage.Offered) { return; }
			if (run.owners == null || run.owners.defeated || run.map == null || !Find.Maps.Contains(run.map)) { Decline(); return; }
			RemoveLetters();
			List<Thing> things = MakeCargo(run.kind, run.owners.def.techLevel, run.value);
			IntVec3 spot = DropCellFinder.TradeDropSpot(run.map);
			DropPodUtility.DropThingsNear(spot, run.map, things, forbid: false);
			run.cargo = things;
			run.needDefs.Clear();
			run.needCounts.Clear();
			foreach (IGrouping<ThingDef, Thing> g in things.GroupBy(t => t.def))
			{
				run.needDefs.Add(g.Key);
				run.needCounts.Add(g.Sum(t => t.stackCount));
			}
			run.stage = ContrabandStage.Waiting;
			run.nextTick = Find.TickManager.TicksGame + Mathf.RoundToInt(Rand.Range(1f, 2f) * GenDate.TicksPerDay);
			if (run.police == null) { ScheduleOwners(run); }
			Find.LetterStack.ReceiveLetter("ST_ContrabandDroppedTitle".Translate(), "ST_ContrabandDroppedBody".Translate(KindLabel(run.kind), things.Sum(t => t.MarketValue * t.stackCount).ToString("F0"), run.owners.Name),
				LetterDefOf.NeutralEvent, new TargetInfo(spot, run.map));
			ThreatsComponent.Log($"contraband dropped: {things.Count} stacks at {spot}");
		}

		public static void Decline()
		{
			ThreatsComponent comp = ThreatsComponent.Get;
			if (comp?.contraband == null) { return; }
			RemoveLetters();
			comp.contraband = null;
			Messages.Message("ST_ContrabandDeclined".Translate(), MessageTypeDefOf.NeutralEvent, false);
		}

		// Items of the dropped defs on the colony's map, outside pawns (stockpiles, shelves, the ground, unopened pods).
		private static IEnumerable<Thing> OnMap(Map map, ThingDef def) =>
			map.listerThings.ThingsOfDef(def).Where(t => !t.Destroyed && t.MapHeld == map && !(t.ParentHolder is Pawn_InventoryTracker) && !(t.ParentHolder is Pawn_EquipmentTracker) && !(t.ParentHolder is Pawn_ApparelTracker));

		// The first missing def, or null when the whole cargo (by def and count) is still on the map.
		public static string MissingCargo(ContrabandRun run)
		{
			if (run?.map == null || run.needDefs.Count == 0) { return "?"; }
			for (int i = 0; i < run.needDefs.Count; i++)
			{
				int have = OnMap(run.map, run.needDefs[i]).Sum(t => t.stackCount);
				if (have < run.needCounts[i]) { return $"{run.needDefs[i].LabelCap} {have}/{run.needCounts[i]}"; }
			}
			return null;
		}

		private static int TakeCargo(ContrabandRun run)
		{
			int taken = 0;
			for (int i = 0; i < run.needDefs.Count; i++)
			{
				int left = run.needCounts[i];
				foreach (Thing t in OnMap(run.map, run.needDefs[i]).OrderByDescending(t => run.cargo.Contains(t)).ToList())
				{
					if (left <= 0) { break; }
					Thing part = t.stackCount > left ? t.SplitOff(left) : t;
					left -= part.stackCount;
					taken += part.stackCount;
					part.Destroy();
				}
			}
			return taken;
		}

		// Ends the run from any stage and removes its letters.
		private static void End(ThreatsComponent comp, string why)
		{
			RemoveLetters();
			comp.contraband = null;
			ThreatsComponent.Log("contraband ended: " + why);
		}

		public static void AskPolice(ContrabandRun run)
		{
			run.stage = ContrabandStage.PoliceAsked;
			run.goodwill = SettlementThreatsMod.Settings.contrabandPoliceGoodwill;
			run.deadlineTick = Find.TickManager.TicksGame + AnswerTicks;
			string text = "ST_ContrabandPoliceBody".Translate(run.police.Name, KindLabel(run.kind), run.goodwill, run.owners.Name);
			var letter = (ChoiceLetter_Contraband)LetterMaker.MakeLetter("ST_ContrabandPoliceTitle".Translate(run.police.Name), text, DefOfs.ST_ContrabandChoice, new LookTargets(run.cargo.Where(t => t.Spawned)), run.police);
			letter.stage = ContrabandStage.PoliceAsked;
			letter.StartTimeout(AnswerTicks);
			Find.LetterStack.ReceiveLetter(letter);
		}

		// The cargo goes to the police: no fight, goodwill up, the owners lose track of it.
		public static void HandToPolice()
		{
			ThreatsComponent comp = ThreatsComponent.Get;
			ContrabandRun run = comp?.contraband;
			if (run == null || run.stage != ContrabandStage.PoliceAsked) { return; }
			if (run.police == null) { RemoveLetters(); ScheduleOwners(run); return; }
			if (MissingCargo(run) != null) { return; }
			RemoveLetters();
			int removed = TakeCargo(run);
			run.police.TryAffectGoodwillWith(Faction.OfPlayer, run.goodwill / 3, canSendMessage: true);
			comp.contraband = null;
			Messages.Message("ST_ContrabandHandedOver".Translate(run.police.Name), MessageTypeDefOf.PositiveEvent);
			ThreatsComponent.Log($"contraband handed to police {run.police.Name}: {removed} stacks");
		}

		// The colony keeps the cargo: goodwill with the police drops; if they are now hostile, they raid. The owners come later.
		public static void RefusePolice()
		{
			ContrabandRun run = ThreatsComponent.Get?.contraband;
			if (run == null || run.stage != ContrabandStage.PoliceAsked) { return; }
			RemoveLetters();
			if (run.police == null) { ScheduleOwners(run); return; }
			run.police.TryAffectGoodwillWith(Faction.OfPlayer, -run.goodwill, canSendMessage: true, canSendHostilityLetter: true);
			if (run.police.HostileTo(Faction.OfPlayer))
			{
				run.policeFought = Raid(run.police, run.map, SettlementThreatsMod.Settings.contrabandRaidFactor, "ST_ContrabandPoliceRaid".Translate(run.police.Name));
			}
			else
			{
				Messages.Message("ST_ContrabandPoliceBackOff".Translate(run.police.Name), MessageTypeDefOf.NegativeEvent);
			}
			ScheduleOwners(run);
		}

		private static void ScheduleOwners(ContrabandRun run)
		{
			run.stage = ContrabandStage.OwnersComing;
			run.nextTick = Find.TickManager.TicksGame + Mathf.RoundToInt(Rand.Range(2f, 4f) * GenDate.TicksPerDay);
		}

		public static void Tick(int now)
		{
			ThreatsComponent comp = ThreatsComponent.Get;
			ContrabandRun run = comp?.contraband;
			if (run == null) { return; }
			if (run.map == null || !Find.Maps.Contains(run.map))
			{
				// The colony left. An open offer lapses; a taken cargo is still owed, at the new home.
				Map home = run.stage == ContrabandStage.Offered ? null : Candidates.MainHome();
				if (home == null) { End(comp, "colony map gone"); return; }
				ThreatsComponent.Log($"contraband follows the colony to {home}");
				run.map = home;
			}
			switch (run.stage)
			{
				case ContrabandStage.Offered:
					if (now > run.deadlineTick) { Decline(); }
					break;
				case ContrabandStage.Waiting:
					if (now < run.nextTick) { break; }
					if (run.police == null || run.police.defeated || run.police.HostileTo(Faction.OfPlayer)) { run.police = null; ScheduleOwners(run); }
					else { AskPolice(run); }
					break;
				case ContrabandStage.OwnersOffer:
					if (!Candidates.UsableFaction(run.owners)) { End(comp, "owners gone"); break; }
					if (now > run.deadlineTick) { RefuseBuyback(); }
					break;
				case ContrabandStage.PoliceAsked:
					if (run.police == null || run.police.defeated) { RemoveLetters(); run.police = null; ScheduleOwners(run); }
					else if (now > run.deadlineTick) { RefusePolice(); }
					break;
				case ContrabandStage.OwnersComing:
					if (now < run.nextTick) { break; }
					if (!Candidates.UsableFaction(run.owners)) { End(comp, "owners gone"); break; }
					if (!run.buybackAsked && MissingCargo(run) == null && Rand.Chance(SettlementThreatsMod.Settings.contrabandBuybackChance)) { AskBuyback(run); break; }
					if (OwnersRaid(run)) { End(comp, "owners raided"); }
					else if (++run.ownersTries >= 3) { End(comp, "owners raid failed 3 times"); }
					else { run.nextTick = now + GenDate.TicksPerDay; }
					break;
			}
		}

		// The owners' courier: the cargo back for part of its value, and no raid.
		public static void AskBuyback(ContrabandRun run)
		{
			run.buybackAsked = true;
			run.stage = ContrabandStage.OwnersOffer;
			run.deadlineTick = Find.TickManager.TicksGame + AnswerTicks;
			string text = "ST_ContrabandBuybackBody".Translate(run.owners.Name, KindLabel(run.kind), run.Buyback);
			var letter = (ChoiceLetter_Contraband)LetterMaker.MakeLetter("ST_ContrabandBuybackTitle".Translate(run.owners.Name), text, DefOfs.ST_ContrabandChoice, new LookTargets(run.cargo.Where(t => t.Spawned)), run.owners);
			letter.stage = ContrabandStage.OwnersOffer;
			letter.StartTimeout(AnswerTicks);
			Find.LetterStack.ReceiveLetter(letter);
			ThreatsComponent.Log($"contraband: owners offer buyback {run.Buyback}");
		}

		public static void SellBack()
		{
			ThreatsComponent comp = ThreatsComponent.Get;
			ContrabandRun run = comp?.contraband;
			if (run == null || run.stage != ContrabandStage.OwnersOffer || MissingCargo(run) != null) { return; }
			RemoveLetters();
			int removed = TakeCargo(run);
			IntVec3 spot = DropCellFinder.TradeDropSpot(run.map);
			Thing silver = ThingMaker.MakeThing(ThingDefOf.Silver);
			silver.stackCount = Mathf.Max(1, run.Buyback);
			DropPodUtility.DropThingsNear(spot, run.map, new[] { silver }, forbid: false);
			comp.contraband = null;
			Messages.Message("ST_ContrabandSoldBack".Translate(run.owners.Name, run.Buyback), new TargetInfo(spot, run.map), MessageTypeDefOf.PositiveEvent);
			ThreatsComponent.Log($"contraband sold back to {run.owners.Name}: {removed} items for {run.Buyback}");
		}

		// No deal: the owners come for the cargo within a day.
		public static void RefuseBuyback()
		{
			ContrabandRun run = ThreatsComponent.Get?.contraband;
			if (run == null || run.stage != ContrabandStage.OwnersOffer) { return; }
			RemoveLetters();
			run.stage = ContrabandStage.OwnersComing;
			run.nextTick = Find.TickManager.TicksGame + Mathf.RoundToInt(Rand.Range(0.3f, 1f) * GenDate.TicksPerDay);
			Messages.Message("ST_ContrabandBuybackRefused".Translate(run.owners.Name), MessageTypeDefOf.ThreatSmall);
		}

		// The owners' raid fights its way to the cargo, carries it off and leaves (LordJob_GrabCargo).
		public static bool OwnersRaid(ContrabandRun run)
		{
			RaidStrategyWorker_GrabCargo.nextDefs = run.needDefs;
			RaidStrategyWorker_GrabCargo.nextCounts = run.needCounts;
			try { return Raid(run.owners, run.map, SettlementThreatsMod.Settings.contrabandRaidFactor, "ST_ContrabandOwnersRaid".Translate(run.owners.Name), run.needDefs.Count > 0 ? DefOfs.ST_GrabCargo : null); }
			finally { RaidStrategyWorker_GrabCargo.nextDefs = null; RaidStrategyWorker_GrabCargo.nextCounts = null; }
		}

		public static bool Raid(Faction f, Map map, float pointsFactor, string label, RaidStrategyDef strategy = null)
		{
			IncidentParms parms = StorytellerUtility.DefaultParmsNow(IncidentCategoryDefOf.ThreatBig, map);
			parms.faction = f;
			parms.forced = true;
			parms.points = Mathf.Max(parms.points, StorytellerUtility.GlobalPointsMin()) * pointsFactor;
			parms.customLetterLabel = label;
			if (strategy != null) { parms.raidStrategy = strategy; parms.raidArrivalMode = PawnsArrivalModeDefOf.EdgeWalkIn; }
			bool ok = RaidMotives.Silent(() => IncidentDefOf.RaidEnemy.Worker.TryExecute(parms));
			ThreatsComponent.Log($"contraband raid by {f.Name}, points {parms.points:F0}, ok {ok}");
			return ok;
		}

		private static void RemoveLetters() =>
			Find.LetterStack.LettersListForReading.OfType<ChoiceLetter_Contraband>().ToList().ForEach(l => Find.LetterStack.RemoveLetter(l));
	}

	// The smuggler's offer (accept / decline) or the police demand (hand over / refuse), by the run's stage.
	public class ChoiceLetter_Contraband : ChoiceLetter
	{
		// The stage this letter answers; a letter left over from another stage or run shows only Close.
		public ContrabandStage stage;

		public override IEnumerable<DiaOption> Choices
		{
			get
			{
				ContrabandRun run = ThreatsComponent.Get?.contraband;
				if (ArchivedOnly || run == null || run.stage != stage || (run.stage != ContrabandStage.Offered && run.stage != ContrabandStage.PoliceAsked && run.stage != ContrabandStage.OwnersOffer))
				{
					yield return Option_Close;
					yield break;
				}
				if (run.stage == ContrabandStage.Offered)
				{
					yield return new DiaOption("ST_ContrabandAccept".Translate()) { action = Contraband.Accept, resolveTree = true };
					yield return new DiaOption("ST_ContrabandDecline".Translate()) { action = Contraband.Decline, resolveTree = true };
				}
				else if (run.stage == ContrabandStage.OwnersOffer)
				{
					var sell = new DiaOption("ST_ContrabandSellBack".Translate(run.Buyback)) { action = Contraband.SellBack, resolveTree = true };
					string missing = Contraband.MissingCargo(run);
					if (missing != null) { sell.Disable("ST_ContrabandCargoMissing".Translate(missing)); }
					yield return sell;
					yield return new DiaOption("ST_ContrabandKeep".Translate()) { action = Contraband.RefuseBuyback, resolveTree = true };
				}
				else
				{
					var hand = new DiaOption("ST_ContrabandHandOver".Translate()) { action = Contraband.HandToPolice, resolveTree = true };
					string missing = Contraband.MissingCargo(run);
					if (missing != null) { hand.Disable("ST_ContrabandCargoMissing".Translate(missing)); }
					yield return hand;
					yield return new DiaOption("ST_ContrabandKeep".Translate()) { action = Contraband.RefusePolice, resolveTree = true };
				}
				yield return Option_Postpone;
			}
		}

		public override bool CanShowInLetterStack => base.CanShowInLetterStack && ThreatsComponent.Get?.contraband?.stage == stage;

		public override void ExposeData()
		{
			base.ExposeData();
			Scribe_Values.Look(ref stage, "stage");
		}
	}
}
