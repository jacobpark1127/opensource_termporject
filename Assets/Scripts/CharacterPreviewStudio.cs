using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// 캐릭터 선택창용 격리된 3D 프리뷰 스튜디오(전용 RenderTexture · 카메라 · 조명 · 실시간 Y축 회전).
public sealed class CharacterPreviewStudio : MonoBehaviour
{
    const float BaseSpinSpeed = 34f;
    const float HoverSpinSpeed = 58f;
    static readonly Vector3 StudioOrigin = new Vector3(0f, -260f, 0f);
    static readonly Color StudioBackdrop = new Color(.102f, .112f, .130f, 1f);

    readonly List<UnityEngine.Object> ownedAssets = new List<UnityEngine.Object>();
    GameObject studioRoot;
    Transform technyongPivot, humanPivot;
    RenderTexture technyongRt, humanRt;
    CharacterKind? hoveredKind;
    bool active;

    public RenderTexture TechnyongTexture => technyongRt;
    public RenderTexture HumanTexture => humanRt;
    public bool IsActive => active;

    public void Initialize(GameObject technyongPrefab)
    {
        if (studioRoot != null) return;

        technyongRt = CreatePreviewTexture("TechnyongPreviewRT");
        humanRt = CreatePreviewTexture("HumanPreviewRT");

        studioRoot = new GameObject("CharacterPreviewStudioRoot");
        studioRoot.transform.position = StudioOrigin;

        technyongPivot = BuildBooth(
            "TechnyongBooth",
            new Vector3(-40f, 0f, 0f),
            CharacterKind.Technyong,
            technyongPrefab,
            technyongRt,
            camPos: new Vector3(0f, .54f, 2.02f),
            lookAt: new Vector3(0f, .42f, 0f),
            pedestalRadius: .40f,
            startYaw: 18f);

        humanPivot = BuildBooth(
            "HumanBooth",
            new Vector3(40f, 0f, 0f),
            CharacterKind.Human,
            null,
            humanRt,
            camPos: new Vector3(0f, .86f, 3.12f),
            lookAt: new Vector3(0f, .70f, 0f),
            pedestalRadius: .44f,
            startYaw: -18f);

        SetActive(false);
    }

    RenderTexture CreatePreviewTexture(string rtName)
    {
        var rt = new RenderTexture(512, 608, 24, RenderTextureFormat.ARGB32)
        {
            name = rtName,
            antiAliasing = 4,
            filterMode = FilterMode.Bilinear,
            useMipMap = false
        };
        rt.Create();
        return rt;
    }

    Transform BuildBooth(string name, Vector3 localOffset, CharacterKind kind, GameObject technyongPrefab,
        RenderTexture target, Vector3 camPos, Vector3 lookAt, float pedestalRadius, float startYaw)
    {
        var booth = new GameObject(name);
        booth.transform.SetParent(studioRoot.transform, false);
        booth.transform.localPosition = localOffset;

        // 바닥 원형 스탠드(캐릭터 접지감과 입체감 제공)
        var stand = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        stand.name = "Pedestal";
        stand.transform.SetParent(booth.transform, false);
        stand.transform.localPosition = new Vector3(0f, -.022f, 0f);
        stand.transform.localScale = new Vector3(pedestalRadius * 2f, .022f, pedestalRadius * 2f);
        var col = stand.GetComponent<Collider>();
        if (col != null) Destroy(col);
        var standMat = TechnyongCharacter.CreateLitMaterial(new Color(.165f, .184f, .216f), null, .25f);
        ownedAssets.Add(standMat);
        stand.GetComponent<Renderer>().sharedMaterial = standMat;

        var pivot = new GameObject("ModelPivot").transform;
        pivot.SetParent(booth.transform, false);
        pivot.localPosition = Vector3.zero;
        pivot.localRotation = Quaternion.Euler(0f, startYaw, 0f);
        TechnyongCharacter.CreateAvatar(kind, technyongPrefab, pivot);

        // 격리된 국소 포인트 라이트 3점 조명(메인 씬에 영향 없음)
        float scale = kind == CharacterKind.Human ? 1.45f : 1f;
        AddPointLight(booth.transform, "KeyLight", new Vector3(1.5f, 2.2f, 2.1f) * scale,
            new Color(1f, .98f, .95f), 26f * scale, 12f * scale);
        AddPointLight(booth.transform, "FillLight", new Vector3(-1.8f, 1.3f, 1.6f) * scale,
            new Color(.76f, .86f, 1f), 11f * scale, 12f * scale);
        AddPointLight(booth.transform, "RimLight", new Vector3(-0.6f, 1.9f, -2.0f) * scale,
            new Color(.68f, .82f, 1f), 14f * scale, 12f * scale);

        var camGo = new GameObject("PreviewCamera", typeof(Camera));
        camGo.transform.SetParent(booth.transform, false);
        camGo.transform.localPosition = camPos;
        camGo.transform.LookAt(booth.transform.TransformPoint(lookAt), Vector3.up);

        var cam = camGo.GetComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = StudioBackdrop;
        cam.fieldOfView = 29f;
        cam.nearClipPlane = .05f;
        cam.farClipPlane = 24f;
        cam.depth = -20;
        cam.targetTexture = target;

        var urp = cam.GetUniversalAdditionalCameraData();
        urp.renderShadows = false;
        urp.antialiasing = AntialiasingMode.None;

        return pivot;
    }

