using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ArcaneTowers
{
    /// <summary>
    /// Повноекранна прозора зона вводу під HUD. Тримає номер вибраної карти, показує підсвітку зони
    /// розгортання, сітку, "привида" війська чи будівлі (з квадратом основи) або коло радіусу заклинання і розігрує карту по кліку на арені.
    /// Вхід лише через події uGUI (нова Input System).
    /// </summary>
    public class DeployInput : MonoBehaviour, IPointerClickHandler, IPointerMoveHandler
    {
        [SerializeField] private Camera worldCamera;
        [SerializeField] private SpriteRenderer deployZoneHighlight;
        [SerializeField] private SpriteRenderer spellRadiusPreview;
        [SerializeField] private SpriteRenderer ghost;
        [SerializeField] private SpriteRenderer gridOverlay;     // сітка 0.5 над зоною розгортання (війська й будівлі)
        [SerializeField] private SpriteRenderer footprintMarker; // квадрат основи будівлі під привидом

        /// <summary>Індекс вибраного слота руки (-1 = нічого не вибрано).</summary>
        public int SelectedSlot { get; private set; } = -1;

        /// <summary>Камера, якою переводимо екранні координати у світові.</summary>
        public Camera WorldCamera => worldCamera != null ? worldCamera : Camera.main;

        /// <summary>Подія зміни вибору (аргумент — новий слот або -1).</summary>
        public event Action<int> SelectionChanged;

        private UIManager owner;
        private Vector2 pointerWorld = new Vector2(0f, -3.5f);
        private Color zoneBase = Color.white, radiusBase = Color.white, ghostBase = Color.white, gridBase = Color.white;
        private Sprite ghostSprite;

        private void Awake()
        {
            if (deployZoneHighlight != null) zoneBase = deployZoneHighlight.color;
            if (spellRadiusPreview != null) radiusBase = spellRadiusPreview.color;
            if (ghost != null) ghostBase = ghost.color;
            if (gridOverlay != null) gridBase = gridOverlay.color;
            HideAll();
        }

        /// <summary>Зв'язує вхід з UIManager (для повідомлень і струшування карти).</summary>
        public void Bind(UIManager ui)
        {
            owner = ui;
        }

        /// <summary>Вибрати карту зі слота руки.</summary>
        public void Select(int slot)
        {
            if (!InputAllowed()) return;
            if (slot < 0) { Deselect(); return; }
            SelectedSlot = slot;
            SelectionChanged?.Invoke(slot);
        }

        /// <summary>Зняти вибір карти.</summary>
        public void Deselect()
        {
            if (SelectedSlot == -1) return;
            SelectedSlot = -1;
            SelectionChanged?.Invoke(-1);
            HideAll();
        }

        /// <summary>Оновити позицію вказівника (екранні координати) — для привида/кола.</summary>
        public void UpdatePointer(Vector2 screenPos)
        {
            pointerWorld = ScreenToWorld(screenPos);
        }

        /// <summary>Спробувати зіграти карту зі слота у точці екрана. При відмові показує причину.</summary>
        public void PlayAt(int slot, Vector2 screenPos)
        {
            if (!InputAllowed()) return;
            PlayerSide side = GameManager.Instance.PlayerSide;
            if (side == null) return;

            Vector2 world = ScreenToWorld(screenPos);
            pointerWorld = world;

            string reason;
            if (side.TryPlayCard(slot, world, out reason))
            {
                Deselect();
                return;
            }
            if (string.IsNullOrEmpty(reason)) reason = "Неможливо зіграти карту";
            Refuse(slot, reason);
        }

        /// <summary>Показує причину відмови, грає звук помилки і струшує карту.</summary>
        private void Refuse(int slot, string reason)
        {
            AudioManager.Play(SfxId.Error);
            if (owner != null)
            {
                owner.ShowMessage(reason);
                owner.ShakeCard(slot);
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!InputAllowed()) return;
            UpdatePointer(eventData.position);
            if (SelectedSlot < 0)
            {
                if (owner != null && GameManager.Instance.State == MatchState.Playing)
                    owner.ShowMessage("Спершу оберіть карту");
                return;
            }
            PlayAt(SelectedSlot, eventData.position);
        }

        public void OnPointerMove(PointerEventData eventData)
        {
            UpdatePointer(eventData.position);
        }

        /// <summary>Вхід дозволений, лише якщо матч існує і ще не завершений.</summary>
        private bool InputAllowed()
        {
            GameManager gm = GameManager.Instance;
            return gm != null && gm.State != MatchState.Finished;
        }

        /// <summary>Екран -> світ (z = 0).</summary>
        private Vector2 ScreenToWorld(Vector2 screenPos)
        {
            Camera cam = WorldCamera;
            if (cam == null) return Vector2.zero;
            Vector3 p = cam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, Mathf.Abs(cam.transform.position.z)));
            return new Vector2(p.x, p.y);
        }

        private void Update()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == MatchState.Finished || SelectedSlot < 0)
            {
                HideAll();
                if (SelectedSlot >= 0 && gm != null) Deselect();
                return;
            }

            PlayerSide side = gm.PlayerSide;
            CardData card = null;
            if (side != null && side.Cards != null && side.Cards.Hand != null && SelectedSlot < side.Cards.Hand.Count)
                card = side.Cards.Hand[SelectedSlot];
            if (card == null) { HideAll(); return; }

            string ignored;
            bool playable = side.CanPlay(SelectedSlot, out ignored);
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 4f);
            Color tint = playable ? Color.white : new Color(1f, 0.45f, 0.45f, 1f);

            if (card.IsSpell) ShowSpellPreview(card, tint, pulse);
            else ShowTroopPreview(card, side, tint, pulse);
        }

        /// <summary>
        /// Підсвітка своєї половини + сітка + привид війська чи будівлі, прив'язаний до сітки.
        /// Для будівлі ще показується квадрат її основи: зелений, якщо місце вільне, червоний — якщо ні.
        /// </summary>
        private void ShowTroopPreview(CardData card, PlayerSide side, Color tint, float pulse)
        {
            SetActive(spellRadiusPreview, false);
            if (deployZoneHighlight != null)
            {
                deployZoneHighlight.gameObject.SetActive(true);
                Color c = zoneBase; c.a *= pulse;
                deployZoneHighlight.color = c;
            }
            if (gridOverlay != null)
            {
                gridOverlay.gameObject.SetActive(true);
                gridOverlay.color = gridBase;
            }

            bool isBuilding = card.IsBuilding && card.building != null;
            Sprite s = isBuilding ? card.building.GetSprite(Team.Player) : (card.unit != null ? card.unit.GetSprite(Team.Player) : null);
            float h = isBuilding ? card.building.visualHeight : (card.unit != null ? card.unit.visualHeight : 1f);
            float bottomOffset = isBuilding ? PlacedBuilding.BaseOffset : 0f;   // скільки спрайт виступає нижче точки розміщення

            Vector2 p = side.ResolvePosition(card, pointerWorld);

            // Квадрат основи будівлі.
            if (footprintMarker != null)
            {
                if (isBuilding)
                {
                    bool free = side.IsPositionValid(card, p);
                    float size = card.building.footprintTiles * ArenaLayout.TileSize;
                    float sq = footprintMarker.sprite != null ? footprintMarker.sprite.bounds.size.x : 1f;
                    footprintMarker.gameObject.SetActive(true);
                    footprintMarker.transform.position = new Vector3(p.x, p.y, 0f);
                    footprintMarker.transform.localScale = new Vector3(size / sq, size / sq, 1f);
                    footprintMarker.color = free ? new Color(0.35f, 1f, 0.45f, 0.38f) : new Color(1f, 0.25f, 0.2f, 0.5f);
                    if (!free) tint = new Color(1f, 0.45f, 0.45f, 1f);
                }
                else footprintMarker.gameObject.SetActive(false);
            }

            if (ghost == null || s == null) { SetActive(ghost, false); return; }
            if (ghostSprite != s) { ghostSprite = s; ghost.sprite = s; }

            float sy = s.bounds.size.y;
            float scale = sy > 0.0001f ? h / sy : 1f;

            ghost.gameObject.SetActive(true);
            ghost.transform.position = new Vector3(p.x, p.y - bottomOffset + h * 0.5f, 0f);
            ghost.transform.localScale = new Vector3(scale, scale, 1f);
            Color gc = ghostBase; gc.a = 0.65f;
            ghost.color = new Color(tint.r * gc.r, tint.g * gc.g, tint.b * gc.b, gc.a);
        }

        /// <summary>Коло радіусу заклинання, що слідує за вказівником.</summary>
        private void ShowSpellPreview(CardData card, Color tint, float pulse)
        {
            SetActive(deployZoneHighlight, false);
            SetActive(ghost, false);
            SetActive(gridOverlay, false);
            SetActive(footprintMarker, false);
            if (spellRadiusPreview == null) return;

            Vector2 p = pointerWorld;
            if (ArenaLayout.Instance != null) p = ArenaLayout.Instance.ClampToArena(p);
            float sx = spellRadiusPreview.sprite != null ? spellRadiusPreview.sprite.bounds.size.x : 1f;
            float scale = sx > 0.0001f ? card.radius * 2f / sx : 1f;

            spellRadiusPreview.gameObject.SetActive(true);
            spellRadiusPreview.transform.position = new Vector3(p.x, p.y, 0f);
            spellRadiusPreview.transform.localScale = new Vector3(scale, scale, 1f);
            Color c = radiusBase; c.a *= pulse;
            spellRadiusPreview.color = new Color(tint.r * c.r, tint.g * c.g, tint.b * c.b, c.a);
        }

        private void HideAll()
        {
            SetActive(deployZoneHighlight, false);
            SetActive(spellRadiusPreview, false);
            SetActive(ghost, false);
            SetActive(gridOverlay, false);
            SetActive(footprintMarker, false);
        }

        private static void SetActive(SpriteRenderer r, bool on)
        {
            if (r != null && r.gameObject.activeSelf != on) r.gameObject.SetActive(on);
        }
    }
}
