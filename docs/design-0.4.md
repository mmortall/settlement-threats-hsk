# Settlement Threats 0.4 — raid variants and contraband rework (design)

Goal: raids and sieges feel less the same. Five new events plus a rework of contraband, from player feedback
(Discord, 2026-12-12): contraband should come with hints only, not a direct warning; the player should be able to
fight the police for half the loot, also fight the smugglers to keep everything, or not interfere.

Constraints: RimWorld 1.7 / Hardcore SK, Harmony only, no quests (event code only, as the rest of the mod),
safe to add to a running save, every event can be switched off and tuned in the settings, all player text in
8 languages. Raids started by this mod get no extra raid motive line (RaidMotives.Silent).

## 1. Turncoats (mercenaries change sides)

- Trigger: any hostile humanlike raid on a player home map (also raids from other mods and vanilla), not raids
  started by this mod, at least 5 humanlike raiders. Chance per raid `turncoatChance` (default 0.15).
- After the raid has arrived (about 1 in-game hour after it spawned; at once if they already fight), a letter:
  "N of the attackers shout that they would rather work for you." Price = sum of their market value ×
  `turncoatPriceFactor` (default 0.6), rounded.
- Choices:
  - Pay full price: they join the colony (SetFaction player, leave the raid lord, removed from the raid).
  - Pay half: they drop out of the raid and leave the map (own exit lord, non-hostile to the player).
  - Refuse / timeout (2 h): nothing.
- The turncoats are 20–35% of the raid's able humanlike pawns, never the last one, never downed, not mechs, not
  the raid's psycaster or leader if any. Silver must be on the map (as the tribute).
- Hook: postfix on `IncidentWorker_RaidEnemy.TryExecuteWorker`; find the new lord of `parms.faction` on the
  map. The offer is stored in `ThreatsComponent` (lord, pawns, fee, tick) and saved.

## 2. Saboteurs

- Night event (22:00–04:00 colony time) from a hostile humanlike faction with a settlement in reach; MTB
  `saboteurMtbDays` (default 25), after day 15, cooldown 10 days. Points × `saboteurPointsFactor` (0.35),
  at least 2 and at most 5 pawns.
- No warning; a small-threat letter only once they are on the map: "Shadows near the perimeter".
- Each saboteur picks a target: a power plant, battery, or a stack of flammable goods in a stockpile, nearest to
  its entry first, and goes there with `JobDefOf.Ignite`. After the fire, or if harmed, they flee (exit map).
  They fight back only when cornered (vanilla exit toil behaviour).
- Lord: `LordJob_Sabotage` (toil sabotage → exit map). Transitions: all targets lit, 3 h passed, or any
  saboteur harmed → exit.

## 3. Blockade

- A hostile faction with a settlement in reach sets up a camp near the map edge and blocks the colony:
  while the camp holds, trader caravans and visitors do not come to that map (prefix on
  `IncidentWorker_TraderCaravanArrival.CanFireNowSub` and `IncidentWorker_VisitorGroup.CanFireNowSub`).
- MTB `blockadeMtbDays` (40), after day 40, cooldown 30 days. Points × `blockadePointsFactor` (1.0).
- Raid strategy `ST_Blockade` (weight 0, forced only): `LordJob_Blockade` defends a point 10–20 cells from the
  edge (`LordToil_DefendPoint`), for `blockadeDays` (5) days, then leaves.
- A choice letter on arrival offers a toll (silver = tribute amount × 0.5) to lift it; pay → they leave.
- They assault the colony if they lose 30% of their pawns? No: they break and flee at 50% losses
  (vanilla flee), which ends the blockade. The player can also ignore it.

## 4. Prisoner ransom

- The colony holds a humanlike prisoner whose faction is not the player, not hidden, has a settlement and is
  not defeated. MTB `ransomMtbDays` (30), checked daily, cooldown 20 days, one at a time.
- A messenger of that faction comes (as tribute messenger, half a day): letter offers silver =
  prisoner market value × `ransomFactor` (1.0), goodwill +15 if accepted.
- Accept: the prisoner is released to the messenger (guest status cleared, joins messenger's lord, leaves),
  silver dropped next to the messenger.
- Refuse / timeout: goodwill −10. If the faction is hostile, 1–2 days later a raid comes for them; when it
  arrives, a prison break starts for that prisoner (`PrisonBreakUtility.StartPrisonBreak`).
- If the prisoner is gone (dead, released, recruited) before the answer, the offer ends quietly.

## 5. Scouts (false alarm)

- A small hostile group (points × `scoutPointsFactor` 0.3, 2–4 pawns) of a faction with a settlement in reach;
  MTB `scoutMtbDays` (20), after day 10, cooldown 10 days.
- Letter (small threat): "Strangers are watching the colony." They walk to a spot 20–30 cells from the colony
  centre, wait 2–4 h, then leave. If harmed they flee.
- When the lord ends: if any scout left the map alive and free, a real raid of that faction comes in 1–2 days
  with points × `scoutRaidFactor` (1.5). If none escaped, a message: "The scouts did not report back."

## 6. Contraband rework

New flow (setting `contrabandAsk`, default false):

1. Hint, no choice (ask mode off): "Hunters saw an unmarked shuttle low over the hills." 3–8 h later drop pods
   with the cargo land near the colony (`TradeDropSpot`). Letter: "Unmarked crates", contents named, owner
   faction hinted ("the crates carry the mark of X").
   Ask mode on: the old smuggler letter (accept / decline) instead, then the same flow.
2. Police patrol, 1–2 days later: the lawful faction (non-hostile, highest tech) arrives on foot to seize it
   (`LordJob_Seize`: carry the cargo off the map, the GrabCargo thief logic, non-hostile). Letter (neutral):
   "A patrol of X came to confiscate the crates. Let them, or stop them."
   - Let them: they take it and leave, goodwill +`contrabandPoliceGoodwill`/3; the run ends.
   - Stop them: harming a patrol pawn makes the faction hostile (goodwill −`contrabandPoliceGoodwill`) and
     the patrol fights (assault toil).
   - No police faction, or it is hostile: skip to step 3.
3. Smugglers' courier, 1–2 days after the patrol is gone with the cargo still (mostly) on the map:
   letter from the owner faction (hostile): "Half is yours for keeping it safe. Hand over our half."
   - Hand over half: half of each def is taken (pods pick it up, as the old buyback), the run ends.
   - Refuse / timeout: the owners raid for all of it (ST_GrabCargo, as now).
4. If the colony repels the owners, the cargo is the colony's.

Saves: old stages PoliceAsked and OwnersOffer stay in the enum. A save at PoliceAsked turns into the patrol;
OwnersOffer turns into the new half-share letter.

## Settings

A fourth settings column "Raid variants": per event an on/off box and MTB slider (turncoats: chance), plus
the one factor each. All saved with defaults.

## Tests (rim_modding ThreatsSuite)

- T60 turncoats: force a raid with ≥ 5 raiders, force the offer, pay full → pawns join, pay half → leave.
- T61 saboteurs: start, check the lord, the targets, that a fire starts within a few hours on a test map with
  a battery.
- T62 blockade: start, trader arrival `CanFireNow` false, pay toll → lord exits, `CanFireNow` true.
- T63 ransom: make a prisoner, start, accept → prisoner gone, silver on map; refuse on hostile → raid + break.
- T64 scouts: start, kill all → no follow-up raid; let one leave → raid scheduled.
- T65 contraband: hint → drop; patrol arrives; let it → cargo gone; stop it → hostile; courier half → half left.
- Save/load (run b) for every pending state; live run l covers all events with fast settings.
