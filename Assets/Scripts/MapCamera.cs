using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

public sealed class MapCamera
{
    public const float PanelWidth = .305f;
    public const float MinZoom = .08f;
    public const float MaxZoom = 2.3f;
    const float DragThresholdPixels = 6f;

    readonly Camera camera;
    readonly UniversalAdditionalCameraData renderSettings;
    Vector3 defaultCenter, center;
    float mapWidth = 8f, mapDepth = 8f;
    float radius, zoom = 1f, yaw = -30f, pitch = 37f;
    bool topDown, fullScreen, rotating, leftDown, panning, hasClick;
    Vector2 leftDownPos, clickScreenPos;

    public Vector3 Center => center;
    public float Yaw => yaw;
    public float Pitch => pitch;
    public float Zoom => zoom;
    public bool FullScreen => fullScreen;

    public MapCamera(Camera camera)
    {
        this.camera = camera;
        renderSettings = camera.GetUniversalAdditionalCameraData();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.055f, .08f, .12f);
        camera.rect = new Rect(PanelWidth, 0f, 1f - PanelWidth, 1f);
        camera.fieldOfView = 42f;
        camera.nearClipPlane = .03f;
        camera.farClipPlane = 240f;
        camera.depth = 5;
    }

    public void SetFullScreen(bool full)
    {
        fullScreen = full;
        camera.rect = full ? new Rect(0f, 0f, 1f, 1f) : new Rect(PanelWidth, 0f, 1f - PanelWidth, 1f);
        Reposition();
    }

    public void Frame(int width, int depth)
    {
        mapWidth = width;
        mapDepth = depth;
        defaultCenter = new Vector3(width * .5f, 0f, depth * .5f);
        radius = Mathf.Sqrt(width * width + depth * depth) * .5f + .9f;
        Reset();
    }

    public void Reset()
    {
        center = defaultCenter;
        yaw = -30f;
        pitch = 37f;
        zoom = 1f;
        topDown = false;
        rotating = leftDown = panning = hasClick = false;
        renderSettings.renderShadows = true;
        Reposition();
    }

    public void ToggleTop()
    {
        topDown = !topDown;
        renderSettings.renderShadows = !topDown;
        Reposition();
    }

    public void Update(Mouse mouse, bool interactive, bool immediatePan = true)
    {
        hasClick = false;
        if (mouse == null)
        {
            rotating = leftDown = panning = false;
            Reposition();
            return;
        }

        Vector2 cursor = mouse.position.ReadValue();
        bool overMap = camera.pixelRect.Contains(cursor);

        // 우클릭 드래그: 오빗 회전
        if (!mouse.rightButton.isPressed || !interactive) rotating = false;
        else if (overMap && mouse.rightButton.wasPressedThisFrame) rotating = true;

        if (rotating)
        {
            Vector2 delta = mouse.delta.ReadValue();
            Orbit(delta);
        }

        // 좌클릭 드래그: 바닥 평면 평행 이동 / 짧은 좌클릭: 맵 편집·목적지 선택용 클릭 이벤트
        if (interactive && overMap && mouse.leftButton.wasPressedThisFrame)
        {
            leftDown = true;
            panning = immediatePan;
            leftDownPos = cursor;
        }
        else if (leftDown && mouse.leftButton.isPressed)
        {
            if (!interactive) leftDown = panning = false;
            else
            {
                if (!panning && Vector2.Distance(cursor, leftDownPos) >= DragThresholdPixels)
                    panning = true;
                if (panning) Pan(mouse.delta.ReadValue());
            }
        }
        else if (leftDown)
        {
            if (!panning && interactive && overMap)
            {
                hasClick = true;
                clickScreenPos = cursor;
            }
            leftDown = panning = false;
        }

        // 휠: 확대·축소 (캐릭터 얼굴·관절 클로즈업까지 넓게 확대 지원)
        if (interactive && overMap)
        {
            float scroll = mouse.scroll.ReadValue().y;
            // Input System의 기본 휠 값은 한 눈금에 ±1이다.
            if (InputSystem.settings.scrollDeltaBehavior == InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange &&
                (Application.platform == RuntimePlatform.WindowsEditor || Application.platform == RuntimePlatform.WindowsPlayer))
                scroll /= 120f;
            if (Mathf.Abs(scroll) > .0001f) ApplyZoomScroll(scroll);
        }

        Reposition();
    }

    public void ApplyZoomScroll(float scrollUnits)
    {
        zoom = Mathf.Clamp(zoom * Mathf.Exp(-scrollUnits * .16f), MinZoom, MaxZoom);
        Reposition();
    }

    public void Orbit(Vector2 screenDelta)
    {
        float zoomScale = Mathf.Lerp(.68f, 1f, Mathf.InverseLerp(MinZoom, .48f, zoom));
        yaw = Mathf.Repeat(yaw + screenDelta.x * .24f * zoomScale, 360f);
        pitch = Mathf.Clamp(pitch - screenDelta.y * .22f * zoomScale, 12f, 80f);
        Reposition();
    }

    public void Pan(Vector2 screenDelta)
    {
        if (screenDelta.sqrMagnitude < .000001f) return;
        float pixelH = Mathf.Max(1f, camera.pixelHeight);
        float worldPerPixel = topDown
            ? (2f * camera.orthographicSize / pixelH)
            : (2f * CurrentDistance() * Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad) / pixelH);

        float yawRad = (topDown ? 0f : yaw) * Mathf.Deg2Rad;
        Vector3 groundRight = new Vector3(Mathf.Cos(yawRad), 0f, -Mathf.Sin(yawRad));
        Vector3 groundForward = new Vector3(Mathf.Sin(yawRad), 0f, Mathf.Cos(yawRad));
        center -= (groundRight * screenDelta.x + groundForward * screenDelta.y) * worldPerPixel;

        float marginX = Mathf.Max(2f, mapWidth * .35f);
        float marginZ = Mathf.Max(2f, mapDepth * .35f);
        center.x = Mathf.Clamp(center.x, -marginX, mapWidth + marginX);
        center.z = Mathf.Clamp(center.z, -marginZ, mapDepth + marginZ);
        Reposition();
    }

    public bool ConsumeClick(out Vector2 screenPosition)
    {
        if (!hasClick)
        {
            screenPosition = default;
            return false;
        }
        hasClick = false;
        screenPosition = clickScreenPos;
        return true;
    }

    float CurrentDistance()
    {
        float aspect = (float)camera.pixelWidth / Mathf.Max(1, camera.pixelHeight);
        float safeAspect = aspect > 0f ? aspect : 1f;
        float halfVertical = camera.fieldOfView * .5f * Mathf.Deg2Rad;
        float halfHorizontal = Mathf.Atan(Mathf.Tan(halfVertical) * safeAspect);
        return radius * zoom / Mathf.Sin(Mathf.Min(halfVertical, halfHorizontal));
    }

    void Reposition()
    {
        float aspect = (float)camera.pixelWidth / Mathf.Max(1, camera.pixelHeight);
        camera.aspect = aspect > 0f ? aspect : 1f;
        float distance = CurrentDistance();
        var rotation = Quaternion.Euler(topDown ? 90f : pitch, topDown ? 0f : yaw, 0f);
        camera.orthographic = topDown;
        camera.orthographicSize = radius * zoom / Mathf.Min(1f, camera.aspect);
        // 가까이 확대할수록 바닥(y=0)이 아닌 캐릭터 중심 높이로 시선을 부드럽게 올려 얼굴·관절 관찰을 편하게 한다.
        float closeLift = topDown ? 0f : Mathf.Lerp(.42f, 0f, Mathf.InverseLerp(MinZoom, .42f, zoom));
        Vector3 focus = center + new Vector3(0f, closeLift, 0f);
        camera.transform.SetPositionAndRotation(focus - rotation * Vector3.forward * distance, rotation);
        camera.farClipPlane = Mathf.Max(240f, distance + 3 * radius);
    }

    public bool TryRay(Vector2 cursor, out Ray ray)
    {
        ray = default;
        if (rotating || panning || !camera.pixelRect.Contains(cursor)) return false;
        ray = camera.ScreenPointToRay(cursor);
        return true;
    }
}
