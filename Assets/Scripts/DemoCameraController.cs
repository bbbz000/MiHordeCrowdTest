using UnityEngine;

/// <summary>
/// RTS-style camera for the demo. Hold the right (or middle) mouse button and drag
/// to pan the view across the ground; scroll the wheel to zoom in and out.
/// The left mouse button is left free for the rally-point click.
/// </summary>
public class DemoCameraController : MonoBehaviour
{
    [SerializeField] private float zoomSpeed = 15f;
    [SerializeField] private float minHeight = 6f;
    [SerializeField] private float maxHeight = 60f;

    private Camera _camera;
    private Vector3 _lastMousePosition;
    private bool _dragging;

    private void Awake()
    {
        _camera = GetComponent<Camera>();
    }

    private void Update()
    {
        if (_camera == null) return;

        HandlePan();
        HandleZoom();
    }

    private void HandlePan()
    {
        bool held = Input.GetMouseButton(1) || Input.GetMouseButton(2);
        bool started = Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2);

        if (started)
        {
            _dragging = true;
            _lastMousePosition = Input.mousePosition;
        }

        if (held && _dragging)
        {
            Vector3 delta = Input.mousePosition - _lastMousePosition;
            _lastMousePosition = Input.mousePosition;

            // World distance one screen pixel covers at the ground plane, so the
            // drag feels roughly 1:1 regardless of zoom level.
            float height = Mathf.Max(0.01f, transform.position.y);
            float worldPerPixel =
                2f * height * Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad) / Screen.height;

            Vector3 right = transform.right;
            Vector3 forward = transform.forward;
            right.y = 0f; right.Normalize();
            forward.y = 0f; forward.Normalize();

            // "Grab" the scene: drag right -> the scene moves right -> the camera
            // moves the opposite way.
            transform.position += (-right * delta.x - forward * delta.y) * worldPerPixel;
        }

        if (!held) _dragging = false;
    }

    private void HandleZoom()
    {
        float scroll = Input.mouseScrollDelta.y;
        if (Mathf.Abs(scroll) < 0.0001f) return;

        Vector3 next = transform.position + transform.forward * scroll * zoomSpeed;
        if (next.y < minHeight || next.y > maxHeight) return;

        transform.position = next;
    }
}
