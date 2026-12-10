// Deep Space 8K Unity Starter Kit — Examples (decoration only, no interaction logic here)
// One small drawing helper shared by the examples, built from KitDraw lines:
//   ArrowShape  - a thin line with an arrow head that you can move every frame, e.g. for a velocity.
// All sizes are in metres.

using UnityEngine;

namespace DeepSpaceKit.Examples
{
    /// <summary>An arrow made of two LineRenderers (shaft + head). Create it once, then call Set every frame.</summary>
    public class ArrowShape
    {
        readonly LineRenderer shaft, head;
        readonly Surface surface;

        public ArrowShape(Transform parent, string name, Color color, float width, Surface surface)
        {
            this.surface = surface;
            shaft = KitDraw.Line(parent, name, color, width, surface);
            head = KitDraw.Line(parent, name + " head", color, width, surface, 3);
        }

        /// <summary>Draws the arrow between two world positions (metres). Arrows shorter than 5 cm are hidden.</summary>
        public void Set(Vector3 from, Vector3 to, float headSize = 0.2f)
        {
            Vector3 delta = to - from;
            float length = delta.magnitude;
            bool visible = length > 0.05f;
            shaft.enabled = head.enabled = visible;
            if (!visible) return;

            Vector3 direction = delta / length;
            // "sideways" on the surface: the floor lies in XZ (normal = up), the wall in XY (normal = forward)
            Vector3 side = Vector3.Cross(surface == Surface.Floor ? Vector3.up : Vector3.forward, direction);
            float h = Mathf.Min(headSize, length * 0.6f);
            shaft.SetPosition(0, from);
            shaft.SetPosition(1, to);
            head.SetPosition(0, to - direction * h + side * h * 0.6f);
            head.SetPosition(1, to);
            head.SetPosition(2, to - direction * h - side * h * 0.6f);
        }

        /// <summary>Removes the arrow from the scene.</summary>
        public void Destroy()
        {
            Object.Destroy(shaft.gameObject);
            Object.Destroy(head.gameObject);
        }
    }
}
