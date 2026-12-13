using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace SettlementThreats
{
	public enum ContrabandKind { Organs, Cybernetics, Drugs, Weapons }

	// Saved by name: keep the 0.3 names. 0.4 meaning in comments.
	public enum ContrabandStage
	{
		Offered,      // ask mode: the smuggler's letter waits for an answer
		Waiting,      // the crates are down; the police patrol comes at nextTick
		PoliceAsked,  // 0.3 only
		OwnersComing, // the owners raid at nextTick
		OwnersOffer,  // the owners' courier wants half; the letter waits for an answer
		Hinted,       // a hint was sent; the crates come down at nextTick
		Patrol,       // the police patrol is on the map
		AfterPatrol,  // the patrol is gone and crates are left; the courier writes at nextTick
	}

	// One contraband affair: a smuggler drops sealed crates stolen from a hostile faction (the owners) near the
	// colony. A lawful faction (the police) sends a patrol to seize them; the owners then want their half back.
	// The player can let the police take everything, stop the police and share with the owners, or fight both.
	public class ContrabandRun : IExposable
	{
		public const int CurrentVersion = 1;

		public int version;
		public ContrabandStage stage;
		public ContrabandKind kind;
		public Faction owners;
		public Faction police;
		public Settlement ownersHome;
		public Map map;
		public List<Thing> crates = new List<Thing>();
		public List<Thing> ownersShare = new List<Thing>();
		// How many crates the owners asked for: a crate of their share destroyed later still counts as missing.
		public int ownersShareCount;
		public Lord patrol;
		public int value;
		public int deadlineTick;
		public int nextTick;
		public bool policeFought;
		public int seizedValue;
		public int ownersTries;

		public IEnumerable<ContrabandCrate> CratesHere => crates.OfType<ContrabandCrate>().Where(c => !c.Destroyed && c.MapHeld == map);
		// Every crate not destroyed, wherever it is: a crate sent off by caravan or pod is still part of the affair.
		public IEnumerable<ContrabandCrate> CratesLeft => crates.OfType<ContrabandCrate>().Where(c => !c.Destroyed);
		public bool PatrolActive => patrol != null && map != null && map.lordManager.lords.Contains(patrol);

		public void ExposeData()
		{
			Scribe_Values.Look(ref version, "version");
			Scribe_Values.Look(ref stage, "stage");
			Scribe_Values.Look(ref kind, "kind");
			Scribe_References.Look(ref owners, "owners");
			Scribe_References.Look(ref police, "police");
			Scribe_References.Look(ref ownersHome, "ownersHome");
			Scribe_References.Look(ref map, "map");
			Scribe_Collections.Look(ref crates, "crates", LookMode.Reference);
			Scribe_Collections.Look(ref ownersShare, "ownersShare", LookMode.Reference);
			Scribe_Values.Look(ref ownersShareCount, "ownersShareCount");
			Scribe_References.Look(ref patrol, "patrol");
			Scribe_Values.Look(ref value, "value");
			Scribe_Values.Look(ref deadlineTick, "deadlineTick");
			Scribe_Values.Look(ref nextTick, "nextTick");
			Scribe_Values.Look(ref policeFought, "policeFought");
			Scribe_Values.Look(ref seizedValue, "seizedValue");
			Scribe_Values.Look(ref ownersTries, "ownersTries");
			if (Scribe.mode == LoadSaveMode.PostLoadInit)
			{
				crates ??= new List<Thing>();
				crates.RemoveAll(t => t == null);
				ownersShare ??= new List<Thing>();
				ownersShare.RemoveAll(t => t == null);
				ownersShareCount = Mathf.Max(ownersShareCount, ownersShare.Count);
			}
		}
	}

	public static class Contraband
	{
		private const int AnswerTicks = GenDate.TicksPerDay / 2;
		public const int PatrolTimeoutTicks = GenDate.TicksPerDay * 3 / 4;

		private static readonly string[] OrganDefs = { "Heart", "Lung", "Kidney", "Liver" };
		private static readonly string[] ProstheticDefs = { "SimpleProstheticArm", "SimpleProstheticLeg", "SimpleProstheticHeart", "CochlearImplant", "DenturesSimple" };
		private static readonly string[] BionicDefs = { "BionicArm", "BionicLeg", "BionicEye", "BionicEar", "BionicSpine", "BionicHeart", "BionicStomach", "BionicJaw" };
		private static readonly string[] LowDrugDefs = { "SmokeleafJoint", "PsychiteTea", "Beer", "Ambrosia" };
		private static readonly string[] HighDrugDefs = { "Yayo", "Flake", "GoJuice", "WakeUp", "Luciferium", "Ambrosia" };

		public static bool Active => ThreatsComponent.Get?.contraband != null;

		public static bool Tracks(Thing crate) => ThreatsComponent.Get?.contraband?.crates.Contains(crate) == true;

		public static bool CanSendPatrol(Faction f) =>
			f != null && !f.IsPlayer && !f.defeated && !f.temporary && !f.Hidden && f.def.humanlikeFaction && !f.def.permanentEnemy
			&& !f.HostileTo(Faction.OfPlayer) && !QuestUtility.IsGoodwillLockedByQuest(f, Faction.OfPlayer) && f.def.pawnGroupMakers?.Any(g => g.kindDef == PawnGroupKindDefOf.Combat) == true;

		// Lawful faction that wants the cargo: can send a patrol, not the owners, not a faction with royal titles
		// (attacking the Empire has consequences far beyond this event). Neutral factions before allies, then tech.
		public static Faction PickPolice(Faction owners) =>
			Find.FactionManager.AllFactionsListForReading
				.Where(f => f != owners && CanSendPatrol(f) && !f.def.HasRoyalTitles)
				.OrderBy(f => f.RelationKindWith(Faction.OfPlayer) == FactionRelationKind.Ally ? 1 : 0)
				.ThenByDescending(f => (int)f.def.techLevel).ThenByDescending(f => f.PlayerGoodwill).FirstOrDefault();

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
			Faction police = PickPolice(ownersHome.Faction);
			if (police == null) { ThreatsComponent.Log("contraband: no lawful faction to send a patrol"); return false; }
			TechLevel tech = ownersHome.Faction.def.techLevel;
			List<ContrabandKind> kinds = KindsFor(tech);
			if (kinds.Count == 0) { ThreatsComponent.Log("contraband: no cargo defs"); return false; }
			int now = Find.TickManager.TicksGame;
			var run = new ContrabandRun
			{
				version = ContrabandRun.CurrentVersion,
				kind = forcedKind ?? kinds.RandomElement(),
				owners = ownersHome.Faction,
				ownersHome = ownersHome,
				police = police,
				map = home,
				value = CargoValue(home),
			};
			comp.contraband = run;
			Variants.MarkMajor();
			comp.lastContrabandTick = now;
			if (SettlementThreatsMod.Settings.contrabandAsk)
			{
				run.stage = ContrabandStage.Offered;
				run.deadlineTick = now + AnswerTicks;
				string text = "ST_ContrabandAskBody".Translate(KindLabel(run.kind), run.value, run.owners.Name, ownersHome.LabelCap, police.Name);
				var letter = (ChoiceLetter_Contraband)LetterMaker.MakeLetter("ST_ContrabandOfferTitle".Translate(), text, DefOfs.ST_ContrabandChoice, LookTargets.Invalid, null);
				letter.stage = ContrabandStage.Offered;
				letter.StartTimeout(AnswerTicks);
				Find.LetterStack.ReceiveLetter(letter);
			}
			else
			{
				// No warning, only a hint: something is coming down somewhere near.
				run.stage = ContrabandStage.Hinted;
				run.nextTick = now + Mathf.RoundToInt(Rand.Range(3f, 8f) * GenDate.TicksPerHour);
				Find.LetterStack.ReceiveLetter("ST_ContrabandHintTitle".Translate(), "ST_ContrabandHintBody".Translate(), LetterDefOf.NeutralEvent);
			}
			ThreatsComponent.Log($"contraband {run.stage}: {run.kind} worth {run.value}, owners {run.owners.Name} ({ownersHome.LabelCap}), police {police.Name}");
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
			RemoveLetters();
			Drop(run);
		}

		public static void Decline()
		{
			ThreatsComponent comp = ThreatsComponent.Get;
			if (comp?.contraband == null) { return; }
			RemoveLetters();
			comp.contraband = null;
			Messages.Message("ST_ContrabandDeclined".Translate(), MessageTypeDefOf.NeutralEvent, false);
		}

		// The crates come down near the colony. The letter does not say what is inside or whose it is.
		public static void Drop(ContrabandRun run)
		{
			ThreatsComponent comp = ThreatsComponent.Get;
			if (run.owners == null || run.owners.defeated || run.map == null || !Find.Maps.Contains(run.map)) { End(comp, "nothing to drop"); return; }
			List<ContrabandCrate> crates = ContrabandCrate.Pack(MakeCargo(run.kind, run.owners.def.techLevel, run.value));
			if (crates.Count == 0) { End(comp, "no cargo made"); return; }
			IntVec3 spot = DropCellFinder.TradeDropSpot(run.map);
			DropPodUtility.DropThingsNear(spot, run.map, crates.Cast<Thing>(), forbid: false);
			run.crates = crates.Cast<Thing>().ToList();
			run.stage = ContrabandStage.Waiting;
			run.nextTick = Find.TickManager.TicksGame + Mathf.RoundToInt(Rand.Range(1f, 2f) * GenDate.TicksPerDay);
			Find.LetterStack.ReceiveLetter("ST_CratesDroppedTitle".Translate(), "ST_CratesDroppedBody".Translate(crates.Count), LetterDefOf.NeutralEvent, new TargetInfo(spot, run.map));
			ThreatsComponent.Log($"contraband dropped: {crates.Count} crates worth {crates.Sum(c => c.ContentsValue):F0} at {spot}");
		}

		public static void Notify_CrateGone(Thing crate)
		{
			ContrabandRun run = ThreatsComponent.Get?.contraband;
			if (run == null) { return; }
			run.crates.Remove(crate);
			run.ownersShare.Remove(crate);
		}

		public static void Notify_CrateSeized(ContrabandCrate crate)
		{
			ContrabandRun run = ThreatsComponent.Get?.contraband;
			if (run != null && run.crates.Contains(crate)) { run.seizedValue += Mathf.RoundToInt(crate.ContentsValue); }
			Notify_CrateGone(crate);
		}

		// Ends the run from any stage and removes its letters. Crates left on the map are the colony's.
		private static void End(ThreatsComponent comp, string why)
		{
			ContrabandRun run = comp.contraband;
			RemoveLetters();
			comp.contraband = null;
			ThreatsComponent.Log("contraband ended: " + why);
			if (run != null && run.stage != ContrabandStage.Offered && run.stage != ContrabandStage.Hinted && run.CratesHere.Any(c => !c.Hunted))
			{
				Messages.Message("ST_CratesYours".Translate(), new LookTargets(run.CratesHere.Where(c => c.Spawned)), MessageTypeDefOf.PositiveEvent);
			}
		}

		public static bool SpawnPatrol(ContrabandRun run)
		{
			Map map = run.map;
			List<Thing> free = run.CratesHere.Cast<Thing>().ToList();
			if (free.Count == 0 || !RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 entry, map, CellFinder.EdgeRoadChance_Neutral)) { return false; }
			float points = Mathf.Max(StorytellerUtility.DefaultThreatPointsNow(map) * SettlementThreatsMod.Settings.contrabandRaidFactor * 0.8f, 200f);
			var parms = new PawnGroupMakerParms { groupKind = PawnGroupKindDefOf.Combat, tile = map.Tile, faction = run.police, points = points, generateFightersOnly = true };
			parms.points = Mathf.Max(parms.points, Variants.MinCombatPoints(run.police, map.Tile) * 1.05f);
			if (!PawnGroupMakerUtility.TryGetRandomPawnGroupMaker(parms, out _)) { return false; }
			List<Pawn> pawns = PawnGroupMakerUtility.GeneratePawns(parms, warnOnZeroResults: false).ToList();
			// Each pawn carries one crate off the map and is gone: send enough to take them all.
			for (int i = 0; i < free.Count + 4 && pawns.Count > 0 && pawns.Count < free.Count; i++)
			{
				List<Pawn> more = PawnGroupMakerUtility.GeneratePawns(parms, warnOnZeroResults: false).ToList();
				if (more.Count == 0) { break; }
				pawns.AddRange(more);
			}
			if (pawns.Count == 0) { return false; }
			foreach (Pawn p in pawns) { GenSpawn.Spawn(p, CellFinder.RandomClosewalkCellNear(entry, map, 6), map); }
			run.patrol = LordMaker.MakeNewLord(run.police, new LordJob_Seize(run.police, free, PatrolTimeoutTicks), map, pawns);
			run.stage = ContrabandStage.Patrol;
			int gw = SettlementThreatsMod.Settings.contrabandPoliceGoodwill;
			Find.LetterStack.ReceiveLetter("ST_PatrolTitle".Translate(run.police.Name), "ST_PatrolBody".Translate(run.police.Name, pawns.Count, gw / 3, gw),
				LetterDefOf.NeutralEvent, new LookTargets(pawns), run.police);
			ThreatsComponent.Log($"police patrol of {run.police.Name}: {pawns.Count} pawns, points {points:F0}, {free.Count} crates");
			return true;
		}

		// The colony attacked the patrol: the police faction turns hostile at once, and the patrol fights for the crates.
		public static void PatrolAttacked(Pawn victim)
		{
			ContrabandRun run = ThreatsComponent.Get?.contraband;
			Faction police = victim.Faction;
			if (run == null || run.stage != ContrabandStage.Patrol || police == null || police != run.police) { return; }
			// Vanilla goodwill for the hit may already have made them hostile: the fight still counts.
			run.policeFought = true;
			if (police.HostileTo(Faction.OfPlayer)) { return; }
			int gw = SettlementThreatsMod.Settings.contrabandPoliceGoodwill;
			if (police.HasGoodwill)
			{
				// Goodwill decides the relation (SetRelationDirect is refused for goodwill factions): -75 is hostile.
				int target = Mathf.Min(police.PlayerGoodwill - gw, -75);
				// Negative changes can be scaled (precepts, other mods): ask again, corrected by the scale seen.
				float scale = 1f;
				for (int i = 0; i < 6 && !police.HostileTo(Faction.OfPlayer) && police.PlayerGoodwill > target; i++)
				{
					int before = police.PlayerGoodwill;
					int ask = Mathf.FloorToInt((target - before) / scale) - 1;
					police.TryAffectGoodwillWith(Faction.OfPlayer, ask, canSendMessage: i == 0, canSendHostilityLetter: true);
					int got = police.PlayerGoodwill - before;
					if (got >= 0) { break; }
					scale = Mathf.Clamp((float)got / ask, 0.05f, 1f);
				}
			}
			else { police.SetRelationDirect(Faction.OfPlayer, FactionRelationKind.Hostile, true, "ST_PatrolAttackedReason".Translate()); }
			if (!police.HostileTo(Faction.OfPlayer))
			{
				// Goodwill would not move (locked): the patrol cannot fight back, so it gives up and leaves.
				run.patrol?.ReceiveMemo(LordJob_Seize.LeaveMemo);
			}
			ThreatsComponent.Log($"patrol of {police.Name} attacked; hostile {police.HostileTo(Faction.OfPlayer)}, goodwill {police.PlayerGoodwill}");
		}

		public static void Tick(int now)
		{
			ThreatsComponent comp = ThreatsComponent.Get;
			ContrabandRun run = comp?.contraband;
			if (run == null) { return; }
			if (run.version < ContrabandRun.CurrentVersion)
			{
				// A 0.3 affair: its cargo was tracked by def. It ends quietly; whatever was dropped stays with the colony.
				comp.contraband = null;
				RemoveLetters();
				Messages.Message("ST_ContrabandLegacyEnded".Translate(), MessageTypeDefOf.NeutralEvent, false);
				ThreatsComponent.Log("contraband: 0.3 run ended on load");
				return;
			}
			if (!Variants.ValidHome(run.map)) { End(comp, "colony map gone"); return; }
			switch (run.stage)
			{
				case ContrabandStage.Offered:
					if (now > run.deadlineTick) { Decline(); }
					break;
				case ContrabandStage.Hinted:
					if (now >= run.nextTick) { Drop(run); }
					break;
				case ContrabandStage.Waiting:
					if (now < run.nextTick) { break; }
					if (!run.CratesLeft.Any()) { End(comp, "no crates left"); break; }
					if (!CanSendPatrol(run.police) || !SpawnPatrol(run)) { ThreatsComponent.Log("contraband: no patrol"); AfterPatrol(run, now); }
					break;
				case ContrabandStage.Patrol:
					if (run.PatrolActive) { break; }
					if (!run.CratesLeft.Any())
					{
						// Goodwill only for a confirmed seizure, not for crates the colony burned or lost.
						if (run.seizedValue <= 0) { End(comp, "crates gone before the patrol got them"); break; }
						if (!run.policeFought && run.police != null && !run.police.HostileTo(Faction.OfPlayer))
						{
							run.police.TryAffectGoodwillWith(Faction.OfPlayer, SettlementThreatsMod.Settings.contrabandPoliceGoodwill / 3, canSendMessage: true);
						}
						Messages.Message("ST_PatrolTookAll".Translate(run.police?.Name, run.seizedValue), MessageTypeDefOf.NeutralEvent);
						End(comp, "police took the cargo");
						break;
					}
					AfterPatrol(run, now);
					break;
				case ContrabandStage.AfterPatrol:
					if (now < run.nextTick) { break; }
					if (!Candidates.UsableFaction(run.owners)) { End(comp, "owners gone"); break; }
					if (!run.CratesLeft.Any()) { End(comp, "no crates left"); break; }
					AskCourier(run);
					break;
				case ContrabandStage.OwnersOffer:
					if (!Candidates.UsableFaction(run.owners)) { End(comp, "owners gone"); break; }
					if (now > run.deadlineTick) { OwnersCome(run); }
					break;
				case ContrabandStage.OwnersComing:
					if (now < run.nextTick) { break; }
					if (!Candidates.UsableFaction(run.owners)) { End(comp, "owners gone"); break; }
					if (!run.CratesLeft.Any()) { End(comp, "no crates left"); break; }
					if (!run.CratesHere.Any())
					{
						// The crates were sent off the map: the owners come for revenge instead.
						if (Raid(run.owners, run.map, SettlementThreatsMod.Settings.contrabandRaidFactor, "ST_ContrabandOwnersRaid".Translate(run.owners.Name))) { End(comp, "owners raided for revenge"); }
						else if (++run.ownersTries >= 3) { End(comp, "owners raid failed 3 times"); }
						else { run.nextTick = now + GenDate.TicksPerDay; }
						break;
					}
					// Crates already sent off the map (a caravan, pods) are out of the owners' reach, as when all of
					// them are: the raid comes for the ones still here, and the rest stay the colony's.
					if (OwnersRaid(run)) { End(comp, "owners raided"); }
					else if (++run.ownersTries >= 3) { End(comp, "owners raid failed 3 times"); }
					else { run.nextTick = now + GenDate.TicksPerDay; }
					break;
				default:
					End(comp, "unknown stage " + run.stage);
					break;
			}
		}

		private static void AfterPatrol(ContrabandRun run, int now)
		{
			run.stage = ContrabandStage.AfterPatrol;
			run.patrol = null;
			run.nextTick = now + Mathf.RoundToInt(Rand.Range(1f, 2f) * GenDate.TicksPerDay);
		}

		// Splits the crates left into two shares of about equal value (whole crates); the owners ask for the first.
		public static List<Thing> PickOwnersShare(IEnumerable<ContrabandCrate> crates)
		{
			var a = new List<Thing>();
			var b = new List<Thing>();
			float va = 0f, vb = 0f;
			foreach (ContrabandCrate c in crates.OrderByDescending(c => c.ContentsValue))
			{
				if (va <= vb) { a.Add(c); va += c.ContentsValue; }
				else { b.Add(c); vb += c.ContentsValue; }
			}
			return a;
		}

		public static int ValueOf(IEnumerable<Thing> crates) => Mathf.RoundToInt(crates.OfType<ContrabandCrate>().Sum(c => c.ContentsValue));

		// The owners' courier: hand over their half and keep the rest, or they come for all of it.
		public static void AskCourier(ContrabandRun run)
		{
			List<ContrabandCrate> here = run.CratesLeft.ToList();
			run.ownersShare = here.Count == 1 ? here.Cast<Thing>().ToList() : PickOwnersShare(here);
			run.ownersShareCount = run.ownersShare.Count;
			run.stage = ContrabandStage.OwnersOffer;
			run.deadlineTick = Find.TickManager.TicksGame + AnswerTicks;
			List<Thing> keep = here.Cast<Thing>().Except(run.ownersShare).ToList();
			string text = "ST_CourierBody".Translate(run.owners.Name, KindLabel(run.kind), run.ownersShare.Count, ValueOf(run.ownersShare), keep.Count, ValueOf(keep));
			var letter = (ChoiceLetter_Contraband)LetterMaker.MakeLetter("ST_CourierTitle".Translate(run.owners.Name), text, DefOfs.ST_ContrabandChoice, new LookTargets(here.Where(c => c.Spawned)), run.owners);
			letter.stage = ContrabandStage.OwnersOffer;
			letter.StartTimeout(AnswerTicks);
			Find.LetterStack.ReceiveLetter(letter);
			ThreatsComponent.Log($"contraband courier: owners want {run.ownersShare.Count} crates ({ValueOf(run.ownersShare)}), colony keeps {keep.Count} ({ValueOf(keep)})");
		}

		// The owners' share that is not on the map any more, or null.
		public static string MissingShare(ContrabandRun run)
		{
			int asked = Mathf.Max(run.ownersShareCount, run.ownersShare.Count);
			if (asked == 0) { return "?"; }
			int here = run.ownersShare.Count(c => !c.Destroyed && c.MapHeld == run.map);
			return here >= asked ? null : $"{here}/{asked}";
		}

		// The owners must still be a hostile faction asking in time, for a home that still stands.
		public static bool CourierStands(ContrabandRun run) =>
			run != null && run.stage == ContrabandStage.OwnersOffer && Candidates.UsableFaction(run.owners)
			&& Find.TickManager.TicksGame <= run.deadlineTick && Variants.ValidHome(run.map);

		public static void GiveHalf()
		{
			ThreatsComponent comp = ThreatsComponent.Get;
			ContrabandRun run = comp?.contraband;
			if (run == null || run.stage != ContrabandStage.OwnersOffer || MissingShare(run) != null) { return; }
			if (!CourierStands(run)) { return; }
			List<Thing> share = run.ownersShare.ToList();
			int value = ValueOf(share);
			foreach (Thing c in share) { c.Destroy(DestroyMode.Vanish); }
			Messages.Message("ST_CourierTookHalf".Translate(run.owners.Name, value), MessageTypeDefOf.NeutralEvent);
			End(comp, $"owners took their half ({value})");
		}

		// No deal: the owners come for all of it within a day.
		public static void RefuseCourier()
		{
			ContrabandRun run = ThreatsComponent.Get?.contraband;
			// The player's answer counts only while the offer stands; a lapsed offer is the timeout's to handle.
			if (CourierStands(run)) { OwnersCome(run); }
		}

		private static void OwnersCome(ContrabandRun run)
		{
			if (run == null || run.stage != ContrabandStage.OwnersOffer) { return; }
			RemoveLetters();
			run.stage = ContrabandStage.OwnersComing;
			run.ownersShare.Clear();
			run.ownersShareCount = 0;
			run.nextTick = Find.TickManager.TicksGame + Mathf.RoundToInt(Rand.Range(0.3f, 1f) * GenDate.TicksPerDay);
			Messages.Message("ST_ContrabandBuybackRefused".Translate(run.owners.Name), MessageTypeDefOf.ThreatSmall);
		}

		// The owners' raid fights its way to the crates, carries them off and leaves (LordJob_GrabCargo).
		public static bool OwnersRaid(ContrabandRun run)
		{
			RaidStrategyWorker_GrabCargo.nextCrates = run.CratesHere.Cast<Thing>().ToList();
			try { return Raid(run.owners, run.map, SettlementThreatsMod.Settings.contrabandRaidFactor, "ST_ContrabandOwnersRaid".Translate(run.owners.Name), DefOfs.ST_GrabCargo); }
			finally { RaidStrategyWorker_GrabCargo.nextCrates = null; }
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
			ThreatsComponent.Log($"raid by {f.Name} ({strategy?.defName ?? "default"}), points {parms.points:F0}, ok {ok}");
			return ok;
		}

		private static void RemoveLetters() =>
			Find.LetterStack.LettersListForReading.OfType<ChoiceLetter_Contraband>().ToList().ForEach(l => Find.LetterStack.RemoveLetter(l));
	}

	// The smuggler's offer (ask mode: accept / decline) or the owners' courier (hand over half / keep all).
	public class ChoiceLetter_Contraband : ChoiceLetter
	{
		// The stage this letter answers; a letter left over from another stage or run shows only Close.
		public ContrabandStage stage;

		public override IEnumerable<DiaOption> Choices
		{
			get
			{
				ContrabandRun run = ThreatsComponent.Get?.contraband;
				if (ArchivedOnly || run == null || run.stage != stage || run.version < ContrabandRun.CurrentVersion
					|| (run.stage != ContrabandStage.Offered && run.stage != ContrabandStage.OwnersOffer)
					|| (run.stage == ContrabandStage.OwnersOffer && !Contraband.CourierStands(run)))
				{
					yield return Option_Close;
					yield break;
				}
				if (run.stage == ContrabandStage.Offered)
				{
					yield return new DiaOption("ST_ContrabandAccept".Translate()) { action = Contraband.Accept, resolveTree = true };
					yield return new DiaOption("ST_ContrabandDecline".Translate()) { action = Contraband.Decline, resolveTree = true };
				}
				else
				{
					var give = new DiaOption("ST_CourierGiveHalf".Translate(Contraband.ValueOf(run.ownersShare))) { action = Contraband.GiveHalf, resolveTree = true };
					string missing = Contraband.MissingShare(run);
					if (missing != null) { give.Disable("ST_ContrabandCargoMissing".Translate(missing)); }
					yield return give;
					yield return new DiaOption("ST_ContrabandKeep".Translate()) { action = Contraband.RefuseCourier, resolveTree = true };
				}
				yield return Option_Postpone;
			}
		}

		public override bool CanShowInLetterStack
		{
			get
			{
				ContrabandRun run = ThreatsComponent.Get?.contraband;
				return base.CanShowInLetterStack && run?.stage == stage && (stage != ContrabandStage.OwnersOffer || Contraband.CourierStands(run));
			}
		}

		public override void ExposeData()
		{
			base.ExposeData();
			Scribe_Values.Look(ref stage, "stage");
		}
	}
}
