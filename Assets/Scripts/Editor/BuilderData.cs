using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ArcaneTowers.EditorTools
{
    /// <summary>
    /// Створює ScriptableObject-и в Assets/Data: числа беруться з GAME_DESIGN.md.
    /// Нові ассети отримують значення за замовчуванням; наявні не перезаписуються
    /// (крім ResetBalance). Спрайти й посилання перез'єднуються на кожному запуску.
    /// </summary>
    public static class BuilderData
    {
        public const string Root = "Assets/Data";
        public static GameConfig Config;
        public static readonly Dictionary<string, UnitData> Units = new Dictionary<string, UnitData>();
        public static readonly Dictionary<string, CardData> Cards = new Dictionary<string, CardData>();
        public static readonly Dictionary<string, PlacedBuildingData> PlacedBuildings = new Dictionary<string, PlacedBuildingData>();
        public static BuildingData Tower, Fortress;

        private static T LoadOrCreate<T>(string path, out bool created) where T : ScriptableObject
        {
            BuilderCore.EnsureFolder(System.IO.Path.GetDirectoryName(path).Replace('\\', '/'));
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            created = asset == null;
            if (created)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }
            return asset;
        }

        /// <summary>Створює/оновлює всі ассети. reset = true — перезаписати числа значеннями за замовчуванням.</summary>
        public static void Build(bool reset)
        {
            bool c;
            Units.Clear(); Cards.Clear(); PlacedBuildings.Clear();

            foreach (string id in BuilderArt.UnitIds)
            {
                UnitData u = LoadOrCreate<UnitData>(Root + "/Units/" + Cap(id) + ".asset", out c);
                if (c || reset) ApplyUnit(u, id);
                LinkUnit(u, id);
                Units[id] = u;
                EditorUtility.SetDirty(u);
            }

            // будівлі-картки (їх треба створити до карт, бо карта посилається на PlacedBuildingData)
            foreach (string id in BuilderArt.PlacedBuildingIds)
            {
                PlacedBuildingData pb = LoadOrCreate<PlacedBuildingData>(Root + "/Buildings/" + Cap(id) + ".asset", out c);
                if (c || reset) ApplyPlacedBuilding(pb, id);
                LinkPlacedBuilding(pb, id);
                PlacedBuildings[id] = pb;
                EditorUtility.SetDirty(pb);
            }

            foreach (string id in BuilderArt.CardIds)
            {
                string file = id == "imps" ? "Imps" : Cap(id);
                CardData card = LoadOrCreate<CardData>(Root + "/Cards/" + file + ".asset", out c);
                if (c || reset) ApplyCard(card, id);
                card.icon = BuilderArt.CardIcons[id];
                card.unit = CardUnit(id);
                card.building = PlacedBuildings.ContainsKey(id) ? PlacedBuildings[id] : null;
                Cards[id] = card;
                EditorUtility.SetDirty(card);
            }

            Tower = LoadOrCreate<BuildingData>(Root + "/Buildings/Tower.asset", out c);
            if (c || reset) ApplyBuilding(Tower, false);
            LinkBuilding(Tower, false);
            EditorUtility.SetDirty(Tower);

            Fortress = LoadOrCreate<BuildingData>(Root + "/Buildings/Fortress.asset", out c);
            if (c || reset) ApplyBuilding(Fortress, true);
            LinkBuilding(Fortress, true);
            EditorUtility.SetDirty(Fortress);

            Config = LoadOrCreate<GameConfig>(Root + "/GameConfig.asset", out c);
            if (c || reset) ApplyConfig(Config);
            Config.allCards = new[] { Cards["knight"], Cards["archer"], Cards["golem"], Cards["drake"], Cards["imps"], Cards["meteor"], Cards["heal"], Cards["freeze"], Cards["watchtower"], Cards["siege"] };
            Config.defaultDeck = new[] { Cards["knight"], Cards["archer"], Cards["golem"], Cards["drake"], Cards["meteor"], Cards["heal"] };
            EditorUtility.SetDirty(Config);

            AssetDatabase.SaveAssets();
        }

        private static string Cap(string s) { return char.ToUpperInvariant(s[0]) + s.Substring(1); }

        private static UnitData CardUnit(string cardId)
        {
            switch (cardId)
            {
                case "knight": return Units["knight"];
                case "archer": return Units["archer"];
                case "golem": return Units["golem"];
                case "drake": return Units["drake"];
                case "imps": return Units["imp"];
                default: return null;
            }
        }

        /// <summary>Числа будівель-карток: катапульта (облога здалеку) і сторожова вежа (двоє лучників).</summary>
        private static void ApplyPlacedBuilding(PlacedBuildingData b, string id)
        {
            b.id = id;
            b.lifetime = 30f;
            b.footprintTiles = 2;
            if (id == "siege")
            {
                b.displayName = "Катапульта";
                b.maxHealth = 700f;
                b.damage = 140f; b.attackInterval = 4.0f;
                b.attackRange = 5.0f; b.minRange = 2.0f;
                b.canTarget = TargetMask.Building;
                b.shotsPerVolley = 1; b.volleySpreadX = 0f;
                b.splashRadius = 0.6f;
                b.projectileSpeed = 6f; b.arcHeight = 2.5f;
                b.attackSfx = SfxId.FireShot;
                b.bodyRadius = 0.5f; b.visualHeight = 1.6f; b.muzzleFraction = 0.7f;
                b.releaseFrame = 3;
            }
            else
            {
                b.displayName = "Сторожова вежа";
                b.maxHealth = 900f;
                b.damage = 35f; b.attackInterval = 1.0f;
                b.attackRange = 4.0f; b.minRange = 0f;
                b.canTarget = TargetMask.Ground | TargetMask.Air;
                b.shotsPerVolley = 2; b.volleySpreadX = 0.35f;
                b.splashRadius = 0f;
                b.projectileSpeed = 10f; b.arcHeight = 0f;
                b.attackSfx = SfxId.ArrowShot;
                b.bodyRadius = 0.55f; b.visualHeight = 1.9f; b.muzzleFraction = 0.85f;
                b.releaseFrame = 2;
            }
        }

        private static void LinkPlacedBuilding(PlacedBuildingData b, string id)
        {
            b.spritePlayer = BuilderArt.BuildingSprites[id + "_blue"];
            b.spriteEnemy = BuilderArt.BuildingSprites[id + "_red"];
            b.attackFramesPlayer = BuilderArt.BuildingFrames[id + "_blue_attack"];
            b.attackFramesEnemy = BuilderArt.BuildingFrames[id + "_red_attack"];
            b.projectileSprite = id == "siege" ? BuilderArt.Boulder : BuilderArt.Arrow;
            b.rubbleSprite = BuilderArt.BuildingRubble;
        }

        private static void ApplyConfig(GameConfig g)
        {
            g.matchDuration = 240f; g.lastMinuteDuration = 60f; g.maxEnergy = 10; g.startEnergy = 5f;
            g.energyPerSecond = 0.5f; g.lastMinuteEnergyMultiplier = 2f; g.deckSize = 6; g.handSize = 4;
            g.countdownSeconds = 3f; g.unitDeployTime = 1f; g.minTroopCardsInDeck = 4; g.minSpellCardsInDeck = 1;
        }

        private static void ApplyBuilding(BuildingData b, bool fortress)
        {
            b.displayName = fortress ? "Фортеця" : "Вежа";
            b.maxHealth = fortress ? 3000f : 1500f;
            b.damage = fortress ? 80f : 60f;
            b.attackInterval = fortress ? 1.0f : 0.8f;
            b.attackRange = fortress ? 3.6f : 3.3f;
            b.bodyRadius = fortress ? 0.85f : 0.55f;
            b.visualHeight = fortress ? 2.3f : 2.0f;
            b.muzzleFraction = fortress ? 0.80f : 0.79f;
            b.projectileSpeed = 9f;
        }

        private static void LinkBuilding(BuildingData b, bool fortress)
        {
            b.spritePlayer = fortress ? BuilderArt.FortressBlue : BuilderArt.TowerBlue;
            b.spriteEnemy = fortress ? BuilderArt.FortressRed : BuilderArt.TowerRed;
            b.spriteRuins = fortress ? BuilderArt.FortressRuinsBlue : BuilderArt.TowerRuinsBlue;
            b.spriteRuinsEnemy = fortress ? BuilderArt.FortressRuinsRed : BuilderArt.TowerRuinsRed;
            b.projectilePlayer = BuilderArt.OrbBlue;
            b.projectileEnemy = BuilderArt.OrbRed;
        }

        private static void LinkUnit(UnitData u, string id)
        {
            // Звук удару і висота спрайта — оформлення, а не баланс, тож беремо їх з ApplyUnit
            // при кожній збірці (решта характеристик змінюється лише при ResetBalance).
            UnitData defaults = ScriptableObject.CreateInstance<UnitData>();
            ApplyUnit(defaults, id);
            u.attackSfx = defaults.attackSfx;
            u.visualHeight = defaults.visualHeight;
            Object.DestroyImmediate(defaults);

            u.spritePlayer = BuilderArt.UnitSprites[id + "_blue"];
            u.spriteEnemy = BuilderArt.UnitSprites[id + "_red"];
            u.walkFramesPlayer = BuilderArt.UnitFrames[id + "_blue_walk"];
            u.walkFramesEnemy = BuilderArt.UnitFrames[id + "_red_walk"];
            u.attackFramesPlayer = BuilderArt.UnitFrames[id + "_blue_attack"];
            u.attackFramesEnemy = BuilderArt.UnitFrames[id + "_red_attack"];
            u.idleFramesPlayer = BuilderArt.UnitFrames[id + "_blue_idle"];
            u.idleFramesEnemy = BuilderArt.UnitFrames[id + "_red_idle"];
            u.idleBackFramesPlayer = BuilderArt.UnitFrames[id + "_blue_back_idle"];
            u.idleBackFramesEnemy = BuilderArt.UnitFrames[id + "_red_back_idle"];
            u.spriteBackPlayer = BuilderArt.UnitSprites[id + "_blue_back"];
            u.spriteBackEnemy = BuilderArt.UnitSprites[id + "_red_back"];
            u.walkBackFramesPlayer = BuilderArt.UnitFrames[id + "_blue_back_walk"];
            u.walkBackFramesEnemy = BuilderArt.UnitFrames[id + "_red_back_walk"];
            u.attackBackFramesPlayer = BuilderArt.UnitFrames[id + "_blue_back_attack"];
            u.attackBackFramesEnemy = BuilderArt.UnitFrames[id + "_red_back_attack"];
            u.viewsPlayer = BuilderArt.UnitViews(id + "_blue");
            u.viewsEnemy = BuilderArt.UnitViews(id + "_red");
            u.modelStride = id == "golem" ? 0.27f : 0.4f;   // голем ступає коротше
            if (id == "archer") u.projectileSprite = BuilderArt.Arrow;
            else if (id == "drake") u.projectileSprite = BuilderArt.Fireball;
            else u.projectileSprite = null;
            // колір шлейфу снаряда: стріла блакитна, вогняна куля помаранчева
            u.projectileTrailColor = id == "drake" ? new Color(1f, 0.55f, 0.15f, 1f) : new Color(0.4f, 1f, 1f, 1f);
            if (id == "drake")
            {
                u.rebirthEggSpritePlayer = BuilderArt.PhoenixEggBlue;
                u.rebirthEggSpriteEnemy = BuilderArt.PhoenixEggRed;
            }
            else
            {
                u.rebirthEggSpritePlayer = null;
                u.rebirthEggSpriteEnemy = null;
            }
        }

        private static void ApplyUnit(UnitData u, string id)
        {
            u.id = id;
            TargetMask gb = TargetMask.Ground | TargetMask.Building;
            TargetMask all = TargetMask.Ground | TargetMask.Air | TargetMask.Building;
            u.hasRebirth = false;
            u.buildingDetectionRange = id == "golem" ? 5.5f : 4.5f;   // радіус агро на будівлі: голем (б'є лише їх) помічає далі
            switch (id)
            {
                case "knight":
                    Set(u, "Рунний лицар", 650, 75, 1.1f, 0.35f, 3.0f, 0.9f, 0.30f, false, gb, false, SfxId.MetalHit, 1.50f); break;
                case "archer":
                    Set(u, "Чарострілець", 260, 55, 1.0f, 2.6f, 3.4f, 1.0f, 0.25f, false, all, true, SfxId.ArrowShot, 1.60f); break;   // фігура займає 350 із 512 px полотна (лук угору зі спини)
                case "golem":
                    Set(u, "Кристальний голем", 1900, 130, 1.6f, 0.4f, 4.0f, 0.5f, 0.45f, false, TargetMask.Building, false, SfxId.StoneHit, 2.20f); break;
                case "drake":
                    Set(u, "Фенікс", 280, 80, 1.2f, 1.8f, 3.4f, 1.3f, 0.30f, true, all, true, SfxId.FireShot, 1.43f);
                    u.hasRebirth = true;
                    u.rebirthDeathDamage = 50f;
                    u.rebirthDeathRadius = 1.0f;
                    u.rebirthBuildingMultiplier = 0.5f;
                    u.rebirthEggHealth = 180f;
                    u.rebirthHatchSeconds = 4.0f;
                    u.rebirthEggVisualHeight = 1.05f;
                    break;
                default:
                    Set(u, "Кістяк", 100, 36, 0.9f, 0.3f, 3.0f, 1.45f, 0.20f, false, gb, false, SfxId.MeleeHit, 0.91f); break;
            }
            u.projectileSpeed = 8f;
        }

        private static void Set(UnitData u, string name, float hp, float dmg, float interval, float range, float detect, float speed,
            float radius, bool flying, TargetMask mask, bool ranged, SfxId sfx, float visualHeight)
        {
            u.displayName = name; u.maxHealth = hp; u.damage = dmg; u.attackInterval = interval; u.attackRange = range;
            u.detectionRange = detect; u.moveSpeed = speed; u.bodyRadius = radius; u.isFlying = flying; u.canTarget = mask;
            u.isRanged = ranged; u.attackSfx = sfx; u.visualHeight = visualHeight;
        }

        private static void ApplyCard(CardData c, string id)
        {
            c.id = id;
            c.spawnCount = 1;
            c.type = CardType.Troop;
            c.winsToUnlock = 0;
            c.radius = 0f; c.amount = 0f; c.duration = 0f; c.tickInterval = 0.5f; c.buildingMultiplier = 1f; c.castDelay = 0f;
            switch (id)
            {
                case "knight":
                    c.displayName = "Рунний лицар"; c.cost = 3; c.description = "Міцний воїн ближнього бою"; break;
                case "archer":
                    c.displayName = "Чарострілець"; c.cost = 3; c.description = "Стріляє здалеку по землі й небу"; break;
                case "golem":
                    c.displayName = "Кристальний голем"; c.cost = 5; c.description = "Повільний гігант, б'є лише вежі"; break;
                case "drake":
                    c.displayName = "Фенікс"; c.cost = 4; c.description = "Відроджується з яйця, якщо яйце не знищити"; break;
                case "siege":
                    c.displayName = "Катапульта"; c.cost = 5; c.type = CardType.Building; c.winsToUnlock = 4;
                    c.description = "Облогова машина: б'є лише по будівлях здалеку. Став біля мосту."; break;
                case "watchtower":
                    c.displayName = "Сторожова вежа"; c.cost = 4; c.type = CardType.Building; c.winsToUnlock = 2;
                    c.description = "Двоє лучників на вежі обстрілюють ворогів на землі й у повітрі."; break;
                case "imps":
                    c.displayName = "Кістяки"; c.cost = 2; c.spawnCount = 3; c.winsToUnlock = 1; c.description = "Трійка швидких кістяних воїнів"; break;
                case "meteor":
                    c.displayName = "Метеор"; c.cost = 4; c.type = CardType.Spell; c.spellType = SpellType.Damage;
                    c.radius = 1.4f; c.amount = 260f; c.castDelay = 0.9f; c.buildingMultiplier = 0.2f;
                    c.description = "Вибух по області, вежам лише 20%"; break;
                case "heal":
                    c.displayName = "Коло зцілення"; c.cost = 3; c.type = CardType.Spell; c.spellType = SpellType.Heal;
                    c.radius = 1.8f; c.amount = 50f; c.duration = 5f;
                    c.description = "Лікує свої війська в зоні 5 с"; break;
                default:
                    c.displayName = "Крижаний шторм"; c.cost = 3; c.type = CardType.Spell; c.spellType = SpellType.Freeze;
                    c.winsToUnlock = 3;
                    c.radius = 1.5f; c.amount = 30f; c.duration = 2.5f; c.buildingMultiplier = 1f;
                    c.description = "Заморожує ворогів і вежі на 2.5 с"; break;
            }
        }
    }
}
