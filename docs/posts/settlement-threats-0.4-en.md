# Settlement Threats (HSK) 0.4.0 – 0.4.2

**New**
- Five raid variants: turncoats (join or leave for silver), night saboteurs, a 4-day blockade (no traders), prisoner ransom, scouts (a raid may follow if they get home).
- Contraband reworked: sealed crates, no warning. Hand them to the police, give the owners half, or fight everyone and keep it all.
- Envoys open your doors and never dig through walls.

**Pacing**
- One event director for all mod events, one at a time: at least 20 days apart. About one every 25–30 days (was 12–14).
- Peaceful: no mod threats, only the ransom offer. Phoebe: 1.5× rarer (about every 41 days). The mod waits 3 days after a storyteller raid.
- Every value is a slider in the settings.

**Fixed**
- Contraband and wanted cases no longer get crowded out by other events.
- Mod raids no longer come on Peaceful or right after a storyteller raid.
- Skipped shelling is now logged.

**Tested:** regression, save/load and 10-day live runs, plus a 6-year pace simulation with Cassandra and Phoebe. All pass, 0 mod errors.

https://github.com/mmortall/settlement-threats-hsk/releases/tag/v0.4.2-hsk
