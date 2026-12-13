# Changelog / Список изменений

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
