using System.Collections.Generic;
using System.Linq;
using System.Text;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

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
			Faction leader = forcedLeader ?? able.Where(f => HeresyScore(f) > 0).OrderByDescending(HeresyScore).ThenBy(_ => Rand.Value).FirstOrDefault();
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
			Find.WorldObjects.Add(army);
			ThreatsComponent.Get.lastCrusadeTick = Find.TickManager.TicksGame;
			string why = ModsConfig.IdeologyActive && members[0].ideos?.PrimaryIdeo != null && Faction.OfPlayer.ideos?.PrimaryIdeo != null
				? $"Their high priests call {Faction.OfPlayer.ideos.PrimaryIdeo.name} a heresy against {members[0].ideos.PrimaryIdeo.name}."
				: "They call your colony a heresy that must be burned out.";
			Find.LetterStack.ReceiveLetter("Crusade",
				$"{members[0].Name} declares a crusade against your colony. {why}\n\nThe army marches from {from.LabelCap}: {string.Join(", ", members.Select(f => f.Name))}. It will reach your colony in about {ticks / (float)GenDate.TicksPerDay:F1} days and attack with everything it has, to loot your base and kill your people.\n\nYou can follow it on the world map.",
				LetterDefOf.ThreatBig, new LookTargets(army), members[0]);
			ThreatsComponent.Log($"crusade of {string.Join(", ", members.Select(f => f.Name))} from {from.LabelCap}, {nodes.Count} tiles, {ticks / (float)GenDate.TicksPerDay:F1} days");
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
			int i = Mathf.Min(Mathf.RoundToInt(NodePos), nodes.Count - 1);
			if (Tile != nodes[i]) { Tile = nodes[i]; }
			CheckMembers();
			if (!Destroyed && Progress >= 1f) { Arrive(); }
		}

		// Members that made peace or were defeated leave; without its leader the army breaks up.
		public void CheckMembers()
		{
			members.RemoveAll(f => f == null || f.defeated || !f.HostileTo(Faction.OfPlayer));
			if (members.Count == 0 || members[0] != Faction || target == null || !Find.Maps.Contains(target))
			{
				Messages.Message($"The crusade of {Faction?.Name} has broken up.", MessageTypeDefOf.PositiveEvent);
				Destroy();
			}
		}

		// One raid per member faction at once, sharing the crusade's points; returns the raids started.
		public int Arrive()
		{
			arrived = true;
			CheckMembers();
			if (Destroyed) { return 0; }
			Settings st = SettlementThreatsMod.Settings;
			float total = StorytellerUtility.DefaultThreatPointsNow(target) * st.crusadePointsFactor;
			int started = 0;
			foreach (Faction f in members)
			{
				float share = f == Faction ? 1.5f : 1f;
				var parms = new IncidentParms
				{
					target = target,
					faction = f,
					points = Mathf.Max(f.def.MinPointsToGeneratePawnGroup(PawnGroupKindDefOf.Combat) * 1.05f, total * share / (members.Count + 0.5f)),
					raidStrategy = RaidStrategyDefOf.ImmediateAttack,
					raidArrivalMode = PawnsArrivalModeDefOf.EdgeWalkIn,
					forced = true,
				};
				if (IncidentDefOf.RaidEnemy.Worker.TryExecute(parms)) { started++; }
			}
			Find.LetterStack.ReceiveLetter("The crusade has arrived", $"The crusade of {Faction.Name} has reached your colony: {string.Join(", ", members.Select(f => f.Name))}.", LetterDefOf.ThreatBig, new LookTargets(target.Parent), Faction);
			ThreatsComponent.Log($"crusade arrived: {started}/{members.Count} raids, {total:F0} points");
			Destroy();
			return started;
		}

		public override string GetInspectString()
		{
			var sb = new StringBuilder(base.GetInspectString());
			if (sb.Length > 0) { sb.AppendLine(); }
			sb.AppendLine($"Crusade against {target?.Parent?.LabelCap ?? "your colony"}");
			sb.AppendLine($"Armies: {string.Join(", ", members.Select(f => f.Name))}");
			sb.Append($"Arrives in {DaysLeft:F1} days");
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
			if (Scribe.mode == LoadSaveMode.PostLoadInit)
			{
				members ??= new List<Faction>();
				members.RemoveAll(f => f == null);
				nodes ??= new List<PlanetTile>();
			}
		}
	}
}
