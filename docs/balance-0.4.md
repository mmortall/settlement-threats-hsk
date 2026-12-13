# Settlement Threats 0.4 — event pacing review

Read-only review of `Source/` at 2026-12-13 against `docs/design-0.4.md`. No game run.

**Method.** 1 day = 60000 ticks, 1 year = 60 days. `ThreatsComponent.GameComponentTick` runs every 2500 ticks
(24 checks/day); `Rand.MTBEventOccurs(mtb, 60000, 2500)` gives 1/mtb events per day, so an ungated event fires
60/mtb times a year. With an own cooldown `c` the cycle is `c + mtb`, so **rate/yr = 60/(c+mtb)**.
`Variants.GapOk` (one of saboteurs/blockade/ransom/scouts per `variantGapDays`) **rejects** a roll instead of
deferring it, so variant rates are further cut; solving the four-event fixed point gives a gap-open fraction of
~0.65 at defaults. Mod raids use `parms.forced = true` and never touch `Find.Storyteller`, so **everything below
is additive on top of vanilla raids** [verified: `Contraband.Raid`, `Problems.Raid`, `WantedColonist.SendHunters`].

**Model check.** The same formula applied to the three 0.3 events gives demand 0.63, contraband 0.80, wanted
0.60 per year, against measured 0.3–1.0 / 0.7–1.0 / 0.3–1.0 (pace run p, `rim_modding/docs/wiki/features/
settlement-threats.md`). The model matches the measurement, which is why it is used for the 0.4 variants.

Legend: **M** = measured (0.3 pace run p, 3 colonies × 6 years, 2026-12-12). **E** = estimate from the gating
math above. Rates are events per colony-year.

## 1. Every event the mod can start

| Event | First possible day / gates | Early (y1) | Mid (y2–3) | Late (y4+) | Cooldown / gap | Player time | Weight |
|---|---|---|---|---|---|---|---|
| Tribute demand (letter, 12 h messenger) | day 60 + wealth 150k + hostile settlement ≤30 tiles & ≤3 travel days; blocked while any problem or demand is live | ~0 **M** (first demand day 98–125) | 0.5 **M** | 0.75 **M** | 75 d cd, 20 d MTB | 1 choice, <1 min | light |
| → Battery problem (on refusal) | — (refusal only) | — | ~0.07 **E** (⅓ of problems) | ~0.07 **E** | 30 d duration | ~10 bombardments over 30 d, or a 3-day caravan assault | heavy |
| → Beacon problem | — | — | ~0.07 **E** | ~0.07 **E** | 30 d | −8 mood for 30 d (real psychic drone if imperial) | heavy |
| → Lair problem | — | — | ~0.07 **E** | ~0.07 **E** | 30 d | ~5 raids at 1.0× points over 30 d | heavy |
| → Cannibal problem | needs ≥6 free colonists + cannibal ideo faction | — | rare **E** | rare **E** | one raid, then 5-day captive clock | 1 raid at 2.5× points, no flee, kidnaps up to half the colony | heavy |
| Problems observed (any kind) | — | 0 **M** | 0 **M** | 0.2–0.3 **M** | one at a time | — | heavy |
| Contraband (hint → crates → patrol → courier → grab raid) | day 20, no wealth gate, needs a hostile owner + a lawful non-royal police faction | 0.3 **M** | 0.85 **M** | 0.8 **M** | 45 d cd, 30 d MTB; blocked while a demand is pending | 2 choice letters + 1 optional police fight + 1 optional raid at 1.2×, spread over 3–6 days | medium-heavy |
| Wanted colonist | day 30, non-hostile settlement ≤60 tiles / ≤6 travel days, 1 adult free colonist | 0.3 **E** | 0.5 **M** | 0.75 **M** | 60 d cd, 40 d MTB | 1 choice (12 h); refusal → bounty-hunt raid at 1.0× in 2–4 d | medium |
| Inquisition / crusade army | day 300 + wealth 300k; `crusadeMinFactions` 1 | 0 | 0 | 0.1–0.3 **M** (1 per 18 colony-years) | 240 d cd, 120 d MTB, one army at a time | world-map march ≥3 d, optional caravan vanguard battle, then up to 4 simultaneous raids at 3.0× + fire barrage | heaviest |
| New settlement / outpost | none (rolled once a day) | 1.3 **M** | 2–3 **M** | 2–3 **M** | cap = start count × 1.5 | world message only; grows the candidate pool for every other event | none |
| Turncoats (inside a foreign raid) | none; any hostile humanlike raid with ≥5 humanlikes, not a mod raid; 5% per raid | 0.2 **E** | 0.3–0.5 **E** | 0.4–0.6 **E** | one offer at a time | 1 choice, 6 h timeout, resolves instantly | light (player-favouring) |
| Saboteurs | day 25; fires the following 23:00–02:00 | 0.5 **E** | 1.1 **E** | 1.1 **E** | 15 d cd, 25 d MTB, 5 d variant gap | 1–3 pawns at 0.3× points, ≤3 h on map, max 2 ignitions, then flee + firefighting | medium |
| Blockade | day 40 | 0.2 **E** | 0.65 **E** | 0.65 **E** | 30 d cd, 40 d MTB, 5 d gap | camp at 0.7× points for 4 d (hard stop 6 d); **no traders/visitors** meanwhile; 1 toll choice (24 h) | medium |
| Ransom | **no min-day gate**; needs an eligible spawned prisoner, once per prisoner | 0.3–0.6 **E** | 0–0.9 **E** | 0–0.9 **E** | 20 d cd, 30 d MTB, 5 d gap | 1 choice, 12 h messenger; 35% of refusals → raid in 2–4 d | light |
| Scouts | day 10 | 1.0 **E** | 1.5 **E** | 1.5 **E** | 10 d cd, 20 d MTB, 5 d gap | letter, 2–4 pawns at 0.3× points watch 2–4 h then leave | light |
| → Scouts' owed raid | scouts observed and ≥1 escaped, 50% chance | 0.5 **E** | 0.75 **E** | 0.75 **E** | fires 1–2 d later, **not gap-gated** | full raid at 1.1× points | heavy |

