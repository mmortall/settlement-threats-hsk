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
			if (p != null) { return "ST_ProblemInspect".Translate(Problems.Short(p.kind), p.DaysLeft); }
			return parent is Settlement o && Outposts.Is(o) ? "ST_OutpostInspect".Translate(Outposts.DaysLeft(o).ToString("F0")) : null;
		}

		public override IEnumerable<Gizmo> GetGizmos()
		{
			Problem p = Problem;
			if (p == null || p.kind == ProblemKind.Cannibals) { yield break; }
			int fee = Mathf.RoundToInt(p.fee * SettlementThreatsMod.Settings.latePayFactor);
			Map map = p.map ?? Candidates.MainHome();
			var cmd = new Command_Action
			{
				defaultLabel = "ST_PaySilver".Translate(fee),
				defaultDesc = "ST_LatePayTooltip".Translate(p.faction.Name, SettlementThreatsMod.Settings.latePayFactor.ToString("F1")),
				icon = ThingDefOf.Silver.uiIcon,
				action = () => ThreatsComponent.Get.PayLater(p),
			};
			if (map == null || Candidates.SilverOn(map) < fee) { cmd.Disable("ST_NeedColonySilver".Translate(fee)); }
			yield return cmd;
		}

		// The settlement map was just generated (the player arrived): place the battery or beacon.
		public override void PostMapGenerate()
		{
			if (parent is Settlement st && st.Map != null) { Captives.Free(st, st.Map); Outposts.Trim(st, st.Map); }
			Problem p = Problem;
			if (p == null) { return; }
			if (parent is Settlement ps && ps.Map != null) { Rewards.SpawnCaptives(ps, ps.Map); }
			Building b = Problems.SpawnBuilding(p);
			if (b != null) { Messages.Message("ST_SourceFound".Translate(b.LabelNoCount, parent.LabelCap), b, MessageTypeDefOf.NeutralEvent, historical: false); }
		}

		public override void PostDestroy()
		{
			Problem p = Problem;
			if (p != null) { ThreatsComponent.Get.EndProblem(p, "ST_SettlementDestroyed".Translate()); }
		}
	}

	// A problem settlement keeps a bigger stockpile: the reward for attacking it. An outpost keeps a smaller one.
	[HarmonyPatch(typeof(SymbolResolver_Settlement), nameof(SymbolResolver_Settlement.Resolve))]
	public static class Patch_ProblemLoot
	{
		public static void Prefix(ref ResolveParams rp)
		{
			Map map = BaseGen.globalSettings.map;
			if (!(map?.Parent is Settlement s) || ThreatsComponent.Get == null) { return; }
			if (ThreatsComponent.Get.IsProblem(s)) { rp.lootMarketValue = (rp.lootMarketValue ?? 1800f) * SettlementThreatsMod.Settings.lootFactor; }
			else if (Outposts.Is(s)) { rp.lootMarketValue = (rp.lootMarketValue ?? 1800f) * SettlementThreatsMod.Settings.outpostDefenderShare; }
		}
	}
}
