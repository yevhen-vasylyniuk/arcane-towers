using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers.EditorTools
{
    /// <summary>
    /// Каталог усіх спрайтів гри: для кожного слота береться справжній файл з Assets/Art,
    /// а якщо його немає — заглушка. Load() викликається на кожному запуску Build All.
    /// </summary>
    public static class BuilderArt
    {
        public static readonly string[] UnitIds = { "knight", "archer", "golem", "drake", "imp" };
        public static readonly string[] CardIds = { "knight", "archer", "golem", "drake", "imps", "meteor", "heal", "freeze", "siege", "watchtower" };
        public static readonly string[] PlacedBuildingIds = { "siege", "watchtower" };

        // арена
        public static Sprite ArenaBg, MenuBg, Logo;
        // споруди
        public static Sprite TowerBlue, TowerRed, FortressBlue, FortressRed, TowerRuinsBlue, TowerRuinsRed, FortressRuinsBlue, FortressRuinsRed;
        // будівлі-картки (катапульта, сторожова вежа): спрайти, кадри атаки, уламки
        public static Sprite BuildingRubble;
        public static readonly Dictionary<string, Sprite> BuildingSprites = new Dictionary<string, Sprite>();
        public static readonly Dictionary<string, Sprite[]> BuildingFrames = new Dictionary<string, Sprite[]>();
        // яйце Фенікса (відродження)
        public static Sprite PhoenixEggBlue, PhoenixEggRed;
        // UI
        public static Sprite CardFrame, HandCardFrame, Panel, Button, EnergyIcon;
        // смужки HP (необов'язкові: без файлів лишаються прості прямокутники)
        public static Sprite HpTowerBack, HpTowerFrame, HpTowerFill, HpUnitBack, HpUnitFrame, HpUnitFill, HpGem;
        // колба енергії (розміри — у BuilderArenaScene.MakeEnergyBar)
        public static Sprite EnergyBack, EnergyFrame, EnergyLiquid, EnergyFront, EnergyFlow, EnergyBubble, EnergyGlow, EnergyGem;
        // відлік перед боєм: [0] — «БІЙ!», [1..3] — цифри, і спалах позаду
        public static Sprite[] Countdown;
        public static Sprite CountdownBurst;
        // екран результату: заголовки [0] перемога, [1] поразка, [2] нічия; табличка й промені
        public static Sprite[] ResultTitles;
        public static Sprite ResultPlate, ResultRays;
        // напис «×2 ЕНЕРГІЯ»
        public static Sprite EnergyTitle;
        // екран завантаження: колба (Tools/art/make_loading.py) і затемнення низу
        public static Sprite LoadingBack, LoadingFrame, LoadingLiquid, LoadingFront, LoadingShade;
        public static Sprite TabBar, TabSelected, IconCards, IconBattle, AvatarFrame, AvatarDefault, InputField;
        public static Sprite IconPencil, StarOn, StarOff, IconLock, StatCards, StatWins, StatStars, StatStreak;
        // FX
        public static Sprite Arrow, Boulder, Fireball, OrbBlue, OrbRed, Meteor, Explosion, HealCircle, FreezeCircle, IceBlock, Slash, SpawnCircle, Smoke, Spark;
        public static Sprite Flame, Plus, IceShard, Rock, Scorch, ScorchHot;   // необов'язкові: без файлу береться простіша частинка
        public static Sprite EnergyDrop, EnergySplash, CrystalFlash;
        // «жива» арена (необов'язкові: немає файлу — шар просто не створюється)
        public static Sprite RiverMask, WaterFlowA, WaterFlowB, CloudShadow, ButterflyBlue, ButterflyYellow;
        // матеріал шлейфу снарядів (простий спрайтовий шейдер)
        public static Material TrailMaterial;
        // допоміжні (завжди генеруються)
        public static Sprite GridCell, SoftShadow, SoftGlow, WhiteSquare, WhiteCircle, Ring, Border, Gear, PointerArrow;

        public static readonly Dictionary<string, Sprite> UnitSprites = new Dictionary<string, Sprite>();
        public static readonly Dictionary<string, Sprite[]> UnitFrames = new Dictionary<string, Sprite[]>();
        public static readonly Dictionary<string, Sprite> CardIcons = new Dictionary<string, Sprite>();

        private const string A = "Assets/Art/";
        private const int MaxFrames = 32;   // найбільше кадрів в одній анімації

        /// <summary>Перечитує/створює всі спрайти.</summary>
        public static void Load()
        {
            string ph = BuilderCore.PlaceholderDir + "/";
            // допоміжні
            WhiteSquare = BuilderCore.Placeholder(ph + "Helpers/helper_white_square.png", PlaceholderArt.WhiteSquare);
            WhiteCircle = BuilderCore.Placeholder(ph + "Helpers/helper_white_circle.png", PlaceholderArt.WhiteCircle);
            Ring = BuilderCore.Placeholder(ph + "Helpers/helper_ring.png", PlaceholderArt.Ring);
            Gear = BuilderCore.Placeholder(ph + "Helpers/helper_gear.png", PlaceholderArt.Gear);
            SoftGlow = BuilderCore.Placeholder(ph + "Helpers/helper_soft_glow.png", PlaceholderArt.SoftGlow);
            SoftShadow = BuilderCore.Placeholder(ph + "Helpers/helper_soft_shadow.png", PlaceholderArt.SoftShadow);
            Border = BuilderCore.Placeholder(ph + "Helpers/helper_border.png", PlaceholderArt.Border, new Vector4(14, 14, 14, 14));
            PointerArrow = BuilderCore.Placeholder(ph + "Helpers/helper_pointer_arrow.png", PlaceholderArt.PointerArrow);
            GridCell = BuilderCore.Placeholder(ph + "Helpers/helper_grid_cell.png", PlaceholderArt.GridCell);

            // арена
            ArenaBg = BuilderCore.Slot(A + "Arena/arena_bg.png", "arena_bg", PlaceholderArt.ArenaBackground);
            MenuBg = BuilderCore.Slot(A + "Arena/menu_bg.png", "menu_bg", PlaceholderArt.MenuBackground);
            Logo = System.IO.File.Exists(A + "Arena/logo.png") ? BuilderCore.LoadSprite(A + "Arena/logo.png") : null;
            RiverMask = BuilderCore.LoadSprite(A + "Arena/arena_river_mask.png");
            WaterFlowA = BuilderCore.LoadSprite(A + "Arena/arena_water_flow_a.png");
            WaterFlowB = BuilderCore.LoadSprite(A + "Arena/arena_water_flow_b.png");
            CloudShadow = BuilderCore.LoadSprite(A + "FX/fx_cloud_shadow.png");
            ButterflyBlue = BuilderCore.LoadSprite(A + "FX/fx_butterfly_blue.png");
            ButterflyYellow = BuilderCore.LoadSprite(A + "FX/fx_butterfly_yellow.png");

            // споруди
            TowerBlue = BuilderCore.Slot(A + "Buildings/tower_blue.png", "tower_blue", () => PlaceholderArt.Tower(true));
            TowerRed = BuilderCore.Slot(A + "Buildings/tower_red.png", "tower_red", () => PlaceholderArt.Tower(false));
            FortressBlue = BuilderCore.Slot(A + "Buildings/fortress_blue.png", "fortress_blue", () => PlaceholderArt.Fortress(true));
            FortressRed = BuilderCore.Slot(A + "Buildings/fortress_red.png", "fortress_red", () => PlaceholderArt.Fortress(false));
            TowerRuinsBlue = BuilderCore.Slot(A + "Buildings/tower_ruins_blue.png", "tower_ruins_blue", () => PlaceholderArt.Ruins(false));
            TowerRuinsRed = BuilderCore.Slot(A + "Buildings/tower_ruins_red.png", "tower_ruins_red", () => PlaceholderArt.Ruins(false));
            FortressRuinsBlue = BuilderCore.Slot(A + "Buildings/fortress_ruins_blue.png", "fortress_ruins_blue", () => PlaceholderArt.Ruins(true));
            FortressRuinsRed = BuilderCore.Slot(A + "Buildings/fortress_ruins_red.png", "fortress_ruins_red", () => PlaceholderArt.Ruins(true));
            PhoenixEggBlue = BuilderCore.Slot(A + "Units/phoenix_egg_blue.png", "phoenix_egg_blue", () => PlaceholderArt.PhoenixEgg(true));
            PhoenixEggRed = BuilderCore.Slot(A + "Units/phoenix_egg_red.png", "phoenix_egg_red", () => PlaceholderArt.PhoenixEgg(false));

            // будівлі-картки: справжній файл Assets/Art/Buildings/<id>_<blue|red>.png або заглушка
            BuildingSprites.Clear(); BuildingFrames.Clear();
            for (int i = 0; i < PlacedBuildingIds.Length; i++)
            {
                string b = PlacedBuildingIds[i];
                BuildingSprites[b + "_blue"] = BuilderCore.Slot(A + "Buildings/" + b + "_blue.png", b + "_blue", () => PlaceholderArt.BuildingSprite(b, true));
                BuildingSprites[b + "_red"] = BuilderCore.Slot(A + "Buildings/" + b + "_red.png", b + "_red", () => PlaceholderArt.BuildingSprite(b, false));
                foreach (string team in new[] { "blue", "red" })
                    BuildingFrames[b + "_" + team + "_attack"] = LoadFrames("Buildings/Anim/", b + "_" + team + "_attack", MaxFrames);
            }
            BuildingRubble = BuilderCore.Slot(A + "Buildings/building_rubble.png", "building_rubble", PlaceholderArt.BuildingRubble);

            // UI
            CardFrame = BuilderCore.Slot(A + "UI/ui_card_frame.png", "ui_card_frame", PlaceholderArt.CardFrame);
            HpTowerBack = OptionalUi("ui_hp_tower_back"); HpTowerFrame = OptionalUi("ui_hp_tower_frame"); HpTowerFill = OptionalUi("ui_hp_tower_fill");
            HpUnitBack = OptionalUi("ui_hp_unit_back"); HpUnitFrame = OptionalUi("ui_hp_unit_frame"); HpUnitFill = OptionalUi("ui_hp_unit_fill");
            HpGem = OptionalUi("ui_hp_gem");
            LoadingBack = OptionalUi("ui_loading_back");
            LoadingFrame = OptionalUi("ui_loading_frame");
            LoadingLiquid = OptionalUi("ui_loading_liquid");
            LoadingFront = OptionalUi("ui_loading_front");
            LoadingShade = OptionalUi("ui_loading_shade");
            HandCardFrame = OptionalUi("ui_card_frame_hand") ?? CardFrame;
            EnergyBack = OptionalUi("ui_energy_back");
            EnergyFrame = OptionalUi("ui_energy_frame");
            EnergyLiquid = OptionalUi("ui_energy_liquid");
            EnergyFront = OptionalUi("ui_energy_front");
            EnergyFlow = OptionalUi("ui_energy_flow");
            EnergyBubble = OptionalUi("ui_energy_bubble");
            EnergyGlow = OptionalUi("ui_energy_glow");
            EnergyGem = OptionalUi("ui_energy_gem");
            Countdown = new[] { OptionalUi("ui_count_go"), OptionalUi("ui_count_1"), OptionalUi("ui_count_2"), OptionalUi("ui_count_3") };
            CountdownBurst = OptionalUi("ui_count_burst");
            ResultTitles = new[] { OptionalUi("ui_title_victory"), OptionalUi("ui_title_defeat"), OptionalUi("ui_title_draw") };
            EnergyTitle = OptionalUi("ui_title_energy");
            ResultPlate = OptionalUi("ui_result_plate");
            ResultRays = OptionalUi("ui_result_rays");
            Panel = BuilderCore.Slot(A + "UI/ui_panel.png", "ui_panel", PlaceholderArt.Panel, new Vector4(48, 48, 48, 48));
            Button = BuilderCore.Slot(A + "UI/ui_button.png", "ui_button", PlaceholderArt.Button, new Vector4(38, 38, 38, 38));
            EnergyIcon = BuilderCore.Slot(A + "UI/ui_energy_icon.png", "ui_energy_icon", PlaceholderArt.EnergyIcon);
            TabBar = BuilderCore.Slot(A + "UI/ui_tab_bar.png", "ui_tab_bar", PlaceholderArt.TabBar, new Vector4(36, 24, 36, 32));
            TabSelected = BuilderCore.Slot(A + "UI/ui_tab_selected.png", "ui_tab_selected", PlaceholderArt.TabSelected, new Vector4(36, 28, 36, 36));
            IconCards = BuilderCore.Slot(A + "UI/ui_icon_cards.png", "ui_icon_cards", PlaceholderArt.IconCards);
            IconBattle = BuilderCore.Slot(A + "UI/ui_icon_battle.png", "ui_icon_battle", PlaceholderArt.IconBattle);
            AvatarFrame = BuilderCore.Slot(A + "UI/ui_avatar_frame.png", "ui_avatar_frame", PlaceholderArt.AvatarFrame);
            AvatarDefault = BuilderCore.Slot(A + "UI/ui_avatar_default.png", "ui_avatar_default", PlaceholderArt.AvatarDefault);
            InputField = BuilderCore.Slot(A + "UI/ui_input_field.png", "ui_input_field", PlaceholderArt.InputField, new Vector4(32, 22, 32, 22));
            IconPencil = BuilderCore.Slot(A + "UI/ui_icon_pencil.png", "ui_icon_pencil", PlaceholderArt.IconPencil);
            StarOn = BuilderCore.Slot(A + "UI/ui_star_on.png", "ui_star_on", () => PlaceholderArt.StarIcon(true));
            StarOff = BuilderCore.Slot(A + "UI/ui_star_off.png", "ui_star_off", () => PlaceholderArt.StarIcon(false));
            IconLock = BuilderCore.Slot(A + "UI/ui_icon_lock.png", "ui_icon_lock", PlaceholderArt.IconLock);
            StatCards = BuilderCore.Slot(A + "UI/ui_stat_cards.png", "ui_stat_cards", PlaceholderArt.StatCards);
            StatWins = BuilderCore.Slot(A + "UI/ui_stat_wins.png", "ui_stat_wins", PlaceholderArt.StatWins);
            StatStars = BuilderCore.Slot(A + "UI/ui_stat_stars.png", "ui_stat_stars", PlaceholderArt.StatStars);
            StatStreak = BuilderCore.Slot(A + "UI/ui_stat_streak.png", "ui_stat_streak", PlaceholderArt.StatStreak);

            // FX
            Arrow = Fx("fx_arrow"); Boulder = Fx("fx_boulder"); Fireball = Fx("fx_fireball"); OrbBlue = Fx("fx_orb_blue"); OrbRed = Fx("fx_orb_red");
            Meteor = Fx("fx_meteor"); Explosion = Fx("fx_explosion"); HealCircle = Fx("fx_heal_circle");
            FreezeCircle = Fx("fx_freeze_circle"); IceBlock = Fx("fx_ice_block"); Slash = Fx("fx_slash");
            SpawnCircle = Fx("fx_spawn_circle"); Smoke = Fx("fx_smoke"); Spark = Fx("fx_spark");
            EnergyDrop = Fx("fx_energy_drop"); EnergySplash = Fx("fx_energy_splash"); CrystalFlash = Fx("fx_crystal_flash");
            Flame = OptionalFx("fx_flame"); Plus = OptionalFx("fx_plus"); IceShard = OptionalFx("fx_ice_shard");
            Rock = OptionalFx("fx_rock"); Scorch = OptionalFx("fx_scorch"); ScorchHot = OptionalFx("fx_scorch_hot");
            TrailMaterial = LoadTrailMaterial(ph + "Helpers/helper_trail.mat");

            // юніти
            UnitSprites.Clear(); UnitFrames.Clear(); CardIcons.Clear();
            for (int i = 0; i < UnitIds.Length; i++)
            {
                string u = UnitIds[i];
                UnitSprites[u + "_blue"] = BuilderCore.Slot(A + "Units/" + u + "_blue.png", u + "_blue", () => PlaceholderArt.Unit(u, true));
                UnitSprites[u + "_red"] = BuilderCore.Slot(A + "Units/" + u + "_red.png", u + "_red", () => PlaceholderArt.Unit(u, false));
                foreach (string team in new[] { "blue", "red" })
                {
                    UnitFrames[u + "_" + team + "_walk"] = LoadFrames("Units/Anim/", u + "_" + team + "_walk", MaxFrames);
                    UnitFrames[u + "_" + team + "_attack"] = LoadFrames("Units/Anim/", u + "_" + team + "_attack", MaxFrames);
                    UnitFrames[u + "_" + team + "_idle"] = LoadFrames("Units/Anim/", u + "_" + team + "_idle", MaxFrames);
                    UnitFrames[u + "_" + team + "_back_idle"] = LoadFrames("Units/Anim/", u + "_" + team + "_back_idle", MaxFrames);
                    // вигляд зі спини — необов'язковий, заглушки для нього немає
                    string backPath = A + "Units/" + u + "_" + team + "_back.png";
                    UnitSprites[u + "_" + team + "_back"] = System.IO.File.Exists(backPath) ? BuilderCore.LoadSprite(backPath) : null;
                    UnitFrames[u + "_" + team + "_back_walk"] = LoadFrames("Units/Anim/", u + "_" + team + "_back_walk", MaxFrames);
                    UnitFrames[u + "_" + team + "_back_attack"] = LoadFrames("Units/Anim/", u + "_" + team + "_back_attack", MaxFrames);
                }
            }
            for (int i = 0; i < CardIds.Length; i++)
            {
                string id = CardIds[i];
                CardIcons[id] = BuilderCore.Slot(A + "Cards/card_" + id + ".png", "card_" + id, () => PlaceholderArt.Card(id));
            }
        }

        /// <summary>
        /// Матеріал для TrailRenderer: вбудований шейдер Sprites/Default (працює в URP, колір бере з вершин).
        /// Створюється один раз; якщо шейдера немає — повертає null, і снаряди просто літають без шлейфу.
        /// </summary>
        private static Material LoadTrailMaterial(string path)
        {
            Material mat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
            {
                BuilderCore.Error("Не знайдено шейдер Sprites/Default: шлейф снарядів вимкнено");
                return null;
            }
            BuilderCore.EnsureFolder(System.IO.Path.GetDirectoryName(path).Replace('\\', '/'));
            mat = new Material(shader);
            UnityEditor.AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static Sprite OptionalFx(string name)
        {
            return Optional(A + "FX/" + name + ".png");
        }

        private static Sprite OptionalUi(string name)
        {
            return Optional(A + "UI/" + name + ".png");
        }

        private static Sprite Optional(string path)
        {
            return System.IO.File.Exists(path) ? BuilderCore.LoadSprite(path) : null;
        }

        private static Sprite Fx(string name)
        {
            return BuilderCore.Slot(A + "FX/" + name + ".png", name, () => PlaceholderArt.Fx(name));
        }

        /// <summary>
        /// Кадри з 3D-моделі, п'ять боків через 45°: назва_d0_walk_0.png … назва_d180_idle_7.png.
        /// Лівих боків немає: гра віддзеркалює праві. Якщо якогось боку бракує — порожньо.
        /// </summary>
        public static UnitView[] UnitViews(string baseName)
        {
            UnitView[] views = new UnitView[5];
            for (int i = 0; i < views.Length; i++)
            {
                string name = baseName + "_d" + i * 45 + "_";
                views[i] = new UnitView
                {
                    walk = LoadFrames("Units/Anim/", name + "walk", MaxFrames),
                    attack = LoadFrames("Units/Anim/", name + "attack", MaxFrames),
                    idle = LoadFrames("Units/Anim/", name + "idle", MaxFrames)
                };
                if (views[i].walk.Length < 2 || views[i].attack.Length < 2 || views[i].idle.Length < 2) return new UnitView[0];
            }
            return views;
        }

        /// <summary>
        /// Кадри анімації: усі файли від _0 підряд (до maxFrames). Скільки є — стільки й береться,
        /// тому набори з 4/8 кадрів ходьби чи 3/6 кадрів атаки підхоплюються самі. Немає _0 — порожній масив.
        /// </summary>
        private static Sprite[] LoadFrames(string folder, string baseName, int maxFrames)
        {
            List<Sprite> list = new List<Sprite>();
            for (int i = 0; i < maxFrames; i++)
            {
                string path = A + folder + baseName + "_" + i + ".png";
                if (!System.IO.File.Exists(path)) break;
                Sprite s = BuilderCore.LoadSprite(path);
                if (s == null) break;
                list.Add(s);
            }
            return list.ToArray();
        }
    }
}
