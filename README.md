# Settlement Threats (HSK)

**RimWorld 1.7 (Hardcore-SK)** mod that turns nearby faction settlements into active mid- and late-game threats with a reason behind them: tribute demands, a late-game Inquisition, contraband, wanted colonists and raid motives. Factions also expand by founding new settlements over time.

- **Harmony-only**, no core XML overwrites — safe to add to or remove from an existing save.
- Works standalone or alongside enemy settlement generation overhauls (such as Realistic Bases / RealisticBasesHSK).
- Every threshold, interval, and multiplier is configurable in **Mod Settings → Settlement Threats**.

---

## Features

### 1. Tribute Demands & Messengers
- Triggered only in mid-game and rarely (defaults: **day 60+**, colony wealth **150,000+**, **75-day** cooldown, **20-day** MTB; at most one active demand or problem at a time).
- Picks a hostile humanlike settlement within **30 world tiles** and **≤ 3 days** of real caravan travel (`CaravanArrivalTimeEstimator`).
- A non-hostile messenger arrives and waits near the colony for half a day with a choice letter:
  - **Pay tribute** (2% of colony wealth, clamped to 500–10,000 silver from unfogged silver on the map),
  - **Refuse**, or **Wait** (no answer, harming, or killing the messenger counts as refusal).
- **Cannibal factions** (Ideology Cannibal meme or cannibalism-preferred/required precept) demand a colonist, slave, or prisoner instead of silver when your colony has at least **6 free colonists**; smaller colonies get a standard threat instead.

### 2. Problem Settlements
Refusing a demand turns the settlement into an active problem for **30 days** (or until neutralized / paid off later at **1.5×** tribute):
- **Siege Battery:** one or two shells near a random colony building every ~3 days (blast size scales with faction tech level). Under overhead mountain a shell does not explode: it starts an earthquake (magnitude 1–4, 5–20 in-game minutes) that damages roofed buildings, may start small wiring fires and hurt people. Places an unclaimable 2×2 Siege Battery (900 HP) near the settlement center — destroying it ends the threat.
- **Psychic Beacon:** permanent map condition and −8 mood penalty on your colony. Places an unclaimable 2×2 Hostile Psychic Beacon (600 HP) near the settlement center — destroying it ends the threat.
- **Raider Lair:** launches a raid from that faction every ~6 days.
- **Cannibal Raid:** a single high-intensity raid (**2.5×** points) with custom AI (`LordJob_CannibalRaid`) that never flees; raiders carry downed colonists off the map (capped at half the present colonists) and hold captives at their settlement for **5 days** before eating them. Reaching the settlement before then lets you rescue them.

### 3. World Map Feedback & Rewards
- Pulsing red problem badge on the world map at all zoom levels (toggleable in settings), plus inspect-pane status, remaining days, and a late-pay button.
- **3× loot stockpile** on problem settlement maps and **2–3 wounded captives** from another faction near the center (rescue for goodwill or capture).
- Destroying a Siege Battery or Psychic Beacon drops a tech-scaled trophy nearby (gold/silver, components, spacer components, or an AI persona core at Ultra+).

### 4. The Inquisition (Late Game)
- Very rare late-game event (defaults: **day 300+**, wealth **300,000+**, **240-day** cooldown, **120-day** MTB).
- The reason comes from your colony: a psycaster is a **witch** (Royalty), a sanguophage a **blood witch** and a mechanitor a **machine heretic** (Biotech); otherwise your ideoligion is a **heresy** (Ideology).
- A herald's letter names the accused and the price: hand them over to be burned, pay penance in silver, or defy.
- The army (the leader plus up to 3 allied hostile factions) marches across the world map. Catch it on the road with a caravan to fight its vanguard and weaken it; it turns back if it loses enough.
- On arrival it opens with an incendiary barrage, and part of the leader's raiders carry molotovs or incendiary launchers (Combat Extended: loaded, with spare magazines). If the colony moves away, the army re-routes or follows by drop pods.

### 5. Contraband
- Smugglers hide sealed crates of stolen cargo (organs, cybernetics, drugs or weapons) at your colony. It is an event, not a quest: only a hint letter, no warning (defaults: **day 20+**, **45-day** cooldown, **30-day** MTB; an optional ask mode brings the old offer back).
- A lawful faction sends a police patrol to seize the crates. Let them, and they take all of it for a little goodwill.
- Fight the patrol, and the police turn hostile; the owners' courier then asks for half the cargo. Hand it over and keep the rest.
- Refuse the courier, and the owners raid to grab the crates and leave. Beat them too, and you keep everything.

### 6. Wanted Colonist
- A non-hostile faction nearby wants one of your people: a deserter from their ranks, a colonist with a criminal past, or a grudge (defaults: **day 30+**, **60-day** cooldown, **40-day** MTB).
- Hand them over (they can be rescued later), pay the bounty, or refuse: goodwill drops and bounty hunters come to carry them off.

