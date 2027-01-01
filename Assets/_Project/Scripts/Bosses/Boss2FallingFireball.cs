using UnityEngine;

namespace Woodcutter.Bosses
{
    public sealed class Boss2FallingFireball : MonoBehaviour
    {
        public const float Gravity = 20f;
        Rigidbody2D body;
        Vector2 start;
        Vector2 velocity;
        float elapsed;
        float lifetime;

        public void Launch(Rigidbody2D shot, Vector2 initialVelocity, float duration)
        {
            body = shot;
            start = shot.position;
            velocity = initialVelocity;
            lifetime = duration;
        }

        void FixedUpdate()
        {
            if (elapsed >= lifetime)
            {
                Destroy(gameObject);
                return;
            }

            elapsed = Mathf.Min(lifetime, elapsed + Time.fixedDeltaTime);
            body.MovePosition(start + velocity * elapsed + Vector2.down * (0.5f * Gravity * elapsed * elapsed));
        }
    }
}