## 2. Total load per stage

| Stage | 0.3 events | 0.4 variants (incl. owed raids) | New settlements | Mod total, player-facing | Of which spawn hostiles on the map |
|---|---|---|---|---|---|
| Early (y1) | 0.3 **M** | 2.5 **E** | 1.3 **M** | **~3.2 /yr** | ~2.2 |
| Mid (y2–3) | 1.9 **M** | 4.9 **E** | 2–3 **M** | **~7.1 /yr** | ~4.3 |
| Late (y4+) | 2.6 **M** | 4.9 **E** | 2–3 **M** | **~7.8 /yr** (+5–10 extra raids/shellings in any year with a problem) | ~5.1 |

Vanilla Cassandra Classic for comparison: roughly 8–10 `ThreatBig` incidents a year mid-game
[**estimate, not verified in this review** — the 1.7 storyteller comps were not read; see open questions].
On that estimate the mod adds **~50 % more threat events in year 1** (where vanilla is also at its calmest) and
**~50–60 % mid and late**, plus 4–5 choice letters a year that vanilla does not have.

Worst-case overlaps (all reachable at defaults, none prevented by code):

- **Blockade + contraband + ransom in the same 48 h.** The variant gap does not cover contraband, so a blockade
  (4 days, no traders) can land on the day the contraband courier demands half the crates, while a ransom
  messenger walks in. Three choice letters with 24 h / 12 h / 12 h timeouts, one of which (contraband) is only
  answerable while the crates are still on the map.
- **Scouts → owed raid → saboteurs.** Scouts day 0, their raid day 1–2 (not gap-gated), gap expires day 5 and a
  saboteur night fires day 5. Three combat events in six days from one system, plus whatever vanilla sends.
- **Battery problem + blockade.** 10 bombardments over 30 days while trade caravans are blocked for 4–6 of them;
  the mod's own repair economy assumes trade works.
- **Turncoat letter during a vanilla raid**, 6 h to answer, silver must be loose on the map. Intended tension,
  but it stacks on the single busiest moment the game has.
- **Inquisition + anything.** One crusade arrival is up to four simultaneous raids at 3.0× points; nothing in the
  mod suppresses demands, contraband, wanted or variants while an army is marching.

## 3. Verdict

The 0.3 core is well-tuned and measured: ~2–3 events a year from year 2, each a choice, with the inquisition as a
once-per-playthrough set piece. **0.4 roughly triples that** (+4.9 events/yr) and, more importantly, puts the new
load where the old design deliberately had none: year 1. Scouts (day 10), ransom (no gate at all) and saboteurs
(day 25) have no wealth gate, so a poor 30-day-old colony meets three mod systems before the tribute system's
first check. The variant gap is the only cross-event damper and it covers 4 of the 9 systems.

Recommended default changes, in order of effect:

