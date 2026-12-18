using System.Collections;
using PixelCrushers.DialogueSystem;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The doc's "Lil' Shadows" and "Lil' Windows" as screen moments, callable from any dialogue entry's Script field:
/// LilShadow()  - the screen closes in: a slow dark vignette that lingers, then lifts.
/// LilWindow()  - a small opening: a warm light washes in and fades.
/// Both are cosmetic; pair them with a Variable[] change in the same Script for the gameplay side.
/// </summary>
public class LilMoments : MonoBehaviour
{
    private static LilMoments instance;
    private static bool registered;
    private Image overlay;
    private Coroutine running;

    public static void RegisterLua()
    {
        if(registered) return;
        registered = true;
        Lua.RegisterFunction("LilShadow", null, SymbolExtensions.GetMethodInfo(() => LilShadow()));
        Lua.RegisterFunction("LilWindow", null, SymbolExtensions.GetMethodInfo(() => LilWindow()));
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
        registered = false;
    }

    public static void LilShadow()
    {
        Instance.Play(new Color(0.02f, 0.02f, 0.05f, 0.82f), 1.2f, 2.5f, 1.8f);
    }

    public static void LilWindow()
    {
        Instance.Play(new Color(1f, 0.86f, 0.45f, 0.55f), 0.35f, 0.6f, 2.2f);
    }

    private static LilMoments Instance
    {
        get
        {
            if(instance == null)
            {
                Canvas canvas = SegUIKit.CreateCanvas("Lil Moments Canvas", 140);
                instance = canvas.gameObject.AddComponent<LilMoments>();
                RectTransform rect = SegUIKit.Rect("Overlay", canvas.transform);
                SegUIKit.Stretch(rect);
                instance.overlay = rect.gameObject.AddComponent<Image>();
                instance.overlay.raycastTarget = false;
                instance.overlay.color = Color.clear;
            }
            return instance;
        }
    }

    private void Play(Color color, float fadeIn, float hold, float fadeOut)
    {
        if(running != null) StopCoroutine(running);
        running = StartCoroutine(Run(color, fadeIn, hold, fadeOut));
    }

    private IEnumerator Run(Color color, float fadeIn, float hold, float fadeOut)
    {
        Color clear = new Color(color.r, color.g, color.b, 0f);
        for(float t = 0f; t < fadeIn; t += Time.unscaledDeltaTime)
        {
            overlay.color = Color.Lerp(clear, color, t / fadeIn);
            yield return null;
        }
        overlay.color = color;
        yield return new WaitForSecondsRealtime(hold);
        for(float t = 0f; t < fadeOut; t += Time.unscaledDeltaTime)
        {
            overlay.color = Color.Lerp(color, clear, t / fadeOut);
            yield return null;
        }
        overlay.color = Color.clear;
        running = null;
    }
}
