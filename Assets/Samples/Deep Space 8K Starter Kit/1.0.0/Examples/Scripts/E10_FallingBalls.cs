// Deep Space 8K Unity Starter Kit — Example 10: Falling Balls
//
// WHAT YOU SEE
//   Wall:  white balls fall down the wall, one after another.
//   Floor: they arrive at the wall side of the floor, roll on and pile up along the far edge.
//          Every person is a big coloured ball in the same pile: walk into it and the balls roll away and fall back.
//
// WHAT YOU LEARN
//   Wall and floor laid out as ONE straight, upright surface, like a tall glass seen from the front. It is the same
//   layout as the stacked preview in the Unity Editor: wall on top, floor below, the seam in the middle.
//
//        +------------------+   v = +9   top of the wall: the balls start here
//        |       WALL       |
//        +------------------+   v =  0   the seam (bottom of the wall = wall side of the floor)
//        |       FLOOR      |
//        +------------------+   v = -9   far edge of the floor: the bottom of the glass
//
//   The physics runs on this one surface: x = right, v = up, gravity pulls down along v. A person at floor position
//   (x, z) is a ball at (x, v = z - wallZ) on it. Nothing in the physics knows that the real room has a corner.
//   The surface stands NEXT TO the room, on the ground, in line with the wall (see ToWorld). No camera looks there,
//   so it is only seen in the Scene view: open the Scene tab while playing to watch the physics itself. In the
//   Hierarchy, "Example" then holds three groups: Physics, Wall copies, Floor copies. Select one and press F in the
//   Scene view to fly to it.
//   Then every ball is shown twice more, FOLDED onto the room (see Fold):
//     on the wall at   (x, v, wallZ + radius)        the surface as it is
//     on the floor at  (x, -radius, wallZ + v)       the same surface turned by 90 degrees around the seam
//   The wall copy is drawn while the ball is above the seam, the floor copy while it is below, so a ball that
//   crosses the seam is half on each picture, like a ball in a real glass.
//   (Example 06 does the opposite: ONE 3D world with a real corner, and a path that bends around it. And the
//   "Unfolded" mapping of example 08 folds the floor UP onto the wall, so there the far edge is at the top.)
//
// TRY CHANGING  (select "Example" in the Hierarchy; the values are in the Inspector under "Parameters")
//   * "Gravity" 1: slow balls, like under water. "Gravity" 12: they hit the pile hard. Also works while playing.
//   * "Person Size" 2.5: everybody pushes a wide hole into the pile.
//   * "Max Balls" 400 and "Drop Rate" 10: the glass fills up much higher.
//
// CHALLENGE
//   Open the bottom of the glass: in BuildGlass, delete the line with "Bottom". Now the balls fall out at the far
//   edge of the floor. Bring them back: in LateUpdate, when SurfaceV(ball) < -floorDepth - 1, call Drop(ball).
//
// The idea of one flat surface that runs down the wall and on across the floor, with every person as a ball in it,
// comes from Yenchun Lin's artwork Bubble Tea.   [Bubble Tea · Yenchun Lin · 2026-04]

using System.Collections.Generic;
using UnityEngine;

namespace DeepSpaceKit.Examples
{
    [AddComponentMenu("Deep Space Kit/Examples/10 Falling Balls")]
    public class E10_FallingBalls : MonoBehaviour
    {
        [Header("Physics: next to the room, see the Scene tab")]
        [Header("Parameters")]
        [Tooltip("How fast the balls fall, in metres per second per second. Earth is 9.8; lower = slower and calmer.")]
        [Range(0.5f, 15f)] public float gravity = 4f;

        [Tooltip("New balls per second that fall in at the top of the wall.")]
        [Range(0.5f, 12f)] public float dropRate = 3f;

        [Tooltip("Most balls at the same time. When there are this many, the oldest one shrinks away and falls in again.")]
        [Range(20, 500)] public int maxBalls = 220;

        [Tooltip("Diameter of a middle-sized ball in metres.")]
        [Range(0.2f, 0.8f)] public float ballSize = 0.45f;

        [Tooltip("Diameter in metres of the ball that each person is.")]
        [Range(0.4f, 3f)] public float personSize = 1.1f;

