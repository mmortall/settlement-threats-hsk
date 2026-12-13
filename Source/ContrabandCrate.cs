using System.Collections.Generic;
using System.Linq;
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace SettlementThreats
{
	// A sealed smuggler's crate. The cargo inside is tracked by crate, not by def, so the colony's own organs or
	// rifles never count as contraband. It cannot be opened while the police or the owners still hunt it.
	public class ContrabandCrate : ThingWithComps, IThingHolder
	{
		public ThingOwner<Thing> contents;

		public ContrabandCrate() { contents = new ThingOwner<Thing>(this, false, LookMode.Deep); }

		public ThingOwner GetDirectlyHeldThings() => contents;

		public void GetChildHolders(List<IThingHolder> outChildren) => ThingOwnerUtility.AppendThingHoldersFromThings(outChildren, GetDirectlyHeldThings());

		public float ContentsValue => contents.Sum(t => t.MarketValue * t.stackCount);

		// Hunted: part of the running contraband affair, or the target of a patrol or owners' raid on this map.
		public bool Hunted
		{
			get
			{
				if (Contraband.Tracks(this)) { return true; }
				Map map = MapHeld;
				return map != null && map.lordManager.lords.Any(l => (l.LordJob as LordJob_Seize)?.crates.Contains(this) == true || (l.LordJob as LordJob_GrabCargo)?.crates.Contains(this) == true);
			}
		}

		public override string GetInspectString()
		{
			var sb = new StringBuilder(base.GetInspectString());
			if (sb.Length > 0) { sb.AppendLine(); }
			sb.Append("ST_CrateContents".Translate(string.Join(", ", contents.Select(t => t.LabelCap)), ContentsValue.ToString("F0")));
			if (Hunted) { sb.AppendLine().Append("ST_CrateHunted".Translate()); }
			return sb.ToString();
		}

		public override IEnumerable<Gizmo> GetGizmos()
		{
			foreach (Gizmo g in base.GetGizmos()) { yield return g; }
			var open = new Command_Action
			{
				defaultLabel = "ST_CrateOpen".Translate(),
				defaultDesc = "ST_CrateOpenDesc".Translate(),
				icon = TexCommand.Install,
				action = Open,
			};
			if (!Spawned) { open.Disable(); }
			else if (Hunted) { open.Disable("ST_CrateHunted".Translate()); }
			yield return open;
		}

		// Spills the cargo next to the crate; the crate is gone.
		public void Open()
		{
			if (!Spawned || Hunted) { return; }
			Map map = Map;
			IntVec3 pos = Position;
			foreach (Thing t in contents.ToList()) { contents.TryDrop(t, pos, map, ThingPlaceMode.Near, out _); }
			// No room for everything: what did not fit stays inside for the next try.
			if (contents.Count > 0)
			{
				Messages.Message("ST_CrateNoRoom".Translate(), this, MessageTypeDefOf.RejectInput, false);
				return;
			}
			ThreatsComponent.Log($"crate opened at {pos}");
			Destroy(DestroyMode.Vanish);
		}

		// Burned, smashed or carried off the map: the cargo goes with the crate.
		public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
		{
			Contraband.Notify_CrateGone(this);
			contents.ClearAndDestroyContents();
			base.Destroy(mode);
		}

		public override void ExposeData()
		{
			base.ExposeData();
			Scribe_Deep.Look(ref contents, "contents", this);
			if (Scribe.mode == LoadSaveMode.PostLoadInit) { contents ??= new ThingOwner<Thing>(this, false, LookMode.Deep); }
		}

		// Packs the cargo into 2..6 crates of about equal value (largest item first into the lightest crate).
		public static List<ContrabandCrate> Pack(List<Thing> cargo)
		{
			int n = Mathf.Clamp(cargo.Count, 2, 6);
			if (cargo.Count == 1) { n = 1; }
			var crates = new List<ContrabandCrate>();
			for (int i = 0; i < n; i++) { crates.Add((ContrabandCrate)ThingMaker.MakeThing(DefOfs.ST_ContrabandCrate)); }
			foreach (Thing t in cargo.OrderByDescending(t => t.MarketValue * t.stackCount))
			{
				ContrabandCrate lightest = crates.MinBy(c => c.ContentsValue);
				lightest.contents.TryAdd(t, canMergeWithExistingStacks: false);
			}
			crates.RemoveAll(c => { if (c.contents.Count > 0) { return false; } c.Destroy(); return true; });
			return crates;
		}
	}
}
