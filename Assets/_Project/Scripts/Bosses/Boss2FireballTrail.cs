using UnityEngine;

namespace Woodcutter.Bosses
{
    /// <summary>Draws the fireball along its path without steering the projectile.</summary>
    [RequireComponent(typeof(LineRenderer))]
    public sealed class Boss2FireballTrail : MonoBehaviour
    {
        // The 48x26 texture faces right. Its core is 38 pixels from the tail.
        const float Pixel = 1f / 32f;
        const float Tail = 38 * Pixel;
        const float CoreRadius = 10 * Pixel;
        const int Segments = 8;
        readonly Vector3[] points = new Vector3[Segments + 2];
        LineRenderer ribbon;
        Vector3 previous;

        void OnEnable()
        {
            ribbon = GetComponent<LineRenderer>();
            ribbon.useWorldSpace = true;
            ribbon.textureMode = LineTextureMode.Stretch;
            ribbon.positionCount = points.Length;
            ribbon.startWidth = ribbon.endWidth = 26 * Pixel;
            ResetTrail(transform.right);
        }

        // Call after spawning from a pool or teleporting.
        public void ResetTrail(Vector2 direction)
        {
            previous = transform.position;
            Vector3 forward = direction.sqrMagnitude > 0 ? direction.normalized : Vector2.right;
            for (int i = 0; i <= Segments; i++)
                points[i] = previous - forward * (Tail * (Segments - i) / Segments);
            points[Segments + 1] = previous + forward * CoreRadius;
            ribbon.SetPositions(points);
        }

        void LateUpdate()
        {
            Vector3 center = transform.position;
            Vector2 delta = center - previous;
            if (delta.sqrMagnitude < 1e-10f) return;

            Vector3 forward = delta.normalized;
            if (delta.sqrMagnitude > Tail * Tail ||
                Vector3.Dot(forward, points[Segments + 1] - previous) <= 0)
            {
                ResetTrail(delta);
                return;
            }

            // Keep the head straight. Equal segment lengths keep the UVs stable.
            points[Segments + 1] = center + forward * CoreRadius;
            points[Segments] = center;
            float step = Tail / Segments;
            for (int i = Segments - 1; i >= 0; i--)
            {
                Vector3 tangent = i >= Segments - 2 ? forward :
                    (points[i + 1] - points[i]).normalized;
                points[i] = points[i + 1] - tangent * step;
            }
            previous = center;
            ribbon.SetPositions(points);
        }
    }
}