| Setting | Current | Proposed | Reason |
|---|---|---|---|
| `variantGapDays` + set `lastMajorTick` on demand/contraband/wanted start too | 5, variants only | 8, all mod events | Only damper that exists; today contraband/wanted/demand can stack freely on a variant. Extending it cuts the worst overlaps without touching any MTB. Est. mid-game total 7.1 → ~5.6/yr. |
| `scoutMtbDays` | 20 | 30 | Most frequent variant (1.5/yr) and 50 % of them owe a real raid, so it is a 0.75 raids/yr generator with a light-event letter attached. → ~1.0 scouts + 0.5 raids. |
| `scoutCooldownDays` | 10 | 20 | 10 d lets two scout waves land inside one storyteller raid cycle. |
| `saboteurMtbDays` | 25 | 35 | 1.1/yr forced night response; in HSK a stockpile or battery fire is a half-day of work. → ~0.85/yr. |
| `ransomMinDays` | setting does not exist | add, default 15 | Ransom is the only event with no day gate; a day-3 colony with one prisoner gets a mod event before any other system is armed. |
| `turncoatChance` | 0.05 | 0.12 | **Raise.** At 0.05 expected 0.3–0.5/yr, so most playthroughs never see it; design intent was 0.15, it costs no player time and favours the player. |
| expose `saboteurMinDays`, `saboteurCooldownDays`, `blockadeMinDays`, `blockadeCooldownDays`, `ransomCooldownDays`, `scoutMinDays`, `scoutCooldownDays` in the settings window | saved but not shown | show | All seven are in `ExposeData` and absent from `DoSettingsWindowContents`, so a player who finds the pace wrong cannot fix the gates, only the MTBs. |

Would **not** change, and why:

- **Tribute demand (60 d / 150k / 75 d / 20 d)** and **contraband (20 d / 45 d / 30 d)** and **wanted
  (30 d / 60 d / 40 d)**: measured at 0.5–0.85/yr each, which is the documented intent; the model reproduces the
  measurement, so there is no hidden drift.
- **Inquisition (300 d / 300k / 240 d / 120 d)**: 1 per 18 colony-years measured. It is a set piece; lowering it
  would cheapen it and raising the cooldown would make it unreachable in most saves.
- **Problem internals** (`problemDays` 30, `lairIntervalDays` 6, `batteryIntervalDays` 3, `cannibalPointsFactor`
  2.5, `captiveDays` 5): the problem is the consequence the player chose by refusing, and it is already capped at
  one at a time. Load spikes here are legible and avoidable.
- **`blockadeDays` 4** and **`blockadePointsFactor` 0.7**: 0.65/yr for 4 days of no trade is a real but bounded
  cost, and the camp can be broken for a bonus trader. Rate, not duration, is what needs the gap.
- **`turncoatPriceFactor` 1.1**: above market value, but an instant recruit mid-raid replaces weeks of prison
  work, so the premium is right. (Design said 0.6; the shipped value is the better one.)
- **`newSettlementDays` 30 / `settlementCapFactor` 1.5**: world message only, no player time, and it is what
  keeps the candidate pool alive late. It does raise every other event's hit rate indirectly — worth watching,
  not changing.

Also note, not a pacing number: shipped defaults differ from `design-0.4.md` in eight places
(`turncoatChance` .15→.05, `turncoatPriceFactor` .6→1.1, `saboteurMinDays` 15→25, `saboteurPointsFactor`
.35→.3, saboteur count 2–5→1–3, `blockadeDays` 5→4, `blockadePointsFactor` 1.0→0.7, `scoutRaidFactor`
1.5→1.1, blockade toll = tribute×0.5 → wealth×1 % clamped 300–3000). The doc should be updated to the shipped
numbers or the difference recorded, otherwise the next review will re-derive it.

## 4. Open questions

1. **Vanilla baseline is an estimate.** The "+50–60 %" claim rests on ~8–10 `ThreatBig`/yr for Cassandra in
   1.7/HSK, which was not measured here. A pace run that also counts vanilla incidents would settle whether the
   mod is +50 % or +100 %.
2. **No pace run exists for the 0.4 variants.** Every variant number above is model output, validated only
   against the three 0.3 events. A `RunP`-style pass over `Variants.Tick` would cost minutes and replace six
   estimates with measurements — including the gap-open fraction (0.65) that drives all four.
3. **Ransom frequency is unknowable from the code**: it is entirely a function of how many prisoners the player
   keeps, and `ransomedIds` makes it once per prisoner. Could be 0/yr or 0.9/yr in the same save.
4. **Does a blockade camp shoot a tribute or ransom messenger walking in?** Envoys are protected from the player
   by the `HostileTo` patches, not from a third hostile faction camped on the map. If they do, two mod events
   cancel each other and the player gets an unexplained refusal.
5. **Turncoat rate depends on the modlist** (Raid Extension, Factional War raids all qualify), so 0.12 may land
   differently on a heavy HSK list than on vanilla+ST.