        /// <summary>Gap in metres between the right edge of the room and the flat surface next to it.</summary>
        const float SideGap = 3f;
        /// <summary>Balls already in the glass when the scene starts, so it never begins empty.</summary>
        const int StartBalls = 140;
        /// <summary>Seconds a recycled ball takes to shrink away.</summary>
        const float ShrinkSeconds = 0.5f;
        /// <summary>Seconds a person's ball takes to grow to full size, so it does not burst into the pile.</summary>
        const float GrowSeconds = 0.6f;

        /// <summary>One ball: its body on the flat surface (seen only in the Scene view), and the two copies the cameras see.</summary>
        class Ball
        {
            public Rigidbody body;
            public Transform onWall, onFloor;
            public Renderer wallLook, floorLook; // their renderers: switched off while a copy is off its surface (see Fold)
            public float size;              // diameter in metres
            public float shrinkStart = -1f; // Time.time when it started to shrink away; -1 = not shrinking
            public float since;             // people only: Time.time when the person arrived
        }

        readonly Queue<Ball> balls = new Queue<Ball>();   // in the order they fell in: the oldest first
        readonly List<Ball> shrinking = new List<Ball>();  // on their way out, to fall in again
        readonly Dictionary<int, Ball> people = new Dictionary<int, Ball>(); // by Participant.Id

        Material ballMaterial;
        float dropTimer;
        Transform physicsGroup, wallGroup, floorGroup; // parents in the Hierarchy, so each kind is easy to find

        /// <summary>An empty object under "Example" that holds one kind of object.</summary>
        Transform Group(string name)
        {
            var group = new GameObject(name).transform;
            group.SetParent(transform, false);
            return group;
        }

        void Start()
        {
            ExampleSetup.Apply("10 · Wall and floor as one straight surface; balls fall down it.",
                KitPalette.Night, KitPalette.Night);
            ExampleCaption.Show(transform, "10 · Falling Balls",
                "Balls fall down the wall and pile up on the floor.",
                "Walk into the pile.");
            // The ring and number at everybody's feet. backing: false = outline only, so the person's own ball stays visible.
            PersonTags.Create(transform, backing: false);

            // Light: a little from everywhere, and one "sun" that shines down, towards the wall and from the left,
            // so the balls look round on the wall (seen from the front) and on the floor (seen from above).
            RenderSettings.ambientLight = new Color(0.18f, 0.18f, 0.2f);
            Light sun = new GameObject("Sun").AddComponent<Light>();
            sun.transform.SetParent(transform, false);
            sun.transform.rotation = Quaternion.Euler(45f, 30f, 0f);
            sun.type = LightType.Directional;
            sun.intensity = 1f;

            ballMaterial = new Material(Shader.Find("Legacy Shaders/Diffuse")) { color = new Color(0.85f, 0.85f, 0.85f) };

            // Three groups in the Hierarchy (under "Example", while playing): the physics, and the two copies of it.
            // Select a group and press F in the Scene view to fly to it.
            physicsGroup = Group("Physics (the real balls, next to the room)");
            wallGroup = Group("Wall copies (what the wall camera sees)");
            floorGroup = Group("Floor copies (what the floor camera sees)");

            Random.InitState(10); // the same "random" start every time
            BuildGlass();
            FillBottom();

            if (DeepSpace.MissingRig(this)) return; // no rig in this scene: one warning, no errors
            DeepSpace.Tracking.ParticipantEntered += OnEntered;
            DeepSpace.Tracking.ParticipantExited += OnExited;
            foreach (Participant p in DeepSpace.Participants) OnEntered(p);
        }

        void OnDestroy()
        {
            if (DeepSpace.Tracking == null) return;
            DeepSpace.Tracking.ParticipantEntered -= OnEntered;
            DeepSpace.Tracking.ParticipantExited -= OnExited;
        }

        // ---------------------------------------------------------------- the flat surface

        /// <summary>
        /// Where a point (x, v) of the flat surface is in the scene. The surface stands next to the room, to the right,
        /// in line with the wall, with its bottom (the far edge of the floor, v = -floorDepth) on the ground:
        /// the room's x moves SideGap metres past the room's right edge, v moves up by floorDepth.
        /// </summary>
        static Vector3 ToWorld(float x, float v)
        {
            DeepSpaceMapping m = DeepSpace.Mapping;
            return new Vector3(x + m.floorWidth + SideGap, v + m.floorDepth, m.WallZ);
        }

        /// <summary>The surface x and v of a ball's body: ToWorld the other way round.</summary>
        static float SurfaceX(Ball ball) => ball.body.transform.position.x - DeepSpace.Mapping.floorWidth - SideGap;
        static float SurfaceV(Ball ball) => ball.body.transform.position.y - DeepSpace.Mapping.floorDepth;

