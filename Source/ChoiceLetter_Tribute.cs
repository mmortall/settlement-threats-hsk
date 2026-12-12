using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace SettlementThreats
{
	// The messenger's demand: pay silver (or hand over a pawn, for cannibals), or refuse.
	public class ChoiceLetter_Tribute : ChoiceLetter
	{
		public override IEnumerable<DiaOption> Choices
		{
			get
			{
				PendingDemand d = ThreatsComponent.Get.pending;
				if (ArchivedOnly || d == null)
				{
					yield return Option_Close;
					yield break;
				}
				if (d.kind == ProblemKind.Cannibals)
				{
					IEnumerable<Pawn> offer = d.map.mapPawns.PrisonersOfColonySpawned.Concat(d.map.mapPawns.SlavesOfColonySpawned).Concat(d.map.mapPawns.FreeColonistsSpawned).Distinct().Take(10);
					foreach (Pawn p in offer)
					{
						Pawn victim = p;
						yield return new DiaOption((victim.IsPrisonerOfColony ? "ST_HandOverPrisoner" :
							victim.IsSlaveOfColony ? "ST_HandOverSlave" : "ST_HandOver").Translate(victim.LabelShort))
						{
							action = () => { ThreatsComponent.Get.HandOver(victim); Find.LetterStack.RemoveLetter(this); },
							resolveTree = true,
						};
					}
				}
				else
				{
					var pay = new DiaOption("ST_PaySilver".Translate(d.fee))
					{
						action = () => { ThreatsComponent.Get.Pay(); Find.LetterStack.RemoveLetter(this); },
						resolveTree = true,
					};
					if (Candidates.SilverOn(d.map) < d.fee) { pay.Disable("ST_NeedMapSilver".Translate(d.fee)); }
					yield return pay;
				}
				yield return new DiaOption("ST_Refuse".Translate())
				{
					action = () => { ThreatsComponent.Get.Refuse("ST_Refused".Translate()); Find.LetterStack.RemoveLetter(this); },
					resolveTree = true,
				};
				yield return Option_Postpone;
			}
		}

		public override bool CanShowInLetterStack => base.CanShowInLetterStack && ThreatsComponent.Get?.pending != null;
	}
}
