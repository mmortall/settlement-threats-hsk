# Changelog / Список изменений

## 0.4.4-hsk — English

Changes since 0.4.3-hsk (2026-12-31). A shell that hits a mountain starts a real earthquake.

### Changed
- A shell landing on overhead mountain starts an earthquake of magnitude 1–4 that lasts 5–20 in-game minutes. While it lasts, buildings under a roof across the whole base take damage and weak ones may break, wiring may catch fire in one or two places, and people under a roof may get scratches and bruises. A letter reports the magnitude at the end.
- A second shell during an earthquake prolongs it (20 minutes at most) and keeps the higher magnitude; it does not start another one.

## 0.4.4-hsk — Русский

Изменения с 0.4.3-hsk (31 декабря 2026). Снаряд, попавший в гору, вызывает настоящее землетрясение.

### Изменено
- Снаряд, упавший на толщу горы, вызывает землетрясение силой 1–4 балла на 5–20 игровых минут. Пока оно идёт, постройки под крышей по всей базе получают урон, слабые могут сломаться, проводка может загореться в одном-двух местах, люди под крышей могут получить царапины и ушибы. В конце приходит письмо с силой толчков.
- Второй снаряд во время землетрясения продлевает его (не дольше 20 минут) и оставляет большую силу, а не запускает ещё одно.

## 0.4.3-hsk — English

Changes since 0.4.2-hsk (2026-12-31). Shelling no longer levels a base.

### Changed
- A shelling is now one or two shells instead of 4–12 (the imperial orbital salvo too).
- Each shell does a third of the former damage: with Combat Extended 182 instead of 546.
- Under overhead mountain a shell no longer explodes inside. It acts like an earthquake: the ground shakes, dust and rubble fall, a few buildings nearby crack (8–16 hit points, never destroyed), people stagger and may get a light bruise. An explosion outside does not reach the rooms under the mountain next to it.
- A shelling already in progress in an older save follows the new rules and ends after its first shell.

## 0.4.3-hsk — Русский

Изменения с 0.4.2-hsk (31 декабря 2026). Обстрел больше не разносит базу.

### Изменено
- За один обстрел прилетает один-два снаряда вместо 4–12 (орбитальный залп Империи тоже).
- Урон каждого снаряда втрое меньше: с Combat Extended 182 вместо 546.
- Под толщей горы снаряд больше не взрывается внутри. Он действует как землетрясение: трясёт, сыплются пыль и щебень, несколько построек рядом трескаются (8–16 прочности, никогда не разрушаются), люди шатаются и могут получить лёгкий ушиб. Взрыв снаружи не задевает соседние помещения под горой.
- Обстрел, уже идущий в старом сохранении, подчиняется новым правилам и кончается после первого снаряда.

## 0.4.2-hsk — English

Changes since 0.4.1-hsk (2026-12-13). The mod now follows the storyteller and the difficulty.

### Changed
- Peaceful difficulty (no big threats): the mod starts no threats of its own: no tribute demands, contraband, wanted cases, saboteurs, blockades, scouts or inquisition. Only the peaceful prisoner ransom offer can still come. Events already running end as before.
- Phoebe: the gap between mod events and the director's mean are 1.5× longer (about one event every 37 days). A new slider sets the factor. Cassandra, Randy and modded storytellers keep the base pace.
- After a storyteller raid or other big threat the mod waits at least 3 days before its own event (new slider, 0–15 days), so a mod event no longer lands on the same day as the storyteller's raid.

### Fixed
- Before, the mod ignored the storyteller: on Peaceful it still sent raids, and its events could come right after a storyteller raid.

## 0.4.2-hsk — Русский

Изменения с 0.4.1-hsk (13 декабря 2026). Мод теперь учитывает рассказчика и сложность.

### Изменено
- Мирная сложность (без крупных угроз): мод не запускает свои угрозы — ни дани, ни контрабанды, ни розыска, ни диверсантов, ни блокады, ни разведчиков, ни инквизиции. Может прийти только мирное предложение выкупа пленника. Уже идущие события заканчиваются как раньше.
- Фиби: пауза между событиями мода и средний срок режиссёра в 1.5 раза длиннее (примерно одно событие раз в 37 дней). Коэффициент задаётся новым ползунком. Кассандра, Рэнди и рассказчики из модов — базовый темп.
- После рейда или другой крупной угрозы рассказчика мод ждёт не меньше 3 дней до своего события (новый ползунок, 0–15 дней), чтобы событие мода не приходило в один день с рейдом рассказчика.