    static void AddPointLight(Transform parent, string name, Vector3 localPos, Color color, float intensity, float range)
    {
        var go = new GameObject(name, typeof(Light));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        var l = go.GetComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;
    }

    public void SetHovered(CharacterKind? kind) => hoveredKind = kind;

    public void SetActive(bool visible)
    {
        active = visible;
        if (!visible) hoveredKind = null;
        if (studioRoot != null) studioRoot.SetActive(visible);
    }

    void Update()
    {
        if (!active || studioRoot == null) return;
        float dt = Time.unscaledDeltaTime;
        if (technyongPivot != null)
        {
            float sp = hoveredKind == CharacterKind.Technyong ? HoverSpinSpeed : BaseSpinSpeed;
            technyongPivot.Rotate(0f, sp * dt, 0f, Space.Self);
        }
        if (humanPivot != null)
        {
            float sp = hoveredKind == CharacterKind.Human ? HoverSpinSpeed : BaseSpinSpeed;
            humanPivot.Rotate(0f, sp * dt, 0f, Space.Self);
        }
    }

    void OnDestroy()
    {
        if (technyongRt != null)
        {
            technyongRt.Release();
            Destroy(technyongRt);
            technyongRt = null;
        }
        if (humanRt != null)
        {
            humanRt.Release();
            Destroy(humanRt);
            humanRt = null;
        }
        foreach (var asset in ownedAssets)
            if (asset != null) Destroy(asset);
        ownedAssets.Clear();
        if (studioRoot != null)
        {
            Destroy(studioRoot);
            studioRoot = null;
        }
    }
}