        /// <summary>Where a floor position (x, z) lies on the flat surface: v = metres above the seam (negative = on the floor).</summary>
        static Vector3 OnSurface(Vector2 floorPosition) =>
            ToWorld(floorPosition.x, floorPosition.y - DeepSpace.Mapping.WallZ);

        /// <summary>
        /// THE GLASS: three invisible boxes around the flat surface (left, right, bottom). The top stays open.
        /// They are 4 m thick, so nothing can slip past them. Thin lines show the glass in the Scene view, violet
        /// for the wall part and lime for the floor part (the kit's colours for wall and floor).
        /// </summary>
        void BuildGlass()
        {
            DeepSpaceMapping m = DeepSpace.Mapping;
            float halfWidth = m.floorWidth * 0.5f;
            float top = m.wallHeight + 3f;     // v of the top of the side boxes, above the wall
            float bottom = -m.floorDepth;      // v of the far edge of the floor
            float height = top - bottom;
            Box("Side left", ToWorld(-halfWidth - 2f, bottom + height * 0.5f), new Vector3(4f, height, 4f));
            Box("Side right", ToWorld(halfWidth + 2f, bottom + height * 0.5f), new Vector3(4f, height, 4f));
            Box("Bottom", ToWorld(0f, bottom - 2f), new Vector3(m.floorWidth + 8f, 4f, 4f));

            // the outline, a little behind the balls (+z), so the balls stay in front of it
            Vector3 behind = Vector3.forward * 0.6f;
            void Edge(string name, float x0, float v0, float x1, float v1, Color color) =>
                KitDraw.Segment(physicsGroup, name, ToWorld(x0, v0) + behind, ToWorld(x1, v1) + behind, color, 0.12f, Surface.Wall);
            Edge("Glass wall left", -halfWidth, 0f, -halfWidth, m.wallHeight, KitPalette.Wall);
            Edge("Glass wall right", halfWidth, 0f, halfWidth, m.wallHeight, KitPalette.Wall);
            Edge("Glass wall top", -halfWidth, m.wallHeight, halfWidth, m.wallHeight, KitPalette.Wall);
            Edge("Glass floor left", -halfWidth, bottom, -halfWidth, 0f, KitPalette.Floor);
            Edge("Glass floor right", halfWidth, bottom, halfWidth, 0f, KitPalette.Floor);
            Edge("Glass bottom", -halfWidth, bottom, halfWidth, bottom, KitPalette.Floor);
            Edge("Seam", -halfWidth, 0f, halfWidth, 0f, Color.white);
            KitDraw.Label(physicsGroup, "Physics label", "Physics: wall and floor as one surface (Scene view only)", 0.5f,
                Color.white, Surface.Wall).transform.position = ToWorld(0f, m.wallHeight + 1f);
        }

        void Box(string name, Vector3 centre, Vector3 size)
        {
            var box = new GameObject(name);
            box.transform.SetParent(physicsGroup, false);
            box.transform.position = centre;
            box.AddComponent<BoxCollider>().size = size; // only a collider: nothing to see
        }

        /// <summary>Lays StartBalls balls in rows from the bottom of the glass upwards, not touching, so they settle calmly.</summary>
        void FillBottom()
        {
            DeepSpaceMapping m = DeepSpace.Mapping;
            float step = ballSize * 1.4f;                       // distance between neighbours, metres
            int perRow = Mathf.FloorToInt((m.floorWidth - step) / step);
            for (int i = 0; i < StartBalls; i++)
            {
                int row = i / perRow, column = i % perRow;
                float x = -m.floorWidth * 0.5f + step * (column + 1f);
                float v = -m.floorDepth + step * (row + 0.5f);
                Ball ball = CreateBall(ballSize * Random.Range(0.7f, 1.3f));
                ball.body.position = ball.body.transform.position = ToWorld(x, v);
                balls.Enqueue(ball);
            }
        }

