using UnityEngine;

namespace ArcaneTowers
{
    /// <summary>
    /// У зібраній грі (не в редакторі) відкриває портретне вікно 9:16
    /// заввишки приблизно 80 % екрана, щоб арена не була ні крихітною, ні розтягнутою.
    /// </summary>
    public static class WindowSetup
    {
        private const float ScreenHeightShare = 0.8f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Apply()
        {
#if UNITY_STANDALONE && !UNITY_EDITOR
            int height = Mathf.RoundToInt(Display.main.systemHeight * ScreenHeightShare);
            int width = Mathf.RoundToInt(height * 9f / 16f);
            Screen.SetResolution(width, height, FullScreenMode.Windowed);
#endif
        }
    }
}
