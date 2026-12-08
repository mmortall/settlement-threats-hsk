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
						yield return new DiaOption($"Hand over {victim.LabelShort}{(victim.IsPrisonerOfColony ? " (prisoner)" : victim.IsSlaveOfColony ? " (slave)" : "")}")
						{
							action = () => { ThreatsComponent.Get.HandOver(victim); Find.LetterStack.RemoveLetter(this); },
							resolveTree = true,
						};
					}
				}
				else
				{
					var pay = new DiaOption($"Pay {d.fee} silver")
					{
						action = () => { ThreatsComponent.Get.Pay(); Find.LetterStack.RemoveLetter(this); },
						resolveTree = true,
					};
					if (Candidates.SilverOn(d.map) < d.fee) { pay.Disable($"need {d.fee} silver on the map"); }
					yield return pay;
				}
				yield return new DiaOption("Refuse")
				{
					action = () => { ThreatsComponent.Get.Refuse("refused"); Find.LetterStack.RemoveLetter(this); },
					resolveTree = true,
				};
				yield return Option_Postpone;
			}
		}

		public override bool CanShowInLetterStack => base.CanShowInLetterStack && ThreatsComponent.Get?.pending != null;
	}
}