        /// <summary>A new ball: a body with physics on the flat surface, and its two visible copies.</summary>
        Ball CreateBall(float size)
        {
            var ball = new Ball { size = size };
            GameObject bodyObject = Body("Ball", size, ballMaterial);
            ball.body = bodyObject.AddComponent<Rigidbody>(); // <- this one line makes it a physics object
            ball.body.useGravity = false; // our own gravity, along v (see FixedUpdate)
            // Stay on the flat surface: no movement out of it, and only roll around the axis that sticks out of it.
            ball.body.constraints = RigidbodyConstraints.FreezePositionZ
                                  | RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationY;
            ball.body.interpolation = RigidbodyInterpolation.Interpolate; // smooth movement between physics steps
            ball.body.maxDepenetrationVelocity = 3f; // overlapping balls drift apart instead of shooting off
            ball.onWall = Look("Ball on the wall", size, ballMaterial, DeepSpaceRig.WallLayer);
            ball.onFloor = Look("Ball on the floor", size, ballMaterial, DeepSpaceRig.FloorLayer);
            KeepRenderers(ball);
            return ball;
        }

        /// <summary>
        /// A ball's body on the flat surface: a sphere WITH its collider (radius 0.5 x the scale = half the diameter).
        /// It stays on the Default layer, next to the room where no camera looks: seen only in the Scene view.
        /// </summary>
        GameObject Body(string name, float size, Material material)
        {
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere); // comes with a SphereCollider
            sphere.name = name;
            sphere.transform.SetParent(physicsGroup, false);
            sphere.transform.localScale = Vector3.one * size;
            sphere.GetComponent<Renderer>().sharedMaterial = material;
            return sphere;
        }

        /// <summary>
        /// A visible sphere without a collider, on one surface's layer: the wall camera draws only the wall layer's
        /// copy, the floor camera only the floor layer's copy.
        /// </summary>
        Transform Look(string name, float size, Material material, int layer)
        {
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = name;
            Destroy(sphere.GetComponent<Collider>()); // only the body takes part in the physics
            sphere.layer = layer;
            sphere.transform.SetParent(layer == DeepSpaceRig.WallLayer ? wallGroup : floorGroup, false);
            sphere.transform.localScale = Vector3.one * size;
            sphere.GetComponent<Renderer>().sharedMaterial = material;
            return sphere.transform;
        }

        /// <summary>Looks up the two copies' renderers once, so Fold can switch them on and off every frame.</summary>
        static void KeepRenderers(Ball ball)
        {
            ball.wallLook = ball.onWall.GetComponent<Renderer>();
            ball.floorLook = ball.onFloor.GetComponent<Renderer>();
        }

        /// <summary>Puts a ball back above the top of the wall, at a random x, at rest and full size.</summary>
        void Drop(Ball ball)
        {
            DeepSpaceMapping m = DeepSpace.Mapping;
            float x = Random.Range(-m.floorWidth * 0.5f + 1f, m.floorWidth * 0.5f - 1f);
            ball.body.transform.localScale = Vector3.one * ball.size;
            ball.body.position = ball.body.transform.position = ToWorld(x, m.wallHeight + ball.size);
#if UNITY_6000_0_OR_NEWER
            ball.body.linearVelocity = Vector3.zero; // (Unity 6 renamed "velocity" to "linearVelocity")
#else
            ball.body.velocity = Vector3.zero;
#endif
            ball.body.angularVelocity = Vector3.zero;
            ball.shrinkStart = -1f;
        }

        // ---------------------------------------------------------------- people

        // someone arrived: a kinematic ball ("kinematic" = physics does not move it, WE move it, and it pushes the others)
        void OnEntered(Participant p)
        {
            var material = new Material(Shader.Find("Legacy Shaders/Diffuse")) { color = p.Color };
            var person = new Ball { size = personSize, since = Time.time };
            GameObject bodyObject = Body($"Person {p.Number}", 0.01f, material); // starts tiny and grows in Update
            bodyObject.transform.position = OnSurface(p.FloorPosition);
            person.body = bodyObject.AddComponent<Rigidbody>();
            person.body.isKinematic = true;
            person.body.interpolation = RigidbodyInterpolation.Interpolate;
            person.onWall = Look($"Person {p.Number} on the wall", 0.01f, material, DeepSpaceRig.WallLayer);
            person.onFloor = Look($"Person {p.Number} on the floor", 0.01f, material, DeepSpaceRig.FloorLayer);
            KeepRenderers(person);
            people[p.Id] = person;
        }

        // someone left: remove their ball and its two copies
        void OnExited(Participant p)
        {
            if (!people.TryGetValue(p.Id, out Ball person)) return;
            Destroy(person.body.gameObject);
            Destroy(person.onWall.gameObject);
            Destroy(person.onFloor.gameObject);
            people.Remove(p.Id);
        }

        // ---------------------------------------------------------------- every frame

