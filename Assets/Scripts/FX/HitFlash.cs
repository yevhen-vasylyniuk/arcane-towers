using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Реакція на удар для юніта або будівлі: біла копія спрайта (оверлей) на ~0.08 с та короткий "удар" масштабом.
    /// Оверлей — це дочірній SpriteRenderer з тим самим спрайтом, тому спалах точно повторює силует
    /// і не чіпає колір основного спрайта (заморозка та поява працюють через body.color).
    /// Повторне влучання лише перезапускає таймери, тому ефект не накопичується.
    /// </summary>
    public class HitFlash : MonoBehaviour
    {
        private const float FlashDuration = 0.08f;
        private const float PunchDuration = 0.14f;

        private SpriteRenderer body;
        private SpriteRenderer overlay;
        private float flashTimer;
        private float punchTimer;

        /// <summary>Сила білого спалаху від 0 до 1.</summary>
        public float Flash01 => flashTimer > 0f ? flashTimer / FlashDuration : 0f;

        /// <summary>Сила "удару" масштабом від 0 до 1 (плавно спадає).</summary>
        public float Punch01 => punchTimer > 0f ? punchTimer / PunchDuration : 0f;

        /// <summary>Прив'язує до спрайта тіла й створює прихований оверлей.</summary>
        public void Init(SpriteRenderer bodyRenderer)
        {
            body = bodyRenderer;
            if (body == null || overlay != null) return;
            GameObject go = new GameObject("HitFlash");
            go.transform.SetParent(body.transform, false);
            overlay = go.AddComponent<SpriteRenderer>();
            overlay.color = new Color(1f, 1f, 1f, 0f);
            overlay.enabled = false;
        }

        /// <summary>Запускає спалах і удар заново (таймери скидаються, а не додаються).</summary>
        public void Trigger()
        {
            flashTimer = FlashDuration;
            punchTimer = PunchDuration;
        }

        private void Update()
        {
            if (flashTimer > 0f) flashTimer -= Time.deltaTime;
            if (punchTimer > 0f) punchTimer -= Time.deltaTime;
        }

        /// <summary>Після всіх Update кадру копіює поточний спрайт тіла в оверлей і виставляє його прозорість.</summary>
        private void LateUpdate()
        {
            if (overlay == null || body == null) return;
            bool show = flashTimer > 0f && body.sprite != null;
            overlay.enabled = show;
            if (!show) return;
            overlay.sprite = body.sprite;
            overlay.flipX = body.flipX;
            overlay.sortingLayerID = body.sortingLayerID;
            overlay.sortingOrder = body.sortingOrder + 1;
            overlay.color = new Color(1f, 1f, 1f, 0.85f * Flash01 * body.color.a);
        }
    }
}
