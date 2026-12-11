using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>Тряска камери: статичний виклик Shake задає амплітуду й тривалість, що згасає.</summary>
    public class CameraShake : MonoBehaviour
    {
        private static CameraShake instance;

        private Vector3 basePosition;
        private float amplitude;
        private float duration;
        private float timeLeft;

        private void Awake()
        {
            instance = this;
            basePosition = transform.localPosition;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        /// <summary>Запускає тряску (безпечно, якщо камери зі скриптом немає).</summary>
        public static void Shake(float amplitude = 0.15f, float duration = 0.3f)
        {
            if (instance != null) instance.StartShake(amplitude, duration);
        }

        private void StartShake(float amp, float dur)
        {
            // Нова тряска не слабшає від попередньої, що ще триває.
            float currentStrength = timeLeft > 0f ? amplitude * (timeLeft / duration) : 0f;
            if (amp < currentStrength) return;
            amplitude = amp;
            duration = Mathf.Max(0.01f, dur);
            timeLeft = duration;
        }

        private void LateUpdate()
        {
            if (timeLeft <= 0f) return;
            timeLeft -= Time.deltaTime;
            if (timeLeft <= 0f)
            {
                transform.localPosition = basePosition;
                return;
            }
            Vector2 offset = Random.insideUnitCircle * (amplitude * (timeLeft / duration));
            transform.localPosition = basePosition + new Vector3(offset.x, offset.y, 0f);
        }
    }
}
