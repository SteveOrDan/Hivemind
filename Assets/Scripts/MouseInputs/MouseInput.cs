using UnityEngine;

namespace MouseInputs
{
    /// <summary>
    ///     Converts a screen-space mouse position (from an Input Action) to a
    ///     world-space point or grid cell via ray-plane intersection at z=0.
    ///     Takes screenPos as a parameter rather than reading Mouse.current
    ///     directly, so callers can pass the value from their own action map's
    ///     CursorPosition action — keeping input routing through InputManager.
    /// </summary>
    public static class MouseInput
    {
        private static Camera _camera;
        private static Camera Camera => _camera != null ? _camera : _camera = Camera.main;

        public static Vector3 GetWorldPosition(Vector2 screenPos)
        {
            var ray = Camera.ScreenPointToRay(screenPos);
            var t = (0f - ray.origin.z) / ray.direction.z;
            var worldPos = ray.origin + t * ray.direction;
            worldPos.z = 0f;
            return worldPos;
        }

        public static Vector3Int GetCell(Grid grid, Vector2 screenPos)
        {
            return grid.WorldToCell(GetWorldPosition(screenPos));
        }
    }
}