### Исправлено
- Раньше мод не учитывал рассказчика: на мирной сложности он всё равно присылал рейды, а его события могли прийти сразу после рейда рассказчика.

## 0.4.1-hsk — English

Changes since 0.4.0-hsk (2026-12-13). Mod events come about half as often.

### Changed
- Event director: tribute demands, contraband, wanted cases and the raid variants now come one at a time. After an event the mod waits at least 20 days (was 8, and only for variants), then one event comes in about 5 days; the kind is picked at random among those allowed, a kind with a shorter mean comes more often.
- Pace: about one mod event every 25–30 days (was 12–14): about 1.8 a year early, 2.2–2.4 later (was 2.6 / 4.7 / 4.9).
- Rarer variants: saboteurs mean 60 days (was 35), blockade 70 (40), ransom 60 (30), scouts 50 (30); contraband 40 (30), wanted 50 (40). Scouts and ransom not before day 30 (was 10 and 15).
- New slider for the director's mean days. Saved settings from older versions get the new pacing values once.

### Fixed
- Contraband and wanted cases were crowded out by other events once they shared one gap; the director gives every kind its share.
- The debug log says when a shelling or a fire barrage is skipped because the colony has no building.

## 0.4.1-hsk — Русский

Изменения с 0.4.0-hsk (13 декабря 2026). События мода приходят примерно вдвое реже.

### Изменено
- Режиссёр событий: требования дани, контрабанда, розыск и варианты рейдов идут по одному. После события мод ждёт не меньше 20 дней (было 8 и только для вариантов), затем событие приходит в среднем через 5 дней; вид выбирается случайно среди доступных, вид с меньшим средним — чаще.
- Темп: примерно одно событие мода раз в 25–30 дней (было 12–14): около 1.8 в год в начале, 2.2–2.4 позже (было 2.6 / 4.7 / 4.9).
- Варианты реже: диверсанты в среднем 60 дней (было 35), блокада 70 (40), выкуп 60 (30), разведчики 50 (30); контрабанда 40 (30), розыск 50 (40). Разведчики и выкуп не раньше 30-го дня (было 10 и 15).
- Новый ползунок среднего срока режиссёра. Старые сохранённые настройки один раз получают новые значения темпа.

### Исправлено
- Контрабанду и розыск вытесняли другие события при общей паузе; режиссёр даёт каждому виду его долю.
- Отладочный лог пишет, когда обстрел или огненный вал пропущены, потому что у колонии нет построек.

## 0.4.0-hsk — English

Changes since 0.3.0-hsk (2026-12-13).

### New
- Raid variants, at most one every 8 days and never right after a demand, contraband or wanted case (all gates in the settings):
  - Turncoats: a few raiders offer to join for silver, or to leave for half the price.
  - Saboteurs: a small night group sets fire to power and stockpiles (smashes steel generators until they break), then runs.
  - Blockade: raiders camp near the colony for up to 4 days; no traders or visitors. Pay the toll or break the camp.
  - Prisoner ransom: a prisoner's faction sends a messenger with silver for them.
  - Scouts: a few scouts watch the colony; if they get home, a raid may follow.
- Contraband reworked into an event: sealed crates and a hint, no warning. Let the police take it, fight the police and give the owners half, or fight both and keep everything.
- Envoys (messengers, released prisoners, paid turncoats) open your doors and never dig through your walls.
- Settings window scrolls; earliest day and cooldown sliders for every variant.

### Balance
- Balance check of every event by game stage: docs/balance-0.4.md.

### Tests
- New regression tests for all variants and the contraband flow; save/load, pace and live runs.

## 0.4.0-hsk — Русский

Изменения с 0.3.0-hsk (13 декабря 2026).

