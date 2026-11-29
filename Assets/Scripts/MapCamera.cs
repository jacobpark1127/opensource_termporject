using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

public sealed class MapCamera
{
    public const float PanelWidth = .39f;
    readonly Camera camera;
    readonly UniversalAdditionalCameraData renderSettings;
    Vector3 center;
    float radius, zoom = 1f, yaw = -30f, pitch = 37f;
    bool topDown, dragging;

    public MapCamera(Camera camera)
    {
        this.camera = camera;
        renderSettings = camera.GetUniversalAdditionalCameraData();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.055f, .08f, .12f);
        camera.rect = new Rect(PanelWidth, 0f, 1f - PanelWidth, 1f);
        camera.fieldOfView = 42f;
        camera.nearClipPlane = .08f;
        camera.farClipPlane = 240f;
        camera.depth = 5;
    }

    public void Frame(int width, int depth)
    {
        center = new Vector3(width * .5f, 0f, depth * .5f);
        radius = Mathf.Sqrt(width * width + depth * depth) * .5f + .9f;
        Reset();
    }

    public void Reset()
    {
        yaw = -30f;
        pitch = 37f;
        zoom = 1f;
        topDown = false;
        renderSettings.renderShadows = true;
        Reposition();
    }

    public void ToggleTop()
    {
        topDown = !topDown;
        renderSettings.renderShadows = !topDown;
        Reposition();
    }

    public void Update(Mouse mouse, bool interactive)
    {
        bool held = mouse != null && (mouse.rightButton.isPressed || mouse.middleButton.isPressed);
        if (!held) dragging = false;
        if (interactive && mouse != null)
        {
            bool overMap = camera.pixelRect.Contains(mouse.position.ReadValue());
            if (overMap && (mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame))
                dragging = true;
            if (dragging)
            {
                Vector2 delta = mouse.delta.ReadValue();
                yaw = Mathf.Repeat(yaw + delta.x * .24f, 360f);
                pitch = Mathf.Clamp(pitch - delta.y * .22f, 20f, 76f);
            }
            if (overMap)
            {
                float scroll = mouse.scroll.ReadValue().y;
                // Input System의 기본 휠 값은 한 눈금에 ±1이다.
                if (InputSystem.settings.scrollDeltaBehavior == InputSettings.ScrollDeltaBehavior.KeepPlatformSpecificInputRange &&
                    (Application.platform == RuntimePlatform.WindowsEditor || Application.platform == RuntimePlatform.WindowsPlayer))
                    scroll /= 120f;
                zoom = Mathf.Clamp(zoom * Mathf.Exp(-scroll * .16f), .36f, 2.3f);
            }
        }
        Reposition();
    }

    void Reposition()
    {
        float aspect = (float)camera.pixelWidth / Mathf.Max(1, camera.pixelHeight);
        camera.aspect = aspect > 0f ? aspect : 1f;
        float halfVertical = camera.fieldOfView * .5f * Mathf.Deg2Rad;
        float halfHorizontal = Mathf.Atan(Mathf.Tan(halfVertical) * camera.aspect);
        float distance = radius * zoom / Mathf.Sin(Mathf.Min(halfVertical, halfHorizontal));
        var rotation = Quaternion.Euler(topDown ? 90f : pitch, topDown ? 0f : yaw, 0f);
        camera.orthographic = topDown;
        camera.orthographicSize = radius * zoom / Mathf.Min(1f, camera.aspect);
        camera.transform.SetPositionAndRotation(center - rotation * Vector3.forward * distance, rotation);
        camera.farClipPlane = Mathf.Max(240f, distance + 3 * radius);
    }

    public bool TryRay(Vector2 cursor, out Ray ray)
    {
        ray = default;
        if (dragging || !camera.pixelRect.Contains(cursor)) return false;
        ray = camera.ScreenPointToRay(cursor);
        return true;
    }
}