6. **The MTB sliders are misleading.** Because `GapOk` rejects rather than defers, `scoutMtbDays = 20` yields
   ~1.5 events/yr, not 3. Either defer the roll to the end of the gap, or say so in the setting's tooltip.

## 5. Measured after the changes (pace run p, 2026-12-13)

Shipped defaults: `variantGapDays` 8 for all mod events, `scoutMtbDays` 30, `scoutCooldownDays` 20,
`saboteurMtbDays` 35, `ransomMinDays` 15, `turncoatChance` 0.12. Pace run p, 3 colonies × 6 years, same wealth
curve as 0.3 (source: `rim_modding/tools/ModTests/Source/Suites/ThreatsSuite.cs` `RunP`,
`S:\AgentWork\temp\rimmodding-tests\threats\summary.txt`). Events per colony-year, mean of 3 replicas; 25920
checks, 109 events, 0 errors.

| Event | First day seen | Early (y1) | Mid (y2–3) | Late (y4–6) |
|---|---|---|---|---|
| Tribute demand | 113–120 | 0 | 0.5 | 0.67 |
| Problem (after a refusal) | 113–120 | 0 | 0.5 | 0.2 |
| Contraband | 44–64 | 0.3 | 0.5 | 0.43 |
| Wanted colonist | 38–73 | 0.3 | 0.5 | 0.2 |
| Inquisition | 357–358 | 0 | 0 | 0.23 |
| Saboteurs | 31–86 | 0.7 | 0.85 | 1.1 |
| Blockade | 58–134 | 0.3 | 0.5 | 0.47 |
| Ransom | 54–187 | 0.3 | 0.35 | 0.77 |
| Scouts | 44–71 | 0.7 | 0.8 | 0.8 |
| **All player-facing** | — | **2.6** | **4.7** | **4.9** |
| New settlements (world message) | 10–44 | 2.0 | 1.3 | 1.8 |

Not in the run (they need real raids): turncoats (inside foreign raids, 12 % per eligible raid) and the scouts'
owed raid (≤ 0.4/yr: scouts × observed-and-escaped × 50 %).

Reading: one mod event every ~12–14 days from year 2, never two variants within 8 days, no tribute before day
~110 and no inquisition before the last year of the run. The estimate in section 3 (~5.6/yr mid) is close; the
measurement is a bit lower. Saboteurs are the most frequent variant late (1.1/yr, 1.7 in one year); watch it in
player feedback before changing. Three replicas are a small sample.

## 6. 0.4.1: event director (pace run p, 2026-12-13)

Owner feedback on section 5: one event every 12–14 days is too much on top of everything else the player gets
(storyteller, other mods). Also, section 5's "gap for all mod events" was only partly true: demands, contraband and
wanted cases started the gap but did not wait for it.

Change (source: `Source/ThreatsComponent.cs` `TryEvent`, `Source/Variants.cs` `AddPicks`): one director for every
player-facing event. After the gap (`variantGapDays` 20) one roll with mean `eventMtbDays` 5; then a kind is
picked among those allowed now (earliest day, cooldown, nothing of that kind running), weighted 1/its mean days;
if it cannot start, the next is tried. A first try with one shared gap and independent rolls cut the pace but
crowded out contraband and wanted cases (0–0.1/yr), because the open window is short and kinds that often fail
to start lost their retries; the director fixed that. Scouts and ransom moved to day 30: alone in the early game,
each took the first event of most colonies.

Pace run p, 8 colonies × 6 years, 172 events, 0 errors (`S:\AgentWork\temp\st\pace-041.txt`):

| Event | Early (y1) | Mid (y2–3) | Late (y4–6) |
|---|---|---|---|
| Tribute demand | 0 | 0.35 | 0.47 |
| Problem (after a refusal) | 0 | 0.1 | 0.2 |
| Contraband | 0.1 | 0.1 | 0.17 |
| Wanted colonist | 0 | 0.15 | 0 |
| Inquisition | 0 | 0 | 0.07 |
| Saboteurs | 0.9 | 0.5 | 0.53 |
| Blockade | 0.2 | 0.35 | 0.4 |
| Ransom | 0.1 | 0.3 | 0.33 |
| Scouts | 0.5 | 0.4 | 0.43 |
| **All player-facing (no problems)** | **1.8** | **2.15** | **2.4** |

Reading: about one mod event every 25–30 days, never two within 20 days; first event on day 23–120. Per-kind
numbers are noisy: across three runs that day, wanted cases ranged 0–0.6/yr. Contraband stays low in the
simulation because many generated worlds have no lawful faction to send the patrol (debug log
`contraband: no lawful faction`), so it fails to start and the director picks another kind.
