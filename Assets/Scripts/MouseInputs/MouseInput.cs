using UnityEngine;
using UnityEngine.InputSystem;

namespace Building
{
    /// <summary>
    /// Converts the current mouse position to a world-space point or grid cell.
    /// Uses a ray-plane intersection at z=0, which is correct for 2D games
    /// viewed through a perspective or orthographic camera.
    /// </summary>
    public static class MouseInput
    {
        public static Vector3 GetWorldPosition()
        {
            Vector2 screenPos = Mouse.current.position.ReadValue();
            Ray ray = Camera.main.ScreenPointToRay(screenPos);
            float t = (0f - ray.origin.z) / ray.direction.z;
            Vector3 worldPos = ray.origin + t * ray.direction;
            worldPos.z = 0f;
            return worldPos;
        }

        public static Vector3Int GetCell(Grid grid)
        {
            return grid.WorldToCell(GetWorldPosition());
        }
    }
}