        void Update()
        {
            // new balls fall in at the top; when the glass is full, the oldest one shrinks away instead
            dropTimer += Time.deltaTime * dropRate;
            while (dropTimer >= 1f)
            {
                dropTimer -= 1f;
                if (balls.Count + shrinking.Count < maxBalls)
                {
                    Ball ball = CreateBall(ballSize * Random.Range(0.7f, 1.3f));
                    Drop(ball);
                    balls.Enqueue(ball);
                }
                else if (balls.Count > 0)
                {
                    Ball oldest = balls.Dequeue();
                    oldest.shrinkStart = Time.time;
                    shrinking.Add(oldest);
                }
            }

            // shrinking balls get smaller; when gone, they fall in again at the top (and are the newest now)
            for (int i = shrinking.Count - 1; i >= 0; i--)
            {
                Ball ball = shrinking[i];
                float left = 1f - (Time.time - ball.shrinkStart) / ShrinkSeconds; // 1 = full size, 0 = gone
                if (left > 0f)
                {
                    ball.body.transform.localScale = Vector3.one * Mathf.Max(0.01f, ball.size * left);
                    continue;
                }
                shrinking.RemoveAt(i);
                Drop(ball);
                balls.Enqueue(ball);
            }

            // people's balls grow in after arriving, and follow "Person Size"
            foreach (Ball person in people.Values)
            {
                float grown = Mathf.Clamp01((Time.time - person.since) / GrowSeconds); // 0 … 1
                person.body.transform.localScale = Vector3.one * Mathf.Max(0.01f, personSize * grown);
            }
        }

        // every physics step (50 times per second): gravity along the surface, and the people's balls follow them
        void FixedUpdate()
        {
            Vector3 down = Vector3.down * gravity;
            foreach (Ball ball in balls) ball.body.AddForce(down, ForceMode.Acceleration);
            foreach (Ball ball in shrinking) ball.body.AddForce(down, ForceMode.Acceleration);

            // MovePosition (instead of setting the position) lets a person's ball push the others on its way
            foreach (Participant p in DeepSpace.Participants)
                if (people.TryGetValue(p.Id, out Ball person)) person.body.MovePosition(OnSurface(p.FloorPosition));
        }

        // after physics and movement: show every ball folded onto the wall and the floor
        void LateUpdate()
        {
            foreach (Ball ball in balls) Fold(ball);
            foreach (Ball ball in shrinking) Fold(ball);
            foreach (Ball person in people.Values) Fold(person);
        }

        /// <summary>
        /// Places a ball's two copies from its body on the flat surface (x = right, v = height above the seam).
        /// Both copies sit just BEHIND their surface (wall: behind the wall, floor: under the floor), like balls behind
        /// glass, so the caption and the rings stay in front of them.
        ///   wall copy:   (x, v, wallZ + r)    the surface as it is
        ///   floor copy:  (x, -r, wallZ + v)   the surface turned by 90 degrees around the seam
        /// The turn is the same as the floor camera's: Quaternion.Euler(90, 0, 0) turns "down the wall" into
        /// "away from the wall". (A plain white ball looks the same when it rolls; give it a texture to see the turn.)
        /// </summary>
        static void Fold(Ball ball)
        {
            Transform body = ball.body.transform;   // the interpolated position: smooth on screen
            float x = SurfaceX(ball), v = SurfaceV(ball);   // where it is on the flat surface
            float diameter = body.localScale.x;
            float r = diameter * 0.5f;
            float wallZ = DeepSpace.Mapping.WallZ;

            ball.onWall.SetPositionAndRotation(new Vector3(x, v, wallZ + r), body.rotation);
            ball.onFloor.SetPositionAndRotation(new Vector3(x, -r, wallZ + v), Quaternion.Euler(90f, 0f, 0f) * body.rotation);
            ball.onWall.localScale = ball.onFloor.localScale = Vector3.one * diameter;

            // Each copy is drawn only while (a part of) it is on its own surface. Otherwise it would lie outside the
            // room: the wall copy of a ball on the floor would hang below the floor, the floor copy of a ball on the
            // wall would lie behind the wall. No camera sees those, but in the Scene view the two copies would cross
            // at the seam. Near the seam (closer than one radius) both copies are drawn: half a ball on each picture.
            ball.wallLook.enabled = v > -r;    // still (partly) above the seam
            ball.floorLook.enabled = v < r;    // already (partly) below the seam
        }
    }
}
