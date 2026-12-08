using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using RimWorld.BaseGen;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace SettlementThreats
{
	// On every Settlement (XML patch): shows the problem and its timer, offers late payment, and ends the
	// problem when the settlement is destroyed.
	public class ProblemComp : WorldObjectComp
	{
		private Problem Problem => parent is Settlement s ? ThreatsComponent.Get?.ProblemOf(s) : null;

		public override string CompInspectStringExtra()
		{
			Problem p = Problem;
			return p == null ? null : $"Problem settlement: {Problems.Short(p.kind)}, {p.DaysLeft} days left";
		}

		public override IEnumerable<Gizmo> GetGizmos()
		{
			Problem p = Problem;
			if (p == null || p.kind == ProblemKind.Cannibals) { yield break; }
			int fee = Mathf.RoundToInt(p.fee * SettlementThreatsMod.Settings.latePayFactor);
			Map map = p.map ?? Candidates.MainHome();
			var cmd = new Command_Action
			{
				defaultLabel = $"Pay {fee} silver",
				defaultDesc = $"Pay {p.faction.Name} the tribute now ({SettlementThreatsMod.Settings.latePayFactor:F1}x the first demand) to end the problem. The silver is taken from your colony map.",
				icon = ThingDefOf.Silver.uiIcon,
				action = () => ThreatsComponent.Get.PayLater(p),
			};
			if (map == null || Candidates.SilverOn(map) < fee) { cmd.Disable($"need {fee} silver on the colony map"); }
			yield return cmd;
		}

		// The settlement map was just generated (the player arrived): place the battery or beacon.
		public override void PostMapGenerate()
		{
			if (parent is Settlement st && st.Map != null) { Captives.Free(st, st.Map); }
			Problem p = Problem;
			if (p == null) { return; }
			if (parent is Settlement ps && ps.Map != null) { Rewards.SpawnCaptives(ps, ps.Map); }
			Building b = Problems.SpawnBuilding(p);
			if (b != null) { Messages.Message($"The {b.LabelNoCount} of {parent.LabelCap} is here. Destroy it to end the problem.", b, MessageTypeDefOf.NeutralEvent, historical: false); }
		}

		public override void PostDestroy()
		{
			Problem p = Problem;
			if (p != null) { ThreatsComponent.Get.EndProblem(p, "the settlement was destroyed"); }
		}
	}

	// A problem settlement keeps a bigger stockpile: the reward for attacking it.
	[HarmonyPatch(typeof(SymbolResolver_Settlement), nameof(SymbolResolver_Settlement.Resolve))]
	public static class Patch_ProblemLoot
	{
		public static void Prefix(ref ResolveParams rp)
		{
			Map map = BaseGen.globalSettings.map;
			if (!(map?.Parent is Settlement s) || ThreatsComponent.Get?.IsProblem(s) != true) { return; }
			rp.lootMarketValue = (rp.lootMarketValue ?? 1800f) * SettlementThreatsMod.Settings.lootFactor;
		}
	}
}
