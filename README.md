# Settlement Threats (HSK)

**RimWorld 1.7 (Hardcore-SK)** mod that turns nearby hostile settlements into active mid- and late-game threats, adds rare multi-faction crusades, and lets factions expand by founding new settlements over time.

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
- **Siege Battery:** off-map bombardment on a random colony building every ~3 days (scales with faction tech level). Places an unclaimable 2×2 Siege Battery (900 HP) near the settlement center — destroying it ends the threat.
- **Psychic Beacon:** permanent map condition and −8 mood penalty on your colony. Places an unclaimable 2×2 Hostile Psychic Beacon (600 HP) near the settlement center — destroying it ends the threat.
- **Raider Lair:** launches a raid from that faction every ~6 days.
- **Cannibal Raid:** a single high-intensity raid (**2.5×** points) with custom AI (`LordJob_CannibalRaid`) that never flees; raiders carry downed colonists off the map (capped at half the present colonists) and hold captives at their settlement for **5 days** before eating them. Reaching the settlement before then lets you rescue them.

### 3. World Map Feedback & Rewards
- Pulsing red problem badge on the world map at all zoom levels (toggleable in settings), plus inspect-pane status, remaining days, and a late-pay button.
- **3× loot stockpile** on problem settlement maps and **2–3 wounded captives** from another faction near the center (rescue for goodwill or capture).
- Destroying a Siege Battery or Psychic Beacon drops a tech-scaled trophy nearby (gold/silver, components, spacer components, or an AI persona core at Ultra+).

### 4. Crusades (Late Game)
- Very rare late-game event (defaults: **day 300+**, wealth **300,000+**, **240-day** cooldown, **120-day** MTB).
- A hostile faction (preferring clashing Ideology memes when Ideology is active) marches a visible world-map army from its nearest settlement at half caravan speed (minimum 3 days), optionally joined by up to 3 allied hostile factions (`crusadeMinFactions`, default 1).
- Making peace with or defeating members removes them; defeating the leader breaks up the crusade. On arrival, all remaining members assault together (**3×** shared raid points).

### 5. Faction Expansion
- Factions periodically found new settlements **3–10 tiles** from an existing base and at least **8 tiles** from the player (default MTB **30 days**, capped at **1.5×** starting settlement count).

---

## Showcase

| Tribute Messenger at Colony Gates | Siege Battery Bombardment on Colony |
| :---: | :---: |
| ![Tribute messenger at colony gates](docs/showcase/st_01_messenger.jpg) | ![Siege battery bombardment on colony](docs/showcase/st_02_battery_bombardment.jpg) |

| Problem Settlement: 2×2 Siege Battery & Captives | Cannibal Raid Storming the Perimeter |
| :---: | :---: |
| ![Problem settlement siege battery and captives](docs/showcase/st_03_problem_battery_captives.jpg) | ![Cannibal raid storming perimeter](docs/showcase/st_04_cannibal_raid_combat.jpg) |

| Multi-Faction Crusade Joint Assault |
| :---: |
| ![Multi-faction crusade joint assault](docs/showcase/st_05_crusade_arrival_combat.jpg) |

---

## Requirements & Installation

- **RimWorld:** 1.7 (tested with Hardcore-SK 1.7 Alpha)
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
- Start a crusade / Make active crusade arrive immediately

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
