using System.Collections.Generic;
using System.Linq;
using System.Text;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace SettlementThreats
{
	// Crusade: a hostile faction declares the colony heretical and leads an army of several hostile factions
	// that are not hostile to each other. The army is a world object that marches to the colony on the real
	// world path, visible with an ETA; on arrival every member faction raids the colony at once.
	public static class Crusades
	{
		public const int MaxMembers = 4;

		// Ideology: heretics are colonies whose primary ideoligion shares no meme with the leader's, scored by
		// memes that exclude each other. Without Ideology every hostile faction may lead.
		public static int HeresyScore(Faction leader)
		{
			if (!ModsConfig.IdeologyActive) { return 1; }
			Ideo mine = Faction.OfPlayer.ideos?.PrimaryIdeo;
			Ideo theirs = leader?.ideos?.PrimaryIdeo;
			if (mine == null || theirs == null || mine == theirs) { return 0; }
			if (theirs.memes.Any(m => mine.memes.Contains(m))) { return 0; }
			int clashes = 0;
			foreach (MemeDef a in theirs.memes)
			{
				foreach (MemeDef b in mine.memes)
				{
					if (a.exclusionTags != null && b.exclusionTags != null && a.exclusionTags.Any(t => b.exclusionTags.Contains(t))) { clashes++; }
				}
			}
			return 1 + clashes;
		}

		public static bool CanMarch(Faction f) => Candidates.UsableFaction(f) && Find.WorldObjects.Settlements.Any(s => s.Faction == f);

		// The leader (highest heresy score) and up to three allies: hostile to the player, not to the leader or each other.
		public static List<Faction> PickMembers(Faction forcedLeader = null)
		{
			var result = new List<Faction>();
			List<Faction> able = Find.FactionManager.AllFactionsListForReading.Where(CanMarch).ToList();
			// The leader must reach the colony over land; allies march with it. Path checks run only for the best candidates.
			Map home = Candidates.MainHome();
			Faction leader = forcedLeader ?? able.Where(f => HeresyScore(f) > 0).OrderByDescending(HeresyScore).ThenBy(_ => Rand.Value)
				.FirstOrDefault(f => home == null || TryFindRoute(f, home, out _, out _));
			if (leader == null) { return result; }
			result.Add(leader);
			foreach (Faction f in able.Where(f => f != leader).InRandomOrder())
			{
				if (result.Count >= MaxMembers) { break; }
				if (result.All(m => !m.HostileTo(f))) { result.Add(f); }
			}
			return result;
		}

		// The leader's settlement on the colony's layer with the shortest path, and the path's nodes start -> colony.
		public static bool TryFindRoute(Faction leader, Map home, out Settlement from, out List<PlanetTile> nodes)
		{
			from = null;
			nodes = null;
			foreach (Settlement s in Find.WorldObjects.Settlements.Where(x => x.Faction == leader && x.Tile.Layer == home.Tile.Layer)
				.OrderBy(x => Find.WorldGrid.ApproxDistanceInTiles(x.Tile, home.Tile)).Take(5))
			{
				using (WorldPath path = s.Tile.Layer.Pather.FindPath(s.Tile, home.Tile, null))
				{
					if (path == null || !path.Found || path.NodeCount < 2) { continue; }
					var list = path.NodesReversed.ToList();
					list.Reverse();
					if (nodes == null || list.Count < nodes.Count) { nodes = list; from = s; }
				}
			}
			return nodes != null;
		}

		// Starts a crusade at the colony; members null picks them. Returns the army or null.
		public static CrusadeArmy Start(Map home, List<Faction> members = null)
		{
			if (home == null) { return null; }
			bool forced = members != null;
			members ??= PickMembers();
			int need = forced ? 1 : SettlementThreatsMod.Settings.crusadeMinFactions;
			if (members.Count < need)
			{
				ThreatsComponent.Log($"crusade: {members.Count} member factions, need {need}");
				return null;
			}
			if (!TryFindRoute(members[0], home, out Settlement from, out List<PlanetTile> nodes))
			{
				ThreatsComponent.Log($"crusade: no path from {members[0].Name} to the colony");
				return null;
			}
			Settings st = SettlementThreatsMod.Settings;
			int ticks = CaravanArrivalTimeEstimator.EstimatedTicksToArrive(from.Tile, home.Tile, null);
			ticks = Mathf.Max(GenDate.TicksPerDay * 3, Mathf.RoundToInt(Mathf.Max(ticks, GenDate.TicksPerDay) * st.crusadeSlowdown));
			var army = (CrusadeArmy)WorldObjectMaker.MakeWorldObject(DefOfs.ST_CrusadeArmy);
			army.SetFaction(members[0]);
			army.Tile = from.Tile;
			army.Setup(members, nodes, home, ticks);
			army.reason = CrusadeReasons.Pick(home, out Pawn accused);
			army.accused = accused;
			army.penance = CrusadeReasons.Penance(home);
			Find.WorldObjects.Add(army);
			ThreatsComponent.Get.lastCrusadeTick = Find.TickManager.TicksGame;
			string why = army.reason != CrusadeReason.Heresy ? CrusadeReasons.Accusation(army.reason, accused) : ModsConfig.IdeologyActive && members[0].ideos?.PrimaryIdeo != null && Faction.OfPlayer.ideos?.PrimaryIdeo != null
				? "ST_CrusadeIdeology".Translate(Faction.OfPlayer.ideos.PrimaryIdeo.name, members[0].ideos.PrimaryIdeo.name)
				: "ST_CrusadeHeresy".Translate();
			string demand = army.reason == CrusadeReason.Heresy ? "ST_CrusadeDemandPenance".Translate(army.penance) : "ST_CrusadeDemandAccused".Translate(accused.LabelShort, army.penance);
			var letter = (ChoiceLetter_Crusade)LetterMaker.MakeLetter(CrusadeReasons.Title(army.reason),
				"ST_CrusadeBody".Translate(
				members[0].Name, why, from.LabelCap, string.Join(", ", members.Select(f => f.Name)), (ticks / (float)GenDate.TicksPerDay).ToString("F1")) + "\n\n" + demand,
				DefOfs.ST_CrusadeHerald, new LookTargets(army), members[0]);
			letter.army = army;
			Find.LetterStack.ReceiveLetter(letter);
			ThreatsComponent.Log($"crusade ({army.reason}, accused {accused?.LabelShort ?? "-"}) of {string.Join(", ", members.Select(f => f.Name))} from {from.LabelCap}, {nodes.Count} tiles, {ticks / (float)GenDate.TicksPerDay:F1} days");
			return army;
		}
	}

	public class CrusadeArmy : WorldObject
	{
		public List<Faction> members = new List<Faction>();
		public List<PlanetTile> nodes = new List<PlanetTile>();
		public Map target;
		public int startTick;
		public int travelTicks;
		public bool arrived;
		public CrusadeReason reason;
		public Pawn accused;
		public int penance;
		public bool byPods;
		public int lastArmed;
		public bool lastBarrage;
		// Tick the colony's map went missing with no new home yet (gravship in flight); -1 when not waiting.
		public int lostTick = -1;
		// Share of the army still fighting fit (1 = full); caravan battles wear it down.
		public float strength = 1f;
		// A caravan battle in progress: its map, the army's pawns there and how many of them are out.
		public Map battleMap;
		public List<Pawn> battlePawns = new List<Pawn>();
		public int battleLost;
		public const float DisbandStrength = 0.2f;
		private const int WaitForHomeTicks = 15 * GenDate.TicksPerDay;

		public bool CanHandOverAccused => accused != null && !accused.Dead && !accused.Destroyed && accused.Spawned && accused.Map == target && accused.IsFreeColonist;

		public void Setup(List<Faction> members, List<PlanetTile> nodes, Map target, int travelTicks)
		{
			this.members = members.ToList();
			this.nodes = nodes;
			this.target = target;
			this.travelTicks = travelTicks;
			startTick = Find.TickManager.TicksGame;
		}

		public float Progress => travelTicks <= 0 ? 1f : Mathf.Clamp01((Find.TickManager.TicksGame - startTick) / (float)travelTicks);
		public int TicksLeft => Mathf.Max(0, startTick + travelTicks - Find.TickManager.TicksGame);
		public float DaysLeft => TicksLeft / (float)GenDate.TicksPerDay;

		private float NodePos => Progress * (nodes.Count - 1);

		public override Vector3 DrawPos
		{
			get
			{
				if (nodes.Count < 2) { return base.DrawPos; }
				float pos = NodePos;
				int i = Mathf.Min(Mathf.FloorToInt(pos), nodes.Count - 2);
				return Vector3.Slerp(Find.WorldGrid.GetTileCenter(nodes[i]), Find.WorldGrid.GetTileCenter(nodes[i + 1]), pos - i);
			}
		}

		public override Color ExpandingIconColor => Faction?.Color ?? Color.red;

		protected override void TickInterval(int delta)
		{
			base.TickInterval(delta);
			if (arrived || nodes.Count < 2) { return; }
			if (battlePawns.Count > 0)
			{
				// The march waits while the army fights a caravan.
				startTick += delta;
				if (battleMap != null && Find.Maps.Contains(battleMap)) { CountLosses(); return; }
				EndBattle();
				if (Destroyed) { return; }
			}
			int i = Mathf.Min(Mathf.RoundToInt(NodePos), nodes.Count - 1);
			if (Tile != nodes[i]) { Tile = nodes[i]; }
			CheckMembers();
			if (!Destroyed && target != null && Progress >= 1f) { Arrive(); }
		}

		// Members that made peace or were defeated leave; without its leader the army breaks up.
		// If the colony left (gravship, abandoned map), the army follows it: by land when there is a path,
		// by drop pods for spacer factions and above, otherwise it loses the trail and breaks up.
		public void CheckMembers()
		{
			members.RemoveAll(f => f == null || f.defeated || !f.HostileTo(Faction.OfPlayer));
			if (members.Count > 0 && members[0] == Faction && (target == null || !Find.Maps.Contains(target)))
			{
				target = null;
				if (Retarget()) { lostTick = -1; }
				else if (Candidates.MainHome() == null)
				{
					// No home yet: the colony may be in flight. Wait for it to land, but not forever.
					if (lostTick < 0) { lostTick = Find.TickManager.TicksGame; ThreatsComponent.Log($"crusade of {Faction.Name} waits for the colony to land"); }
					if (Find.TickManager.TicksGame - lostTick < WaitForHomeTicks) { return; }
				}
			}
			if (members.Count == 0 || members[0] != Faction || target == null || !Find.Maps.Contains(target))
			{
				Messages.Message("ST_CrusadeDisbanded".Translate(Faction?.Name), MessageTypeDefOf.PositiveEvent);
				Destroy();
			}
		}

		// The colony's map is gone: march on its new home, or follow it by drop pods. Returns true if the army goes on.
		public bool Retarget()
		{
			Map home = Candidates.MainHome();
			if (home == null) { return false; }
			Settings st = SettlementThreatsMod.Settings;
			List<PlanetTile> path = null;
			if (home.Tile.Layer == Tile.Layer)
			{
				using (WorldPath wp = Tile.Layer.Pather.FindPath(Tile, home.Tile, null))
				{
					if (wp != null && wp.Found && wp.NodeCount >= 2) { path = wp.NodesReversed.ToList(); path.Reverse(); }
				}
			}
			int ticks;
			string how;
			if (path != null)
			{
				ticks = Mathf.Max(GenDate.TicksPerDay, Mathf.RoundToInt(Mathf.Max(CaravanArrivalTimeEstimator.EstimatedTicksToArrive(Tile, home.Tile, null), GenDate.TicksPerDay) * st.crusadeSlowdown));
				byPods = false;
				how = "ST_CrusadeFollowLand".Translate();
			}
			else if (Faction.def.techLevel >= TechLevel.Spacer)
			{
				path = new List<PlanetTile> { Tile, Tile };
				ticks = Mathf.RoundToInt(Rand.Range(1f, 2f) * GenDate.TicksPerDay);
				byPods = true;
				how = "ST_CrusadeFollowPods".Translate();
			}
			else
			{
				ThreatsComponent.Log($"crusade of {Faction.Name} lost the colony's trail");
				return false;
			}
			target = home;
			nodes = path;
			startTick = Find.TickManager.TicksGame;
			travelTicks = ticks;
			Find.LetterStack.ReceiveLetter("ST_CrusadeFollowTitle".Translate(), "ST_CrusadeFollowBody".Translate(Faction.Name, how, (ticks / (float)GenDate.TicksPerDay).ToString("F1")), LetterDefOf.ThreatBig, new LookTargets(this), Faction);
			ThreatsComponent.Log($"crusade of {Faction.Name} follows the colony ({(byPods ? "pods" : "land")}), {ticks / (float)GenDate.TicksPerDay:F1} days");
			return true;
		}

		public FloatMenuAcceptanceReport CanBeAttackedBy(Caravan caravan)
		{
			if (Destroyed || arrived || battlePawns.Count > 0 || Faction == null || !Faction.HostileTo(Faction.OfPlayer)) { return false; }
			if (caravan == null || !caravan.PawnsListForReading.Any(p => p.IsColonist && !p.Downed && !p.WorkTagIsDisabled(WorkTags.Violent)))
			{
				return FloatMenuAcceptanceReport.WithFailReason("ST_CrusadeNoFighters".Translate());
			}
			// Inside a settlement the fight would land on that settlement's map; catch the army on the road.
			if (Find.WorldObjects.MapParentAt(Tile) != null || (InReach(caravan) && Find.WorldObjects.MapParentAt(caravan.Tile) != null))
			{
				return FloatMenuAcceptanceReport.WithFailReason("ST_CrusadeInSettlement".Translate());
			}
			return true;
		}

		public bool InReach(Caravan caravan) => caravan != null && Find.WorldGrid.ApproxDistanceInTiles(caravan.Tile, Tile) <= 3f;

		public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Caravan caravan)
		{
			foreach (FloatMenuOption o in base.GetFloatMenuOptions(caravan)) { yield return o; }
			foreach (FloatMenuOption o in CaravanArrivalActionUtility.GetFloatMenuOptions(() => CanBeAttackedBy(caravan), () => new CaravanArrivalAction_AttackCrusade(this), "ST_AttackCrusade".Translate(Faction?.Name), caravan, Tile, this))
			{
				yield return o;
			}
		}

		// Points of the army's vanguard that meets a caravan; members share them as in Arrive.
		public float BattlePoints(Faction f)
		{
			Map home = target ?? Candidates.MainHome();
			float total = (home != null ? StorytellerUtility.DefaultThreatPointsNow(home) : 1000f) * SettlementThreatsMod.Settings.crusadePointsFactor * strength * SettlementThreatsMod.Settings.crusadeBattleShare;
			float share = f == Faction ? 1.5f : 1f;
			return Mathf.Max(f.def.MinPointsToGeneratePawnGroup(PawnGroupKindDefOf.Combat) * 1.05f, total * share / (members.Count + 0.5f));
		}

		// The caravan caught the army: its vanguard fights the caravan on a temporary map. Returns the map, or null.
		public Map StartBattle(Caravan caravan)
		{
			if (!CanBeAttackedBy(caravan).Accepted) { return null; }
			var byFaction = new List<(Faction f, List<Pawn> pawns)>();
			foreach (Faction f in members)
			{
				var parms = new PawnGroupMakerParms { groupKind = PawnGroupKindDefOf.Combat, tile = caravan.Tile, faction = f, points = BattlePoints(f), generateFightersOnly = true };
				List<Pawn> pawns = PawnGroupMakerUtility.GeneratePawns(parms).ToList();
				if (pawns.Count > 0) { byFaction.Add((f, pawns)); }
			}
			var all = byFaction.SelectMany(x => x.pawns).ToList();
			if (all.Count == 0) { ThreatsComponent.Log($"crusade battle: no pawns generated for {Faction.Name}"); return null; }
			if (Faction.def.techLevel <= TechLevel.Medieval || Rand.Chance(0.5f))
			{
				CrusadeReasons.ArmWithFire(byFaction.Where(x => x.f == Faction).SelectMany(x => x.pawns).ToList(), Faction.def.techLevel);
			}
			Map map = CaravanIncidentUtility.SetupCaravanAttackMap(caravan, all, true);
			foreach (var (f, pawns) in byFaction)
			{
				LordMaker.MakeNewLord(f, new LordJob_AssaultColony(f, true, false), map, pawns);
			}
			battleMap = map;
			battlePawns = all;
			battleLost = 0;
			Find.LetterStack.ReceiveLetter("ST_CrusadeBattleTitle".Translate(), "ST_CrusadeBattleBody".Translate(Faction.Name, all.Count, strength.ToStringPercent()), LetterDefOf.ThreatBig, new LookTargets(all), Faction);
			ThreatsComponent.Log($"crusade battle: {all.Count} pawns of {byFaction.Count} factions, strength {strength:F2}");
			return map;
		}

		private static bool OutOfFight(Pawn p) => p == null || p.Dead || p.Destroyed || p.Downed || p.IsPrisonerOfColony || p.Faction == Faction.OfPlayer;

		public void CountLosses()
		{
			battleLost = Mathf.Max(battleLost, battlePawns.Count(OutOfFight));
		}

		// The battle map is gone: the army loses its vanguard's share for every pawn put out of the fight.
		public void EndBattle()
		{
			if (battleMap != null && Find.Maps.Contains(battleMap)) { CountLosses(); }
			int count = battlePawns.Count;
			float lost = count == 0 ? 0f : Mathf.Clamp01(battleLost / (float)count);
			float before = strength;
			strength = Mathf.Max(0f, strength - strength * SettlementThreatsMod.Settings.crusadeBattleShare * lost);
			battlePawns = new List<Pawn>();
			battleMap = null;
			battleLost = 0;
			ThreatsComponent.Log($"crusade battle over: lost {lost:P0}, strength {before:F2} -> {strength:F2}");
			if (strength < DisbandStrength)
			{
				TurnBack("ST_CrusadeBroken".Translate(Faction?.Name));
				return;
			}
			Messages.Message("ST_CrusadeWeakened".Translate(Faction?.Name, strength.ToStringPercent()), this, MessageTypeDefOf.PositiveEvent);
		}

		public void HandOverAccused()
		{
			if (!CanHandOverAccused) { return; }
			CrusadeReasons.Burn(accused, Faction);
			TurnBack("ST_CrusadeSatisfied".Translate(Faction.Name, accused.LabelShort));
		}

		public void PayPenance()
		{
			if (target == null || Candidates.SilverOn(target) < penance) { return; }
			Candidates.TakeSilver(target, penance);
			TurnBack("ST_CrusadePenanceTaken".Translate(Faction.Name, penance));
		}

		private void TurnBack(string why)
		{
			Messages.Message(why, MessageTypeDefOf.PositiveEvent);
			ThreatsComponent.Log("crusade turned back: " + why);
			Destroy();
		}

		// One raid per member faction at once, sharing the crusade's points; returns the raids started.
		public int Arrive()
		{
			arrived = true;
			CheckMembers();
			if (Destroyed) { return 0; }
			if (target == null) { arrived = false; return 0; }
			Settings st = SettlementThreatsMod.Settings;
			float total = StorytellerUtility.DefaultThreatPointsNow(target) * st.crusadePointsFactor * strength;
			int started = 0;
			bool leaderCame = false;
			foreach (Faction f in members)
			{
				float share = f == Faction ? 1.5f : 1f;
				var parms = new IncidentParms
				{
					target = target,
					faction = f,
					points = Mathf.Max(f.def.MinPointsToGeneratePawnGroup(PawnGroupKindDefOf.Combat) * 1.05f, total * share / (members.Count + 0.5f)),
					raidStrategy = RaidStrategyDefOf.ImmediateAttack,
					raidArrivalMode = byPods ? PawnsArrivalModeDefOf.EdgeDrop : PawnsArrivalModeDefOf.EdgeWalkIn,
					forced = true,
				};
				// AllPawns also holds pawns still inside drop pods, so raiders arriving by pods get armed too.
				var before = new HashSet<Pawn>(target.mapPawns.AllPawns.Where(x => x.Faction == f));
				if (RaidMotives.Silent(() => IncidentDefOf.RaidEnemy.Worker.TryExecute(parms)))
				{
					started++;
					if (f == Faction)
					{
						leaderCame = true;
						lastArmed = CrusadeReasons.ArmWithFire(target.mapPawns.AllPawns.Where(x => x.Faction == f && !before.Contains(x)).ToList(), f.def.techLevel);
					}
				}
			}
			if (started == 0)
			{
				ThreatsComponent.Log($"crusade of {Faction.Name} arrived, but no raid could be generated");
				Destroy();
				return 0;
			}
			lastBarrage = leaderCame && FireBarrage.Start(target, Faction, Faction.def.techLevel) != null;
			Find.LetterStack.ReceiveLetter("ST_CrusadeArrivedTitle".Translate(), "ST_CrusadeArrivedBody".Translate(Faction.Name, string.Join(", ", members.Select(f => f.Name))), LetterDefOf.ThreatBig, new LookTargets(target.Parent), Faction);
			ThreatsComponent.Log($"crusade arrived: {started}/{members.Count} raids, {total:F0} points, fire-armed {lastArmed}, barrage {lastBarrage}, pods {byPods}");
			Destroy();
			return started;
		}

		public override string GetInspectString()
		{
			var sb = new StringBuilder(base.GetInspectString());
			if (sb.Length > 0) { sb.AppendLine(); }
			sb.AppendLine("ST_CrusadeInspect".Translate(target?.Parent == null ? "ST_YourColony".Translate() : target.Parent.LabelCap).ToString());
			sb.AppendLine("ST_CrusadeArmies".Translate(string.Join(", ", members.Select(f => f.Name))).ToString());
			sb.Append("ST_CrusadeArrival".Translate(DaysLeft.ToString("F1")).ToString());
			if (strength < 0.999f) { sb.AppendLine(); sb.Append("ST_CrusadeStrength".Translate(strength.ToStringPercent()).ToString()); }
			if (battlePawns.Count > 0) { sb.AppendLine(); sb.Append("ST_CrusadeFighting".Translate().ToString()); }
			return sb.ToString();
		}

		public override void ExposeData()
		{
			base.ExposeData();
			Scribe_Collections.Look(ref members, "members", LookMode.Reference);
			Scribe_Collections.Look(ref nodes, "nodes", LookMode.Value);
			Scribe_References.Look(ref target, "target");
			Scribe_Values.Look(ref startTick, "startTick");
			Scribe_Values.Look(ref travelTicks, "travelTicks");
			Scribe_Values.Look(ref arrived, "arrived");
			Scribe_Values.Look(ref reason, "reason");
			Scribe_References.Look(ref accused, "accused");
			Scribe_Values.Look(ref penance, "penance");
			Scribe_Values.Look(ref byPods, "byPods");
			Scribe_Values.Look(ref lostTick, "lostTick", -1);
			Scribe_Values.Look(ref strength, "strength", 1f);
			Scribe_References.Look(ref battleMap, "battleMap");
			Scribe_Collections.Look(ref battlePawns, "battlePawns", LookMode.Reference);
			Scribe_Values.Look(ref battleLost, "battleLost");
			if (Scribe.mode == LoadSaveMode.PostLoadInit)
			{
				members ??= new List<Faction>();
				members.RemoveAll(f => f == null);
				nodes ??= new List<PlanetTile>();
				// A pawn that was discarded while saved (dead, gone with its map) counts as lost; keep the slot.
				battlePawns ??= new List<Pawn>();
			}
		}
	}
}