### Новое
- Варианты рейдов: не чаще одного раза в 8 дней и не сразу после требования, контрабанды или розыска (все пороги в настройках):
  - Перебежчики: несколько рейдеров предлагают перейти к вам за серебро или уйти за полцены.
  - Диверсанты: малая группа ночью поджигает энергосеть и склады (стальные генераторы ломает) и убегает.
  - Блокада: рейдеры встают лагерем у колонии до 4 дней; торговцы и гости не приходят. Заплатите пошлину или разбейте лагерь.
  - Выкуп пленника: фракция пленника присылает гонца с серебром.
  - Разведчики: несколько разведчиков осматривают колонию; если они вернутся домой, может прийти рейд.
- Контрабанда переделана в событие: запечатанные ящики и подсказка, без предупреждения. Отдайте груз полиции, отбейтесь от полиции и отдайте владельцам половину, или отбейтесь от всех и оставьте всё.
- Посланники (гонцы, отпущенные пленники, оплаченные перебежчики) открывают ваши двери и не роют стены.
- Окно настроек прокручивается; у каждого варианта есть ползунки «не раньше дня» и «перерыв».

### Баланс
- Проверка баланса всех событий по стадиям игры: docs/balance-0.4.md.

### Тесты
- Новые регрессионные тесты всех вариантов и контрабанды; прогоны сохранения/загрузки, темпа и живой игры.

## 0.3.0-hsk — English

Changes since 0.1.0-hsk (2026-12-10 – 2026-12-13). / Изменения с 0.1.0-hsk (10–13 декабря 2026).

### New
- Outposts: a new faction settlement starts as an outpost (40% defenders and loot, no demands, no new settlements from it) and grows into a full base in 60 days. Both values are in the settings.
- Wanted colonist: a faction asks for one of your people. Hand them over, pay the bounty, or refuse and face bounty hunters.
- Contraband: a smuggler hides cargo at your colony; the owners come to buy it back or raid to take it.
- The inquisition (renamed from crusade): reasons come from your colony (witch, blood witch, machine heretic, heresy), the army marches on the world map, and you can fight its vanguard with a caravan.
- Raid motives: every raid letter gets one line on why the raiders came (100 motives).
- Royalty imperial variants: orbital salvos, a real psychic droner, drop-pod raids and heralds.
- Combat Extended: fire launchers get spare magazines.
- Eight languages: Russian, Chinese, Korean, Portuguese, Brazilian Portuguese, Spanish, Ukrainian and English.
- Settings in three columns; new dev-mode debug actions.

### Fixed
- Odyssey orbital settlements now get Settlement Threats too (problems, outpost info, map hooks).
- The inquisition leader is picked only from settlements with an overland route to the colony.
- Six translations use the official RimWorld terms.

### Tests
- Regression suite, save/load run, pace run and a new 10-day live run: all pass, 0 mod errors.

## 0.3.0-hsk — Русский

### Новое
- Аванпосты: новое поселение фракции сначала аванпост (40% защитников и добычи, без требований, без новых поселений от него) и через 60 дней становится полной базой. Оба значения в настройках.
- Разыскиваемый колонист: фракция просит выдать одного из ваших людей. Выдать, заплатить выкуп или отказать и встретить охотников за головами.
- Контрабанда: контрабандист прячет груз в колонии; владельцы приходят выкупить его или устраивают налёт.
- Инквизиция (раньше «крестовый поход»): причина берётся из вашей колонии (ведьма, кровавая ведьма, еретик-механитор, ересь), армия идёт по карте мира, её авангард можно встретить караваном.
- Мотивы рейдов: в каждом письме о рейде одна строка о причине нападения (100 мотивов).
- Имперские варианты (Royalty): орбитальные залпы, настоящий психический излучатель, налёты на капсулах и герольды.
- Combat Extended: огнемётным пусковым установкам добавлены запасные магазины.
- Восемь языков: русский, китайский, корейский, португальский, бразильский португальский, испанский, украинский и английский.
- Настройки в три колонки; новые отладочные действия.

### Исправлено
- Орбитальные поселения Odyssey теперь тоже получают Settlement Threats (проблемы, данные об аванпосте, хуки карты).
- Лидер инквизиции выбирается только из поселений, до которых есть путь по суше.
- Шесть переводов приведены к официальным терминам RimWorld.

### Тесты
- Регрессионный набор, прогон с сохранением/загрузкой, прогон темпа и новый живой прогон на 10 дней: всё проходит, ошибок мода 0.
