using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace SettlementThreats
{
	// World map: a pulsing red badge with the problem's icon at the top-right corner of every problem
	// settlement's icon, drawn after the vanilla expanding icons so it shows at every zoom level.
	public static class WorldIcon
	{
		private static Texture2D attackIcon;

		public static Texture2D IconFor(ProblemKind kind, Faction faction = null)
		{
			ThingDef def = Problems.BuildingDef(kind, faction);
			if (def?.uiIcon != null && def.uiIcon != BaseContent.BadTex) { return def.uiIcon; }
			if (attackIcon == null) { attackIcon = ContentFinder<Texture2D>.Get("UI/Commands/Attack", false) ?? BaseContent.BadTex; }
			return attackIcon;
		}

		public static Rect BadgeRect(Settlement s)
		{
			Rect icon = ExpandableWorldObjectsUtility.ExpandedIconScreenRect(s);
			float size = Mathf.Max(16f, icon.width * 0.6f);
			return new Rect(icon.xMax - size * 0.6f, icon.y - size * 0.4f, size, size);
		}

		public static void DrawAll()
		{
			ThreatsComponent comp = ThreatsComponent.Get;
			if (comp == null || comp.problems.Count == 0 || !SettlementThreatsMod.Settings.worldIcon) { return; }
			float pulse = GenMath.LerpDouble(-1f, 1f, 0.65f, 1f, Mathf.Sin(Time.time * 4f));
			foreach (Problem p in comp.problems)
			{
				Settlement s = p.settlement;
				if (s == null || !s.Spawned || s.HiddenBehindTerrainNow() || s.Tile.Layer != Find.WorldSelector.SelectedLayer) { continue; }
				Rect r = BadgeRect(s);
				Widgets.DrawBoxSolid(r, new Color(0.55f * pulse, 0.05f, 0.05f, 0.9f));
				GUI.color = new Color(1f, 0.35f, 0.3f);
				Widgets.DrawBox(r, 1);
				GUI.color = Color.white;
				GUI.DrawTexture(r.ContractedBy(r.width * 0.12f), IconFor(p.kind, p.faction), ScaleMode.ScaleToFit);
			}
			GUI.color = Color.white;
		}
	}

	[HarmonyPatch(typeof(ExpandableWorldObjectsUtility), nameof(ExpandableWorldObjectsUtility.ExpandableWorldObjectsOnGUI))]
	public static class Patch_WorldIcon
	{
		public static void Postfix()
		{
			if (Event.current.type != EventType.Repaint || !DebugViewSettings.drawWorldObjects) { return; }
			try { WorldIcon.DrawAll(); }
			catch (System.Exception e) { Log.ErrorOnce($"[Settlement Threats] world icon: {e}", 0x5E77_1C0); }
		}
	}
}