// 캐릭터 선택 카드의 호버 테두리 반짝임(펄스 + 테두리 이동 광원)과 클릭 선택 연출을 담당한다.
public sealed class CharacterSelectCardFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    static Sprite glowOrbSprite;
    static Sprite GlowOrbSprite => glowOrbSprite != null ? glowOrbSprite : (glowOrbSprite = CreateSoftGlowSprite(64));

    CharacterKind kind;
    CharacterPreviewStudio studio;
    Image cardBg, glowBorder, flashOverlay, shimmerOrbA, shimmerOrbB;
    RectTransform cardRect, orbARect, orbBRect;
    Text labelText;
    Func<bool> canStartSelect;
    Action onSelectionStarted;
    Action<CharacterKind> onSelectionFinished;

    bool hovered, selecting;
    float hoverBlend, shimmerTime;
    Color normalBg, hoverBg, normalLabelColor;

    public bool IsHovered => hovered;
    public bool IsSelecting => selecting;
    public float GlowAlpha => glowBorder != null ? glowBorder.color.a : 0f;

    public void Initialize(CharacterKind kind, CharacterPreviewStudio studio, Image cardBg,
        Image glowBorder, Image flashOverlay, Text labelText,
        Func<bool> canStartSelect, Action onSelectionStarted, Action<CharacterKind> onSelectionFinished)
    {
        this.kind = kind;
        this.studio = studio;
        this.cardBg = cardBg;
        this.glowBorder = glowBorder;
        this.flashOverlay = flashOverlay;
        this.labelText = labelText;
        this.canStartSelect = canStartSelect;
        this.onSelectionStarted = onSelectionStarted;
        this.onSelectionFinished = onSelectionFinished;

        cardRect = (RectTransform)transform;
        normalBg = UiKit.CardBg;
        hoverBg = new Color(.176f, .198f, .235f, 1f);
        normalLabelColor = UiKit.Ink;

        // 테두리를 따라 부드럽게 흐르는 2개의 대칭 하이라이트 글로우 광원
        shimmerOrbA = CreateBorderOrb(cardRect, "ShimmerOrbA", out orbARect);
        shimmerOrbB = CreateBorderOrb(cardRect, "ShimmerOrbB", out orbBRect);
        ResetVisuals();
    }

    static Image CreateBorderOrb(RectTransform parent, string name, out RectTransform rt)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(.5f, .5f);
        rt.pivot = new Vector2(.5f, .5f);
        rt.sizeDelta = new Vector2(68f, 68f);
        go.GetComponent<LayoutElement>().ignoreLayout = true;
        var img = go.GetComponent<Image>();
        img.sprite = GlowOrbSprite;
        img.color = new Color(.65f, .84f, 1f, 0f);
        img.raycastTarget = false;
        return img;
    }

    static Sprite CreateSoftGlowSprite(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        float c = size * .5f;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = (x + .5f - c) / c;
            float dy = (y + .5f - c) / c;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            float a = Mathf.Pow(Mathf.Clamp01(1f - r), 2.4f);
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100f);
        sp.hideFlags = HideFlags.HideAndDontSave;
        return sp;
    }

    public void ResetVisuals()
    {
        StopAllCoroutines();
        hovered = selecting = false;
        hoverBlend = shimmerTime = 0f;
        if (cardRect != null) cardRect.localScale = Vector3.one;
        if (cardBg != null) cardBg.color = normalBg;
        if (glowBorder != null) glowBorder.color = new Color(.48f, .74f, 1f, 0f);
        if (flashOverlay != null) flashOverlay.color = new Color(.75f, .88f, 1f, 0f);
        if (shimmerOrbA != null) shimmerOrbA.color = new Color(.70f, .88f, 1f, 0f);
        if (shimmerOrbB != null) shimmerOrbB.color = new Color(.70f, .88f, 1f, 0f);
        if (labelText != null) labelText.color = normalLabelColor;
    }

    void OnEnable() => ResetVisuals();

    void OnDisable()
    {
        if (hovered) studio?.SetHovered(null);
        hovered = selecting = false;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (selecting) return;
        hovered = true;
        studio?.SetHovered(kind);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovered = false;
        if (!selecting) studio?.SetHovered(null);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData != null && eventData.button != PointerEventData.InputButton.Left) return;
        TriggerSelect();
    }

    public void TriggerSelect()
    {
        if (selecting || (canStartSelect != null && !canStartSelect())) return;
        selecting = true;
        onSelectionStarted?.Invoke();
        StartCoroutine(PlaySelectRoutine());
    }

    IEnumerator PlaySelectRoutine()
    {
        const float duration = .22f;
        float elapsed = 0f;
        float startScale = cardRect != null ? cardRect.localScale.x : 1f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            // 눌림(0~0.32) -> 탄성 반동(0.32~0.75) -> 부드러운 안착(0.75~1.0)
            float scale;
            if (t < .32f)
                scale = Mathf.Lerp(startScale, .965f, t / .32f);
            else if (t < .75f)
                scale = Mathf.Lerp(.965f, 1.038f, Mathf.SmoothStep(0f, 1f, (t - .32f) / .43f));
            else
                scale = Mathf.Lerp(1.038f, 1.012f, (t - .75f) / .25f);

            if (cardRect != null) cardRect.localScale = Vector3.one * scale;
            if (glowBorder != null)
                glowBorder.color = new Color(.64f, .86f, 1f, Mathf.Lerp(1f, .88f, t));
            if (flashOverlay != null)
            {
                float flashAlpha = t < .25f ? Mathf.Lerp(0f, .24f, t / .25f) : Mathf.Lerp(.24f, 0f, (t - .25f) / .75f);
                flashOverlay.color = new Color(.78f, .90f, 1f, flashAlpha);
            }
            if (cardBg != null) cardBg.color = Color.Lerp(hoverBg, new Color(.22f, .28f, .36f, 1f), 1f - t * .4f);
            yield return null;
        }

        selecting = false;
        studio?.SetHovered(null);
        onSelectionFinished?.Invoke(kind);
    }

    void Update()
    {
        if (selecting || cardRect == null) return;
        float dt = Time.unscaledDeltaTime;
        float target = hovered ? 1f : 0f;
        hoverBlend = Mathf.MoveTowards(hoverBlend, target, dt * 7.5f);

        float scale = Mathf.Lerp(1f, 1.026f, Mathf.SmoothStep(0f, 1f, hoverBlend));
        cardRect.localScale = Vector3.one * scale;

        if (cardBg != null) cardBg.color = Color.Lerp(normalBg, hoverBg, hoverBlend);
        if (labelText != null) labelText.color = Color.Lerp(normalLabelColor, Color.white, hoverBlend);

        if (hoverBlend > .005f)
        {
            shimmerTime += dt;
            float pulse = .68f + .32f * (.5f + .5f * Mathf.Sin(shimmerTime * 5.2f));
            Color borderTone = Color.Lerp(UiKit.AccentHover, new Color(.74f, .90f, 1f, 1f), .5f + .5f * Mathf.Sin(shimmerTime * 5.2f));
            if (glowBorder != null)
                glowBorder.color = new Color(borderTone.r, borderTone.g, borderTone.b, hoverBlend * pulse);

            // 테두리 둘레를 따라 흐르는 광원 하이라이트
            float w = cardRect.rect.width;
            float h = cardRect.rect.height;
            if (w > 20f && h > 20f)
            {
                float uA = Mathf.Repeat(shimmerTime * .42f, 1f);
                float uB = Mathf.Repeat(uA + .5f, 1f);
                if (orbARect != null) orbARect.anchoredPosition = PerimeterPoint(w, h, uA);
                if (orbBRect != null) orbBRect.anchoredPosition = PerimeterPoint(w, h, uB);
                float orbAlpha = hoverBlend * (.42f + .26f * (.5f + .5f * Mathf.Sin(shimmerTime * 6.4f)));
                if (shimmerOrbA != null) shimmerOrbA.color = new Color(.70f, .88f, 1f, orbAlpha);
                if (shimmerOrbB != null) shimmerOrbB.color = new Color(.70f, .88f, 1f, orbAlpha * .85f);
            }
        }
        else
        {
            if (glowBorder != null) glowBorder.color = new Color(.48f, .74f, 1f, 0f);
            if (shimmerOrbA != null) shimmerOrbA.color = new Color(.70f, .88f, 1f, 0f);
            if (shimmerOrbB != null) shimmerOrbB.color = new Color(.70f, .88f, 1f, 0f);
        }
    }

    static Vector2 PerimeterPoint(float width, float height, float t)
    {
        float hw = width * .5f;
        float hh = height * .5f;
        float perim = 2f * (width + height);
        float d = Mathf.Repeat(t, 1f) * perim;
        if (d < width) return new Vector2(-hw + d, hh);
        d -= width;
        if (d < height) return new Vector2(hw, hh - d);
        d -= height;
        if (d < width) return new Vector2(hw - d, -hh);
        d -= width;
        return new Vector2(-hw, -hh + d);
    }
}
