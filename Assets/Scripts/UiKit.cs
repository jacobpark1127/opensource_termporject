using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 차분한 다크 차콜 톤의 9-slice 스프라이트, 2x 슈퍼샘플링 고선명 텍스트, 원형 아이콘, 툴팁 유틸리티.
public static class UiKit
{
    public const int TextSuperScale = 2;

    // Neutral dark charcoal studio palette + 1 restrained steel-cobalt accent
    public static readonly Color Backdrop = new Color(.082f, .090f, .102f, 1f);
    public static readonly Color PanelBg = new Color(.114f, .125f, .145f, 1f);
    public static readonly Color FooterBg = new Color(.082f, .090f, .106f, 1f);
    public static readonly Color FooterBorder = new Color(.275f, .310f, .365f, 1f);
    public static readonly Color CardBg = new Color(.145f, .161f, .188f, 1f);
    public static readonly Color CardInset = new Color(.086f, .096f, .114f, 1f);
    public static readonly Color CardBorder = new Color(.216f, .243f, .286f, .85f);
    public static readonly Color Divider = new Color(.196f, .220f, .259f, .92f);

    public static readonly Color Ink = new Color(.929f, .941f, .961f, 1f);
    public static readonly Color Muted = new Color(.624f, .659f, .718f, 1f);
    public static readonly Color Subtle = new Color(.443f, .478f, .537f, 1f);

    public static readonly Color ButtonBg = new Color(.180f, .200f, .235f, 1f);
    public static readonly Color ButtonHover = new Color(.231f, .255f, .298f, 1f);
    public static readonly Color ButtonPress = new Color(.141f, .157f, .184f, 1f);

    public static readonly Color Accent = new Color(.275f, .498f, .824f, 1f);
    public static readonly Color AccentHover = new Color(.349f, .569f, .886f, 1f);
    public static readonly Color AccentPress = new Color(.216f, .404f, .690f, 1f);
    public static readonly Color BlueAccent = Accent;
    public static readonly Color BlueHover = AccentHover;

    public static readonly Color Success = new Color(.204f, .600f, .420f, 1f);
    public static readonly Color Danger = new Color(.780f, .302f, .302f, 1f);
    public static readonly Color Warning = new Color(.792f, .518f, .196f, 1f);

    public static readonly Color InputBg = new Color(.078f, .086f, .102f, 1f);
    public static readonly Color InputBorder = new Color(.235f, .263f, .310f, .92f);
    public static readonly Color HudGlass = new Color(.102f, .114f, .133f, .94f);
    public static readonly Color HelpBg = new Color(.212f, .239f, .282f, 1f);
    public static readonly Color HelpHover = Accent;

    static Sprite panelSprite, pillSprite, borderSprite, glowBorderSprite, pillBorderSprite, circleSprite, trophySprite, fullscreenEnterSprite, fullscreenExitSprite;

    public static Sprite PanelSprite => panelSprite != null ? panelSprite : (panelSprite = CreateRoundedSprite(64, 7, 0f, false));
    public static Sprite PillSprite => pillSprite != null ? pillSprite : (pillSprite = CreateRoundedSprite(64, 9, 0f, false));
    public static Sprite BorderSprite => borderSprite != null ? borderSprite : (borderSprite = CreateRoundedSprite(64, 7, 1.25f, true));
    public static Sprite GlowBorderSprite => glowBorderSprite != null ? glowBorderSprite : (glowBorderSprite = CreateRoundedSprite(64, 7, 2.6f, true));
    public static Sprite PillBorderSprite => pillBorderSprite != null ? pillBorderSprite : (pillBorderSprite = CreateRoundedSprite(64, 9, 1.25f, true));
    public static Sprite CircleSprite => circleSprite != null ? circleSprite : (circleSprite = CreateCircleSprite(64));
    public static Sprite TrophySprite => trophySprite != null ? trophySprite : (trophySprite = CreateTrophySprite(64));
    public static Sprite FullscreenEnterSprite => fullscreenEnterSprite != null ? fullscreenEnterSprite : (fullscreenEnterSprite = CreateFullscreenSprite(64, expand: true));
    public static Sprite FullscreenExitSprite => fullscreenExitSprite != null ? fullscreenExitSprite : (fullscreenExitSprite = CreateFullscreenSprite(64, expand: false));