### 7. Raid Motives
- Every raid letter, including other mods' raids, gets one line on why the raiders came: 100 motives picked by tech level, wealth, colony size and more. Can be turned off.

### 8. Imperial Variants (Royalty)
- Factions with imperial titles threaten in their own way: orbital salvos instead of a siege battery, a real psychic droner, raids and heralds by drop pod.

### 9. Faction Expansion
- Factions periodically found new settlements **3–10 tiles** from an existing base and at least **8 tiles** from the player (default MTB **30 days**, capped at **1.5×** starting settlement count).
- A new settlement starts as an **outpost**: **40%** of the defenders and loot, no demands or problems from it, no new settlements from it. After **60 days** it grows into a full settlement (both values in the settings; 0 days turns outposts off).


### 10. Raid Variants
Small events around raids. All mod events (tribute demands, contraband, wanted cases, variants) come one at a time: at least **20 days** apart, then one in about 5 days, the kind picked at random. About one mod event every 25–30 days. The mod follows the storyteller: on Peaceful only the ransom offer comes (no mod raids, no inquisition); with Phoebe the gap and the mean are 1.5× longer; after a storyteller raid or other big threat the mod waits 3 days. Every gate is in the settings.
- **Turncoats** (12% of raids): a few raiders offer to join for silver, or to leave for half the price.
- **Saboteurs** (day 25+, ~35-day MTB): a small group slips in at night to set fire to power and stockpiles, then runs.
- **Blockade** (day 40+, ~40-day MTB): raiders camp near the colony for up to 4 days; no trader or visitor gets through. Pay the toll, or break the camp (half of them down) and a trader comes soon after.
- **Prisoner ransom** (day 15+): a prisoner's faction sends a messenger with silver. Accept and the prisoner walks home; refuse and they may come by force.
- **Scouts** (day 10+, ~30-day MTB, 20-day cooldown): a few scouts watch the colony and leave. If they get home, a raid may follow.
---

## Showcase

| Tribute Messenger at Colony Gates | Siege Battery Bombardment on Colony |
| :---: | :---: |
| ![Tribute messenger at colony gates](docs/showcase/st_01_messenger.jpg) | ![Siege battery bombardment on colony](docs/showcase/st_02_battery_bombardment.jpg) |

| Problem Settlement: 2×2 Siege Battery & Captives | Cannibal Raid Storming the Perimeter |
| :---: | :---: |
| ![Problem settlement siege battery and captives](docs/showcase/st_03_problem_battery_captives.jpg) | ![Cannibal raid storming perimeter](docs/showcase/st_04_cannibal_raid_combat.jpg) |

| Multi-Faction Inquisition Joint Assault |
| :---: |
| ![Multi-faction inquisition joint assault](docs/showcase/st_05_crusade_arrival_combat.jpg) |

---

## Requirements & Installation

- **RimWorld:** 1.7 (tested with Hardcore-SK 1.7 Alpha)
- **Optional:** Royalty, Ideology, Biotech, Combat Extended.
- **Dependencies:** [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077) (load before `Settlement Threats (HSK)`)

### Install
1. Place the `SettlementThreats` folder into your RimWorld `Mods/` directory (so `Mods/SettlementThreats/About/About.xml` exists) and ensure `1.7/Assemblies/SettlementThreats.dll` is present.
2. Enable **Settlement Threats (HSK)** in Mod Manager after **Harmony**.

---

## Dev Mode Debug Actions

In Dev Mode under **Settlement Threats**:
- Trigger a tribute demand of each type (Battery, Beacon, Lair, Cannibals)
- Act all active problems immediately / End all problems
- Found a new faction settlement
- Start an inquisition / Make the active inquisition arrive now
- Contraband: offer / next stage now
- Wanted: ask / next stage now
- Variants: turncoats in a raid on the map, saboteurs, blockade, ransom, scouts

---

## Building from Source

Requires .NET 10 SDK (`net10.0` target in [SettlementThreats.csproj](Source/SettlementThreats.csproj)); RimWorld (`Krafs.Rimworld.Ref`) and Harmony (`Lib.Harmony`) references are restored via NuGet:

```powershell
dotnet build Source/SettlementThreats.csproj -c Release
```

Output is written to `1.7/Assemblies/SettlementThreats.dll`.

Automated GitHub Actions builds (`.github/workflows/release-mod.yml`):
- **`main`** — publishes rolling `dev-latest` pre-release (`SettlementThreats-HSK-dev.zip`).
- **`release`** — auto-bumps the patch `<modVersion>` if the current tag already exists and publishes `v<modVersion>` (`SettlementThreats-HSK-<modVersion>.zip`).
