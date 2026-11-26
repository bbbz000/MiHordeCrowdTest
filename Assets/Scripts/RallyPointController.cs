using UnityEngine;

/// <summary>
/// Moves this object to wherever the user clicks on the ground (left mouse button),
/// setting the rally point the horde gathers at.
/// </summary>
public class RallyPointController : MonoBehaviour
{
    [SerializeField] private LayerMask groundMask = ~0;
    [SerializeField] private float height = 0f;

    private void Update()
    {
        if (!Input.GetMouseButtonDown(0)) return;

        Camera camera = Camera.main;
        if (camera == null) return;

        Ray ray = camera.ScreenPointToRay(Input.mousePosition);
        if (Physics.Raycast(ray, out RaycastHit hit, 1000f, groundMask))
        {
            transform.position = new Vector3(hit.point.x, height, hit.point.z);
        }
    }
}
