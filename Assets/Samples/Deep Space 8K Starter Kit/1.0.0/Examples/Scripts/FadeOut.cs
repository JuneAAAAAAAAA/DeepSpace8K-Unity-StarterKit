// Deep Space 8K Unity Starter Kit — Examples (decoration only)
// Lets a short text message fade away and then removes it:
//
//     FadeOut.After(label.gameObject, 3f);   // gone after 3 seconds
//
// Works for KitDraw labels (the object itself and its children).

using UnityEngine;

namespace DeepSpaceKit.Examples
{
    public class FadeOut : MonoBehaviour
    {
        float startTime, seconds;
        TextMesh[] texts;
        Color[] textColors;

        /// <summary>Fades the texts of <paramref name="target"/> (and its children) to transparent over <paramref name="seconds"/>, then destroys the object.</summary>
        public static void After(GameObject target, float seconds)
        {
            var fade = target.AddComponent<FadeOut>();
            fade.startTime = Time.time;
            fade.seconds = seconds;
            fade.texts = target.GetComponentsInChildren<TextMesh>();
            fade.textColors = new Color[fade.texts.Length];
            for (int i = 0; i < fade.texts.Length; i++) fade.textColors[i] = fade.texts[i].color;
        }

        void Update()
        {
            float t = (Time.time - startTime) / seconds;         // 0 = just created, 1 = time is up
            if (t >= 1f) { Destroy(gameObject); return; }
            float alpha = Mathf.Clamp01((1f - t) * 2f);          // fully visible for the first half, then fading
            for (int i = 0; i < texts.Length; i++)
                texts[i].color = KitPalette.WithAlpha(textColors[i], textColors[i].a * alpha);
        }
    }
}
