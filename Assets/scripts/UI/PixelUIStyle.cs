using UnityEngine;
using UnityEngine.UI;

public enum PixelBox { Panel, Button, Inset }

/// <summary>
/// The game's UI look, taken from the dialogue boxes (PixelDialogueUISetup): 9-sliced 8x8 pixel boxes from
/// Assets/UI/Pixel Boxes, tinted grey, drawn at <see cref="pixelScale"/> screen pixels per texel, with white VCR
/// text. Code-built UI (SegUIKit, prompts, notices) styles itself through this, so changing the asset at
/// Resources/PixelUIStyle restyles all of it.
/// </summary>
[CreateAssetMenu(menuName = "Lil Windows/Pixel UI Style", fileName = "PixelUIStyle")]
public class PixelUIStyle : ScriptableObject
{
    public const string ResourcePath = "PixelUIStyle";

    public Sprite panel;
    public Sprite button;
    public Sprite inset;
    [Tooltip("Screen pixels (at the 1920x1080 reference resolution) per box texel. The dialogue UI uses 3.")]
    public float pixelScale = 3f;

    private static PixelUIStyle cached;

    public static PixelUIStyle Current
    {
        get
        {
            if(cached == null) cached = Resources.Load<PixelUIStyle>(ResourcePath);
            return cached;
        }
    }

    public Sprite Get(PixelBox box)
    {
        return box == PixelBox.Button ? button : box == PixelBox.Inset ? inset : panel;
    }

    /// <summary>
    /// Gives <paramref name="image"/> the pixel box look. The slice scale accounts for the image's scale relative to
    /// its canvas, so a scaled-up element (e.g. the key prompts) still shows the same pixel size as the dialogue.
    /// Leaves the image as a flat color if the style asset is missing.
    /// </summary>
    public static void Apply(Image image, PixelBox box, Color tint)
    {
        image.color = tint;
        PixelUIStyle style = Current;
        if(style == null || style.Get(box) == null) return;
        image.sprite = style.Get(box);
        image.type = Image.Type.Sliced;
        image.fillCenter = true;
        image.preserveAspect = false;

        float relativeScale = 1f;
        Canvas canvas = image.canvas;
        if(canvas != null && canvas.transform.lossyScale.x > 0f)
        {
            relativeScale = image.transform.lossyScale.x / canvas.transform.lossyScale.x;
        }
        //a border texel spans 1/multiplier local units (sprite and canvas are both 100 px/unit), i.e.
        //relativeScale/multiplier canvas units; solve for pixelScale canvas units per texel
        image.pixelsPerUnitMultiplier = relativeScale / Mathf.Max(0.01f, style.pixelScale);
    }
}