    static Sprite CreateRoundedSprite(int size, int radius, float thickness, bool hollow)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        float half = size * .5f;
        float inner = half - radius;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float px = Mathf.Abs(x + .5f - half) - inner;
            float py = Mathf.Abs(y + .5f - half) - inner;
            float ox = Mathf.Max(px, 0f), oy = Mathf.Max(py, 0f);
            float dist = Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(px, py), 0f) - radius;
            float alpha;
            if (!hollow)
            {
                alpha = Mathf.Clamp01(.5f - dist);
            }
            else
            {
                float outer = Mathf.Clamp01(.5f - dist);
                float hole = Mathf.Clamp01(.5f - (dist + thickness));
                alpha = Mathf.Clamp01(outer - hole);
            }
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        int b = Mathf.Min(radius + 2, size / 2 - 2);
        var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        sp.hideFlags = HideFlags.HideAndDontSave;
        return sp;
    }

    static Sprite CreateCircleSprite(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        float center = size * .5f;
        float radius = center - 1.5f;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = x + .5f - center, dy = y + .5f - center;
            float dist = Mathf.Sqrt(dx * dx + dy * dy) - radius;
            float alpha = Mathf.Clamp01(.5f - dist);
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100f);
        sp.hideFlags = HideFlags.HideAndDontSave;
        return sp;
    }

    // 안티앨리어싱된 고해상도 절차적 트로피 아이콘 스프라이트(우측 상단 리더보드 버튼용)
    static Sprite CreateTrophySprite(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        var pixels = new Color32[size * size];

        static float SdBox(float x, float y, float cx, float cy, float hw, float hh, float r)
        {
            float dx = Mathf.Abs(x - cx) - (hw - r);
            float dy = Mathf.Abs(y - cy) - (hh - r);
            float ox = Mathf.Max(dx, 0f), oy = Mathf.Max(dy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(dx, dy), 0f) - r;
        }

        static float SdEllipseRing(float x, float y, float cx, float cy, float rx, float ry, float halfThick)
        {
            float nx = (x - cx) / rx;
            float ny = (y - cy) / ry;
            float len = Mathf.Sqrt(nx * nx + ny * ny);
            float approxDist = (len - 1f) * Mathf.Min(rx, ry);
            return Mathf.Abs(approxDist) - halfThick;
        }

        for (int py = 0; py < size; py++)
        for (int px = 0; px < size; px++)
        {
            // 정규화 좌표 [-1, 1] (y=+1 위쪽, y=-1 아래쪽)
            float x = ((px + .5f) / size) * 2f - 1f;
            float y = ((py + .5f) / size) * 2f - 1f;
            float ax = Mathf.Abs(x);

            // 1. 컵 본체 (위쪽이 넓고 아래쪽으로 둥글게 좁아지는 형태)
            float cupHalfW = Mathf.Lerp(0.18f, 0.46f, Mathf.Clamp01((y + 0.16f) / 0.86f));
            float cupDist = SdBox(x, y, 0f, 0.30f, cupHalfW, 0.44f, 0.14f);
            // 상단 림(테두리 강조)
            float rimDist = SdBox(x, y, 0f, 0.72f, 0.50f, 0.06f, 0.03f);

            // 2. 좌우 대칭 손잡이 고리 (컵 바깥쪽 영역만 유지)
            float handleOuter = SdEllipseRing(ax, y, 0.45f, 0.42f, 0.27f, 0.22f, 0.055f);
            if (ax < 0.36f) handleOuter = 1f;

            // 3. 목(기둥) + 받침대
            float stemDist = SdBox(x, y, 0f, -0.30f, 0.11f, 0.22f, 0.03f);
            float collarDist = SdBox(x, y, 0f, -0.50f, 0.28f, 0.07f, 0.03f);
            float baseDist = SdBox(x, y, 0f, -0.68f, 0.44f, 0.11f, 0.04f);

            float d = Mathf.Min(cupDist, rimDist);
            d = Mathf.Min(d, handleOuter);
            d = Mathf.Min(d, stemDist);
            d = Mathf.Min(d, collarDist);
            d = Mathf.Min(d, baseDist);

            float aa = 2.0f / size;
            float alpha = Mathf.Clamp01((aa * .65f - d) / (aa * 1.3f));
            pixels[py * size + px] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100f);
        sp.hideFlags = HideFlags.HideAndDontSave;
        return sp;
    }

    // 안티앨리어싱된 고해상도 절차적 전체화면 / 창 복원 아이콘 스프라이트(우측 상단 디스플레이 전환 버튼용)
    static Sprite CreateFullscreenSprite(int size, bool expand)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        var pixels = new Color32[size * size];

        static float SdRoundBox(float x, float y, float cx, float cy, float hw, float hh, float r)
        {
            float dx = Mathf.Abs(x - cx) - (hw - r);
            float dy = Mathf.Abs(y - cy) - (hh - r);
            float ox = Mathf.Max(dx, 0f), oy = Mathf.Max(dy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(dx, dy), 0f) - r;
        }

        for (int py = 0; py < size; py++)
        for (int px = 0; px < size; px++)
        {
            // 4방 대칭 정규화 좌표 [0, 1]
            float ax = Mathf.Abs(((px + .5f) / size) * 2f - 1f);
            float ay = Mathf.Abs(((py + .5f) / size) * 2f - 1f);

            float hBar, vBar;
            if (expand)
            {
                // 바깥쪽 4개 모서리 브래킷 (전체화면 전환)
                hBar = SdRoundBox(ax, ay, 0.45f, 0.615f, 0.23f, 0.068f, 0.025f);
                vBar = SdRoundBox(ax, ay, 0.615f, 0.45f, 0.068f, 0.23f, 0.025f);
            }
            else
            {
                // 안쪽을 향하는 4개 모서리 브래킷 (창 모드 복원)
                hBar = SdRoundBox(ax, ay, 0.45f, 0.285f, 0.23f, 0.068f, 0.025f);
                vBar = SdRoundBox(ax, ay, 0.285f, 0.45f, 0.068f, 0.23f, 0.025f);
            }

            float d = Mathf.Min(hBar, vBar);
            float aa = 2.0f / size;
            float alpha = Mathf.Clamp01((aa * .65f - d) / (aa * 1.3f));
            pixels[py * size + px] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100f);
        sp.hideFlags = HideFlags.HideAndDontSave;
        return sp;
    }

    // 2배 해상도로 동적 글꼴을 래스터화하고 0.5배 스케일로 선명하게 다운샘플링하는 고해상도 텍스트 생성기.
    public static Text CreateCrispText(Transform parent, Font font, string value, int size, float fixedHeight,
        Color color, TextAnchor alignment = TextAnchor.MiddleLeft, bool bold = false,
        bool fillParent = false, float flexibleWidth = -1f, float lineSpacing = 1.15f, bool autoWidth = false,
        float horizontalPadding = 0f)
    {
        var hostGo = new GameObject("TextHost", typeof(RectTransform));
        var host = (RectTransform)hostGo.transform;
        host.SetParent(parent, false);
        if (fillParent)
        {
            host.anchorMin = Vector2.zero;
            host.anchorMax = Vector2.one;
            host.offsetMin = new Vector2(horizontalPadding, 0f);
            host.offsetMax = new Vector2(-horizontalPadding, 0f);
        }

        var textGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
        var textRect = (RectTransform)textGo.transform;
        textRect.SetParent(host, false);
        // 부모 영역을 2배 크기로 확장하고 0.5배 축소해 부모와 1:1 정확히 일치하는 2x SSAA 텍스트 영역을 만든다.
        textRect.anchorMin = new Vector2(-.5f, -.5f);
        textRect.anchorMax = new Vector2(1.5f, 1.5f);
        textRect.pivot = new Vector2(.5f, .5f);
        textRect.offsetMin = textRect.offsetMax = Vector2.zero;
        textRect.localScale = new Vector3(1f / TextSuperScale, 1f / TextSuperScale, 1f);

        var text = textGo.GetComponent<Text>();
        text.font = font;
        text.fontSize = Mathf.Max(8, size * TextSuperScale);
        text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        text.color = color;
        text.alignment = alignment;
        text.lineSpacing = lineSpacing;
        text.supportRichText = false;
        text.raycastTarget = false;
        text.horizontalOverflow = autoWidth ? HorizontalWrapMode.Overflow : HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.text = value;

        if (!fillParent)
        {
            var layout = hostGo.AddComponent<CrispTextLayout>();
            layout.Initialize(text, fixedHeight, flexibleWidth, TextSuperScale, autoWidth);
        }

        return text;
    }

    public static Image ApplyRounded(GameObject obj, Color color, bool pill = false)
    {
        var img = obj.GetComponent<Image>() ?? obj.AddComponent<Image>();
        img.sprite = pill ? PillSprite : PanelSprite;
        img.type = Image.Type.Sliced;
        img.color = color;
        return img;
    }

    public static Image AddBorder(RectTransform parent, Color color, bool pill = false)
    {
        var go = new GameObject("Border", typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        var le = go.AddComponent<LayoutElement>();
        le.ignoreLayout = true;
        var img = go.GetComponent<Image>();
        img.sprite = pill ? PillBorderSprite : BorderSprite;
        img.type = Image.Type.Sliced;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    public static void StyleButton(Button btn, bool activeOrPrimary, bool blue = false, Color? customBase = null)
    {
        Color normal = customBase ?? (activeOrPrimary ? Accent : ButtonBg);
        Color hover = customBase.HasValue
            ? Color.Lerp(customBase.Value, Color.white, .14f)
            : (activeOrPrimary ? AccentHover : ButtonHover);
        Color press = customBase.HasValue
            ? Color.Lerp(customBase.Value, Color.black, .18f)
            : (activeOrPrimary ? AccentPress : ButtonPress);
        Color disabled = new Color(normal.r * .50f, normal.g * .50f, normal.b * .50f, .55f);

        if (btn.image != null)
        {
            btn.image.color = Color.white;
            btn.image.canvasRenderer.SetColor(normal);
        }
        btn.transition = Selectable.Transition.ColorTint;
        btn.colors = new ColorBlock
        {
            normalColor = normal,
            highlightedColor = hover,
            pressedColor = press,
            selectedColor = normal,
            disabledColor = disabled,
            colorMultiplier = 1f,
            fadeDuration = .04f
        };
    }

    public static void AddDivider(RectTransform parent, float height = 1f)
    {
        var go = new GameObject("Divider", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        go.GetComponent<Image>().color = Divider;
        go.GetComponent<Image>().raycastTarget = false;
        var le = go.GetComponent<LayoutElement>();
        le.preferredHeight = height;
        le.minHeight = height;
        le.flexibleHeight = 0f;
    }

    public static void AddSpacer(RectTransform parent, float height)
    {
        var go = new GameObject("Spacer", typeof(RectTransform), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        var le = go.GetComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = height;
        le.flexibleHeight = 0f;
    }

    public static ProgressBar CreateProgressBar(RectTransform parent, float height = 7f)
    {
        var trackGo = new GameObject("ProgressTrack", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        var track = (RectTransform)trackGo.transform;
        track.SetParent(parent, false);
        ApplyRounded(trackGo, CardInset, true);
        trackGo.GetComponent<Image>().raycastTarget = false;
        var le = trackGo.GetComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = height;
        le.flexibleHeight = 0f;

        var fillGo = new GameObject("ProgressFill", typeof(RectTransform), typeof(Image));
        var fill = (RectTransform)fillGo.transform;
        fill.SetParent(track, false);
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = new Vector2(0f, 1f);
        fill.offsetMin = fill.offsetMax = Vector2.zero;
        var fillImg = ApplyRounded(fillGo, Accent, true);
        fillImg.raycastTarget = false;
        AddBorder(track, CardBorder, true);
        return new ProgressBar(track, fill, fillImg);
    }

    public sealed class ProgressBar
    {
        public readonly RectTransform Track;
        readonly RectTransform fill;
        readonly Image fillImage;

        public ProgressBar(RectTransform track, RectTransform fill, Image fillImage)
        {
            Track = track;
            this.fill = fill;
            this.fillImage = fillImage;
        }

        public void Set(float normalized, Color? color = null)
        {
            float v = Mathf.Clamp01(normalized);
            fill.anchorMax = new Vector2(v, 1f);
            fill.gameObject.SetActive(v > .001f);
            if (color.HasValue) fillImage.color = color.Value;
        }
    }
}

// 2x 슈퍼샘플링된 자식 Text의 줄바꿈 높이를 부모 LayoutGroup/ContentSizeFitter에 정확히 보고한다.
public sealed class CrispTextLayout : MonoBehaviour, ILayoutElement
{
    Text target;
    RectTransform hostRect;
    float fixedHeight;
    float flexWidth = -1f;
    int superScale = 2;
    bool autoWidth;
    float computedWidth;
    float computedHeight;

    public float minWidth => autoWidth ? computedWidth : 0f;
    public float preferredWidth => autoWidth ? computedWidth : -1f;
    public float maxWidth => -1f;
    public float flexibleWidth => flexWidth;
    public float minHeight => fixedHeight > 0f ? fixedHeight : computedHeight;
    public float preferredHeight => fixedHeight > 0f ? fixedHeight : computedHeight;
    public float maxHeight => -1f;
    public float flexibleHeight => 0f;
    public int layoutPriority => 1;

    public void Initialize(Text text, float fixedHeight, float flexibleWidth, int superScale, bool autoWidth = false)
    {
        target = text;
        hostRect = (RectTransform)transform;
        this.fixedHeight = fixedHeight;
        flexWidth = flexibleWidth;
        this.superScale = Mathf.Max(1, superScale);
        this.autoWidth = autoWidth;
        if (target != null)
            target.RegisterDirtyLayoutCallback(OnTargetDirty);
    }

    void OnDestroy()
    {
        if (target != null)
            target.UnregisterDirtyLayoutCallback(OnTargetDirty);
    }

    void OnTargetDirty()
    {
        if (hostRect != null)
        {
            LayoutRebuilder.MarkLayoutForRebuild(hostRect);
            if (hostRect.parent is RectTransform parentRect)
                LayoutRebuilder.MarkLayoutForRebuild(parentRect);
        }
    }

    public void CalculateLayoutInputHorizontal()
    {
        if (!autoWidth)
        {
            computedWidth = 0f;
            return;
        }
        if (target == null || string.IsNullOrEmpty(target.text))
        {
            computedWidth = 0f;
            return;
        }
        var settings = target.GetGenerationSettings(Vector2.zero);
        float ppu = Mathf.Max(.01f, target.pixelsPerUnit);
        computedWidth = Mathf.Ceil(target.cachedTextGeneratorForLayout.GetPreferredWidth(target.text, settings) / (ppu * superScale)) + 2f;
    }

    public void CalculateLayoutInputVertical()
    {
        if (fixedHeight > 0f)
        {
            computedHeight = fixedHeight;
            return;
        }
        if (target == null || hostRect == null)
        {
            computedHeight = 0f;
            return;
        }
        if (string.IsNullOrEmpty(target.text))
        {
            computedHeight = 0f;
            return;
        }
        float width = hostRect.rect.width;
        if (width < 4f)
        {
            var parentRect = hostRect.parent as RectTransform;
            width = parentRect != null && parentRect.rect.width > 8f ? parentRect.rect.width - 24f : 300f;
        }
        var settings = target.GetGenerationSettings(new Vector2(width * superScale, 0f));
        float ppu = Mathf.Max(.01f, target.pixelsPerUnit);
        computedHeight = Mathf.Ceil(target.cachedTextGeneratorForLayout.GetPreferredHeight(target.text, settings) / (ppu * superScale)) + 2f;
    }
}

// 마우스 호버 시 화면 가장자리 잘림 없이 최상단에 플로팅 툴팁을 표시하는 컴포넌트.
public sealed class TooltipController : MonoBehaviour
{
    RectTransform canvasRect, boxRect;
    Text titleText, bodyText;
    Canvas rootCanvas;

    public bool IsVisible => boxRect != null && boxRect.gameObject.activeSelf;
    public string CurrentTitle => titleText != null ? titleText.text : "";
    public RectTransform BoxRect => boxRect;

    public void Initialize(RectTransform canvasRoot, Font font)
    {
        canvasRect = canvasRoot;
        rootCanvas = canvasRoot.GetComponent<Canvas>();

        var go = new GameObject("FloatingTooltip", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        boxRect = (RectTransform)go.transform;
        boxRect.SetParent(canvasRoot, false);
        boxRect.anchorMin = boxRect.anchorMax = new Vector2(.5f, .5f);
        boxRect.pivot = new Vector2(0f, 1f);
        boxRect.sizeDelta = new Vector2(320f, 80f);

        var bg = UiKit.ApplyRounded(go, new Color(.095f, .106f, .125f, .98f));
        bg.raycastTarget = false;
        UiKit.AddBorder(boxRect, UiKit.CardBorder);

        var vlg = go.GetComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(14, 14, 11, 12);
        vlg.spacing = 5;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        var csf = go.GetComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        titleText = UiKit.CreateCrispText(boxRect, font, "", 13, 0f, UiKit.Ink, TextAnchor.UpperLeft, bold: true);
        bodyText = UiKit.CreateCrispText(boxRect, font, "", 12, 0f, UiKit.Muted, TextAnchor.UpperLeft, bold: false, lineSpacing: 1.25f);

        boxRect.gameObject.SetActive(false);
    }

    public void Show(string title, string body, RectTransform anchor, bool preferBelow = false)
    {
        if (boxRect == null || canvasRect == null || anchor == null) return;
        var cr = canvasRect.rect;
        const float pad = 12f;
        const float gap = 10f;

        float maxBoxWidth = Mathf.Clamp(cr.width - pad * 2f, 180f, 320f);
        boxRect.sizeDelta = new Vector2(maxBoxWidth, boxRect.sizeDelta.y);
        titleText.text = title;
        bodyText.text = body;
        boxRect.gameObject.SetActive(true);
        boxRect.SetAsLastSibling();
        LayoutRebuilder.ForceRebuildLayoutImmediate(boxRect);
        LayoutRebuilder.ForceRebuildLayoutImmediate(boxRect);

        // 트리거 요소의 4개 꼭짓점을 캔버스 로컬 좌표로 변환해 정확한 화면 사각형을 구한다.
        Vector3[] corners = new Vector3[4];
        anchor.GetWorldCorners(corners);
        Camera cam = rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? rootCanvas.worldCamera : null;
        float aMinX = float.MaxValue, aMaxX = float.MinValue;
        float aMinY = float.MaxValue, aMaxY = float.MinValue;
        for (int i = 0; i < 4; i++)
        {
            Vector2 screenPt = RectTransformUtility.WorldToScreenPoint(cam, corners[i]);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPt, cam, out Vector2 lp);
            if (lp.x < aMinX) aMinX = lp.x;
            if (lp.x > aMaxX) aMaxX = lp.x;
            if (lp.y < aMinY) aMinY = lp.y;
            if (lp.y > aMaxY) aMaxY = lp.y;
        }

        float width = boxRect.rect.width > 10f ? boxRect.rect.width : maxBoxWidth;
        float height = boxRect.rect.height > 10f ? boxRect.rect.height : 84f;

        float minX = cr.xMin + pad;
        float maxX = Mathf.Max(minX, cr.xMax - width - pad);
        float minY = cr.yMin + height + pad;
        float maxY = Mathf.Max(minY, cr.yMax - pad);

        float rightSpace = (cr.xMax - pad) - (aMaxX + gap);
        float leftSpace = (aMinX - gap) - (cr.xMin + pad);
        float belowSpace = (aMinY - gap) - (cr.yMin + pad);
        float aboveSpace = (cr.yMax - pad) - (aMaxY + gap);

        float x, y;
        if (preferBelow && belowSpace >= height)
        {
            // 상단 우측 버튼 행(전체화면·트로피 등)용: 버튼 행 아래쪽에 여백을 두고 우측 정렬해 인접 버튼과 겹치지 않게 배치
            x = Mathf.Clamp(aMaxX - width, minX, maxX);
            y = aMinY - gap;
        }
        else if (rightSpace >= width)
        {
            // 오른쪽 공간 충분: 트리거 오른쪽에 여백을 두고 배치 (상단/하단 경계 시 세로 클램프해도 트리거와 겹치지 않음)
            x = aMaxX + gap;
            y = Mathf.Clamp(aMaxY + 4f, minY, maxY);
        }
        else if (leftSpace >= width)
        {
            // 오른쪽 공간 부족(예: 우측 상단 버튼): 트리거 왼쪽으로 자동 반전 배치
            x = aMinX - gap - width;
            y = Mathf.Clamp(aMaxY + 4f, minY, maxY);
        }
        else if (belowSpace >= height)
        {
            // 좌우 모두 좁고 아래 공간 충분: 트리거 아래쪽으로 자동 반전 배치
            x = Mathf.Clamp(aMinX, minX, maxX);
            y = aMinY - gap;
        }
        else if (aboveSpace >= height)
        {
            // 아래 공간도 부족하면 트리거 위쪽에 배치
            x = Mathf.Clamp(aMinX, minX, maxX);
            y = aMaxY + gap + height;
        }
        else
        {
            // 극도로 좁은 화면 예외 처리: 가장 여유가 큰 방향으로 배치
            if (belowSpace >= aboveSpace)
            {
                x = Mathf.Clamp(aMinX, minX, maxX);
                y = Mathf.Clamp(aMinY - gap, minY, maxY);
            }
            else
            {
                x = Mathf.Clamp(aMinX, minX, maxX);
                y = Mathf.Clamp(aMaxY + gap + height, minY, maxY);
            }
        }

        boxRect.anchoredPosition = new Vector2(x, y);
    }

    public void Hide()
    {
        if (boxRect != null) boxRect.gameObject.SetActive(false);
    }
}

public sealed class TooltipTrigger : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    TooltipController controller;
    string title, body;
    Image badgeImage;
    Func<bool> shouldShow;
    bool preferBelow;

    public string Title => title;
    public string Body => body;

    public void Bind(TooltipController controller, string title, string body, Image badgeImage, Func<bool> shouldShow = null, bool preferBelow = false)
    {
        this.controller = controller;
        this.title = title;
        this.body = body;
        this.badgeImage = badgeImage;
        this.shouldShow = shouldShow;
        this.preferBelow = preferBelow;
    }

    public void SetContent(string title, string body)
    {
        this.title = title;
        this.body = body;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (shouldShow != null && !shouldShow())
        {
            controller?.Hide();
            return;
        }
        if (badgeImage != null) badgeImage.color = UiKit.HelpHover;
        controller?.Show(title, body, (RectTransform)transform, preferBelow);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (badgeImage != null) badgeImage.color = UiKit.HelpBg;
        controller?.Hide();
    }

    void OnDisable()
    {
        if (badgeImage != null) badgeImage.color = UiKit.HelpBg;
        controller?.Hide();
    }
}
