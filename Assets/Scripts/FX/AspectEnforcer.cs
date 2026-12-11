using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// Тримає співвідношення сторін 9:16: змінює camera.rect (чорні смуги по боках або зверху/знизу).
    /// Смуги малює допоміжна камера, що лише очищує екран чорним.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class AspectEnforcer : MonoBehaviour
    {
        private const float TargetAspect = 9f / 16f;

        private Camera cam;
        private int lastWidth;
        private int lastHeight;

        private void Awake()
        {
            cam = GetComponent<Camera>();
            CreateBackgroundCamera();
            Apply();
        }

        /// <summary>Камера, що заливає весь екран чорним позаду основної.</summary>
        private void CreateBackgroundCamera()
        {
            GameObject go = new GameObject("LetterboxCamera");
            go.transform.SetParent(transform, false);
            Camera bg = go.AddComponent<Camera>();
            bg.clearFlags = CameraClearFlags.SolidColor;
            bg.backgroundColor = Color.black;
            bg.cullingMask = 0;
            bg.depth = cam.depth - 10f;
            bg.rect = new Rect(0f, 0f, 1f, 1f);
        }

        private void Update()
        {
            if (Screen.width != lastWidth || Screen.height != lastHeight) Apply();
        }

        /// <summary>Рахує viewport під поточний розмір вікна.</summary>
        private void Apply()
        {
            lastWidth = Screen.width;
            lastHeight = Screen.height;
            if (lastHeight <= 0) return;

            float windowAspect = (float)lastWidth / lastHeight;
            float scale = windowAspect / TargetAspect;
            if (scale < 1f)
            {
                // Вікно вужче за 9:16 — смуги зверху й знизу.
                cam.rect = new Rect(0f, (1f - scale) * 0.5f, 1f, scale);
            }
            else
            {
                // Вікно ширше — смуги з боків.
                float w = 1f / scale;
                cam.rect = new Rect((1f - w) * 0.5f, 0f, w, 1f);
            }
        }
    }
}
