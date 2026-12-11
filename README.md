# Arcane Towers

Навчальний проєкт Unity 6 (6000.6.7f1, URP): однокористувацька тактична гра в реальному часі проти комп'ютера.

## Як запустити
1. Відкрий проєкт у Unity Hub, стартова сцена `Assets/Scenes/Loading.unity` (або головне меню `Assets/Scenes/MainMenu.unity` — меню **Arcane Towers → Open Main Menu Scene**). При запуску білду гра відкривається з екрана завантаження (`Loading`), далі переходить у лобі (`MainMenu`).
2. Натисни Play. Гра портретна (9:16) і сама вписується у вікно Game; перший клік у вікні Game лише дає йому фокус.
3. У лобі внизу дві вкладки: **«БІЙ»** (кнопка старту матчу й поточна складність) та **«КАРТИ»** (повноекранний редактор колоди 6 із 8 з автозбереженням). Зверху ліворуч — плашка профілю гравця з аватаром і нікнеймом, праворуч — кнопка шестерні.
4. Керування в бою: клік по карті, потім клік по арені (або перетягни карту на арену); клавіші `1`–`4` — вибір карти, `Esc` — скасувати, `R` — рестарт після матчу.
5. Вікно **Налаштування** (шестерня справа вгорі в лобі): нікнейм гравця (`PlayerProfile`, 3–14 символів, показується в лобі та статистиці після матчу), складність (Легко / Нормально / Важко), гучність («Музика» та «Ефекти», `SoundSettings`), правила (**«ЯК ГРАТИ»**) і **«ВИХІД З ГРИ»**. У матчі шестерня справа вгорі відкриває повзунки гучності без паузи.

### Без Unity (macOS)
Готова гра — `Builds/macOS/Arcane Towers.app`, запускається подвійним кліком (Apple Silicon). Перезібрати: меню **Arcane Towers → Build macOS App**.
На іншому Mac після копіювання macOS може заблокувати перший запуск: клік правою кнопкою по застосунку → «Відкрити».

## Структура
| Папка | Що там |
|---|---|
| `Assets/Scripts/Core` | `GameManager` (стан матчу, час, перемога), `EnergySystem`, `PlayerSide` (єдиний спосіб зіграти карту — і для гравця, і для ШІ), `ArenaLayout` (дороги, мости, зони), `PlayerProfile` (нікнейм у `PlayerPrefs`), `SceneLoader` (переходи через екран завантаження) |
| `Assets/Scripts/Cards` | `CardSystem` — колода, рука з 4 карт, черга |
| `Assets/Scripts/Units` | `Unit` (мозок юніта: 5 кроків із завдання), `UnitMovement`, `UnitCombat`, `UnitAnimator`, `Health`, `Targeting`, `Projectile`, `UnitSpawner` |
| `Assets/Scripts/Buildings` | `Tower` — вежі та фортеця |
| `Assets/Scripts/Spells` | `SpellCaster` — метеор, зцілення, заморозка |
| `Assets/Scripts/AI` | `AIController` — простий ШІ (Легко) та оцінювальний (Нормально / Важко) |
| `Assets/Scripts/UI` | `LoadingScreen`, `UIManager`, `CardView`, `DeployInput`, `MainMenu`, `DeckBuilderUI`, `DeckCardToggle`, `VolumeSettingsUI`, `HealthBar` |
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
