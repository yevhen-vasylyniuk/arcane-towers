# Arcane Towers

Навчальний проєкт Unity 6 (6000.6.7f1, URP): однокористувацька тактична гра в реальному часі проти комп'ютера.

## Як запустити
1. Відкрий проєкт у Unity Hub, стартова сцена `Assets/Scenes/Loading.unity` (або головне меню `Assets/Scenes/MainMenu.unity` — меню **Arcane Towers → Open Main Menu Scene**). При запуску білду гра відкривається з екрана завантаження (`Loading`), далі переходить у лобі (`MainMenu`).
2. Натисни Play. Гра портретна (9:16) і сама вписується у вікно Game; перший клік у вікні Game лише дає йому фокус.
3. У лобі внизу дві вкладки: **«БІЙ»** (кнопка старту матчу й поточна складність; на першому запуску стартує 6-кроковий навчальний бій) та **«КАРТИ»** (повноекранний редактор колоди 6 із 10 з автозбереженням; Кістяки відкриваються після 1 перемоги, Сторожова вежа — після 2, Крижаний шторм — після 3, Катапульта — після 4). Зверху ліворуч — клікабельна плашка профілю (відкриває вікно **Профілю** з редагуванням нікнейму олівцем і блоком **ARCANE STATS**), праворуч — кнопка шестерні.
4. Керування в бою: клік по карті, потім клік по арені (або перетягни карту на арену); війська й будівлі ставляться на сітку 0.5 (під час перетягування вона видна, для будівлі показується квадрат основи 2x2); клавіші `1`–`4` — вибір карти, `Esc` — скасувати, `R` — рестарт після матчу. Після матчу екран результату показує 0–3 зірки та повідомлення про щойно відкриті карти.
5. Вікно **Налаштування** (шестерня справа вгорі в лобі): складність (Легко / Нормально / Важко), гучність («Музика» та «Ефекти», `SoundSettings`), правила (**«ЯК ГРАТИ»**), повторний запуск навчання (**«НАВЧАННЯ»**) і **«ВИХІД З ГРИ»**. У матчі шестерня справа вгорі відкриває повзунки гучності без паузи.

### Без Unity (macOS)
Готова гра — `Builds/macOS/Arcane Towers.app`, запускається подвійним кліком (Apple Silicon). Перезібрати: меню **Arcane Towers → Build macOS App**.
На іншому Mac після копіювання macOS може заблокувати перший запуск: клік правою кнопкою по застосунку → «Відкрити».

## Структура
| Папка | Що там |
|---|---|
| `Assets/Scripts/Core` | `GameManager` (стан матчу, час, зірки 0–3, перемога), `EnergySystem`, `PlayerSide`, `ArenaLayout`, `PlayerProfile` (нікнейм у `PlayerPrefs`), `PlayerStats` (постійна статистика боїв), `CardUnlocks` (відкриття карт за перемогами), `SceneLoader` |
| `Assets/Scripts/Cards` | `CardSystem` — колода, рука з 4 карт, черга |
| `Assets/Scripts/Units` | `Unit` (мозок юніта: 5 кроків із завдання), `PhoenixEgg`, `UnitMovement`, `UnitCombat`, `UnitAnimator`, `Health`, `Targeting`, `Projectile`, `UnitSpawner` |
| `Assets/Scripts/Buildings` | `Tower` — вежі та фортеця; `PlacedBuilding` і `ArcShot` — будівлі-картки (катапульта, сторожова вежа) з таймером життя |
| `Assets/Scripts/Spells` | `SpellCaster` — метеор, зцілення, заморозка |
| `Assets/Scripts/AI` | `AIController` — простий ШІ (Легко) та оцінювальний (Нормально / Важко) |
| `Assets/Scripts/UI` | `LoadingScreen`, `UIManager`, `TutorialDirector`, `CardView`, `DeployInput`, `MainMenu`, `ProfilePopupUI`, `DeckBuilderUI`, `DeckCardToggle`, `VolumeSettingsUI`, `HealthBar` |
| `Assets/Scripts/FX`, `Audio` | ефекти, тряска камери, `AudioManager` |
| `Assets/Scripts/Editor` | інструменти редактора (див. нижче) |
| `Assets/Data` | ScriptableObject-и: юніти, карти, споруди, `GameConfig` — увесь баланс редагується тут в Inspector |

## Інструменти (меню «Arcane Towers»)
- **Build All** — заново збирає префаби й усі три сцени (`Loading`, `MainMenu`, `Arena`) з коду та підключає графіку й звук за іменами файлів. Значення балансу в `Assets/Data` не чіпає.
- **Reset Balance To Defaults** — повертає числа балансу до значень із `BuilderData.cs`.
- **Run Balance Simulation** — 10 матчів «ШІ проти ШІ» з випадковими колодами, звіт у `Docs/BALANCE_SIM.md`.
- **Capture Screenshots** — знімки екранів у `Docs/Screenshots`.

## Документи
- `Docs/GAME_DESIGN.md` — правила, таблиці балансу, пояснення контрстратегій.
- `Docs/BALANCE_SIM.md` — результат автоматичного тесту балансу.
- `Docs/CODE_CONTRACT.md` — архітектурний контракт, за яким писався код.
- `Docs/ART_BRIEF.md` — технічне завдання на графіку.

## Використання ШІ
- **Claude (Anthropic)** — дизайн гри й баланс, архітектура, увесь C#-код (кілька агентів за спільним контрактом), редакторні інструменти, автотест балансу.
- **Antigravity (Google)** — уся графіка в `Assets/Art` (арена, споруди, юніти з кадрами анімації, карти, інтерфейс, ефекти) за брифом `Docs/ART_BRIEF.md`.
- **Звук і музика** — синтезовані власним скриптом `Tools/generate_audio.py` (без сторонніх семплів).

## Шрифт
Власний, у формі літер логотипа: `ArcaneTowers-Bold.ttf` для заголовків і кнопок, `ArcaneTowers-Text.ttf` для дрібного тексту. Обидва файли збирає скрипт `Tools/art/arcane_font.py`; металеві написи (відлік, ПЕРЕМОГА!, ПОРАЗКА, НІЧИЯ) — `Tools/art/make_countdown.py`,
  колба енергії та значок вартості карт — `Tools/art/make_energy_bar.py`,
  логотип — `Tools/art/make_logo.py`, смужка завантаження — `Tools/art/make_loading.py`, рамка карток у бою — `Tools/art/make_card_frame.py`,
  анімації юнітів (рівно обличчям і рівно спиною) — `straight_sprites.py` → `video_to_frames.py` → `back_from_front.py` → `archer_shot.py` у `Tools/art`.
