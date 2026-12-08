# Settlement Threats (HSK)

Hostile settlements near the colony demand tribute and become a problem when refused; factions found new settlements over time. For Hardcore SK on RimWorld 1.7. Own code, Harmony patches only. Works alone; with Fortified Settlements a problem settlement keeps its bunkers and guards.

How it works (numbers are defaults, all in mod settings):

- **When:** not before day 60 since settling, colony wealth at least 150 000, at least 75 days since the last demand, then on average one demand per 20 days. Only one demand or problem at a time.
- **Who:** a settlement of a hostile humanlike faction within 30 world tiles and at most 3 days of caravan travel on the real path (`CaravanArrivalTimeEstimator`).
- **Messenger:** a pawn of that faction walks in, stands near the colony for half a day and is not hostile while waiting. A choice letter offers: pay the tribute (colony wealth x 2%, 500–10 000 silver, taken from unfogged silver on the map), refuse, or wait. No answer, a dead messenger or harming the messenger counts as a refusal.
- **Cannibals:** a faction whose ideology has the Cannibal meme or a cannibalism-preferred/required precept demands a colonist, a slave or a prisoner instead of silver. The pawn leaves with the messenger (kidnapped).
- **Problem settlement**, for 30 days or until the settlement is destroyed:
  - battery: an off-map bombardment on a random colony building every ~3 days; stronger at higher tech levels;
  - beacon: a permanent map condition and a −8 mood thought on the colony;
  - lair: a raid of this faction every ~6 days;
  - cannibals: one hard raid (points x 2.5) with its own AI (`LordJob_CannibalRaid`): it never gives up or flees; any free raider near a downed colonist carries them off the map while the rest keep fighting.
- **Captives:** anyone the cannibals take (raid or hand-over) is held at their problem settlement (else their nearest one) and eaten after 5 days (setting): a death letter and the pawn dies. If that settlement's map is generated before then (a caravan arrives), the captives are there, free, near the center.
- **Problem building:** a battery or beacon problem places a 2x2 building of the settlement's faction (siege battery 900 HP, hostile psychic beacon 600 HP) near the center of the settlement map, when the map is generated or at once if it already exists. Killing it ends the problem; it cannot be claimed or deconstructed. Leaving the map does not end the problem.
- **On the world map:** a pulsing red badge with the problem's icon (battery, beacon, or an attack icon for lair and cannibals) sits on the settlement's icon at every zoom level (setting "Problem badge on the world map"). The settlement's inspect pane shows the problem and the days left. A button pays later (1.5x the tribute) and ends the problem.
- **Reward:** a problem settlement's map gets 3x the loot stockpile (`lootMarketValue` of `SymbolResolver_Settlement`).
- **New settlements:** once per day, with mean 30 days, a faction founds a settlement 3–10 tiles from one of its own and at least 8 tiles from the player, up to its starting count x 1.5.

Debug actions (dev mode, category "Settlement Threats"): a demand of each kind, act problems now, end all problems, found a settlement.

Not done yet: prisoners or trophies as rewards for destroying a problem settlement.

Build: `dotnet build Source -c Release` writes `1.7/Assemblies/SettlementThreats.dll` (references the game's `Assembly-CSharp.dll`/`UnityStubs.dll` and HSK's `0Harmony.dll`). Test: `tools/run_mod_tests.ps1 -Suite threats` (see `docs/wiki/features/settlement-threats.md`).
