// Deep Space 8K Unity Starter Kit — Example 11: Unity 3D Showcase
//
// WHAT YOU SEE
//   Wall:  a window into a dark hall with white columns, spheres and two slowly turning cubes.
//          Every person has a glowing lamp in it, in their colour. Walk left / right: your lamp follows.
//          Walk away from the wall: your lamp goes deeper into the hall. The shadows move with the lamps.
//   Floor: white balls lie around. Walk into them: they roll away, bump into each other and stop at the
//          edges. You carry a lamp here too, so every ball throws a shadow away from you.
//
// WHAT YOU LEARN  (all four are Unity built-ins: you add them, Unity does the maths)
//   Camera     perspective instead of flat: far things get smaller                          -> LateUpdate
//   Light      a "moon" for everything + one point light per person, with soft shadows      -> CreateLamp
//   Rigidbody  gravity, rolling and bouncing for the balls                                  -> BuildFloor
//   Collider   the shape that things bump into; an invisible capsule per person pushes      -> OnEntered
//
// TRY CHANGING  (select "Example" in the Hierarchy; the values are in the Inspector under "Parameters")
//   * "Ball Count" 60 and "Ball Size" 0.3: a floor full of marbles.
//   * "Wall Field Of View" 25 (flat, far away) or 80 (dramatic, wide angle). Also works while playing.
//   * "Lamp Height" 0.4: long shadows. "Lamp Height" 4: short shadows. Also works while playing.
//
// CHALLENGE
//   In BuildFloor, delete the line with "Edge at the wall" and the line "ball.layer = ...". Now you can push a
//   ball through the wall: about 2 m behind it, it rolls INTO the picture. Then find a way to bring the balls back.

using System.Collections.Generic;
using UnityEngine;

namespace DeepSpaceKit.Examples
{
    [AddComponentMenu("Deep Space Kit/Examples/11 Unity 3D Showcase")]
    public class E11_Unity3DShowcase : MonoBehaviour
    {
        [Header("Parameters")]
        [Tooltip("How many balls lie on the floor.")]
        [Range(0, 60)] public int ballCount = 26;

        [Tooltip("Diameter of a middle-sized ball in metres.")]
        [Range(0.2f, 0.8f)] public float ballSize = 0.45f;

        [Tooltip("Radius in metres of the invisible body that pushes the balls. A standing person takes about 0.25 m.")]
        [Range(0.2f, 1.5f)] public float pushRadius = 0.45f;

        [Tooltip("Brightness of each person's lamp.")]
        [Range(0f, 8f)] public float lampIntensity = 1.6f;

        [Tooltip("How much of the person's colour is in the light of their lamp. 0 = white light, 1 = strongly coloured light.")]
        [Range(0f, 1f)] public float lampColour = 0.3f;

        [Tooltip("Height of the lamps above the ground in metres. Low = long shadows.")]
        [Range(0.3f, 5f)] public float lampHeight = 1.2f;

        [Tooltip("Opening angle of the wall camera in degrees. Small = flat, large = strong perspective.")]
        [Range(15f, 90f)] public float wallFieldOfView = 50f;

        // The ground of the 3D world lies 1 m BELOW the real floor (y = 0). The floor camera looks down through the
        // real floor, so everything standing on this ground is in its view.
        // The hall behind the wall uses the same ground.
        const float GroundY = -1f;
        const float HallDepth = 40f; // metres from the wall to the end of the hall's ground

        // What belongs to each person, found by their Participant.Id:
        // an invisible body that pushes the balls (it also carries the floor lamp) ...
        readonly Dictionary<int, Rigidbody> bodies = new Dictionary<int, Rigidbody>();
        // ... and a glowing ball with a lamp inside, in the hall behind the wall.
        readonly Dictionary<int, Transform> hallLamps = new Dictionary<int, Transform>();

        readonly List<Transform> floatingCubes = new List<Transform>(); // the two cubes that turn slowly in the hall

        void Start()
        {
            ExampleSetup.Apply("11 · Real 3D: perspective camera, lights with shadows, physics.",
                KitPalette.Night, KitPalette.Night);
            ExampleCaption.Show(transform, "11 · Unity 3D Showcase",
                "Real 3D: lamps, shadows and physics.",
                "Push a ball, then step back.",
                backing: CaptionBacking.Soft); // a soft backing: the hard-edged rectangle cut across the hall's columns
            // The ring and number at everybody's feet. backing: false = outline only: the ground here is lit by the lamps,
            // so the usual background-coloured disc inside the ring would show as a black spot.
            PersonTags.Create(transform, backing: false);

            // A dark scene: almost no light from "everywhere", and far things fade into the background colour (fog).
            RenderSettings.ambientLight = new Color(0.02f, 0.02f, 0.03f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = KitPalette.Night;
            RenderSettings.fogStartDistance = 14f; // metres from the camera where the fading starts
            RenderSettings.fogEndDistance = 44f;   // metres from the camera where nothing is left

            // THE MOON: one directional light for everything.
            // It shines down at 40 degrees, into the hall (+Z) and a little from the left.
            Light moon = new GameObject("Moon").AddComponent<Light>();
            moon.transform.SetParent(transform, false);
            moon.transform.rotation = Quaternion.Euler(40f, 25f, 0f);
            moon.type = LightType.Directional;
            moon.intensity = 0.6f;
            moon.shadows = LightShadows.Soft;

            Random.InitState(11); // the same "random" arrangement every time; another number = another arrangement
            BuildHall();
            BuildFloor();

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

        /// <summary>
        /// Makes a simple 3D shape (cube, sphere ...) as a child of this object.
        /// <paramref name="position"/> = its centre, <paramref name="size"/> = its size in metres along x, y, z,
        /// <paramref name="grey"/> = its matte colour from 0 (black) to 1 (white).
        /// </summary>
        GameObject Shape(PrimitiveType type, string name, Vector3 position, Vector3 size, float grey)
        {
            GameObject shape = GameObject.CreatePrimitive(type); // comes with a mesh, a collider and a material
            shape.name = name;
            shape.transform.SetParent(transform, false);
            shape.transform.position = position;
            shape.transform.localScale = size;
            // this object's own copy of the material, with a plain matte shader without any shine:
            // white then looks like plaster
            Material material = shape.GetComponent<Renderer>().material;
            material.shader = Shader.Find("Legacy Shaders/Diffuse");
            material.color = new Color(grey, grey, grey);
            return shape;
        }

        /// <summary>The same as Shape, but invisible: only its collider is used (things bump into it).</summary>
        void InvisibleWall(string name, Vector3 position, Vector3 size)
        {
            GameObject wall = Shape(PrimitiveType.Cube, name, position, size, 0f);
            wall.GetComponent<Renderer>().enabled = false;
        }

        /// <summary>THE WALL: the hall behind the wall (+Z). Nothing here moves by physics.</summary>
        void BuildHall()
        {
            float wallZ = DeepSpace.Mapping.WallZ;
            // the ground: 120 m wide, 1 m thick, from the wall HallDepth metres back
            Vector3 groundCentre = new Vector3(0f, GroundY - 0.5f, wallZ + HallDepth * 0.5f);
            Shape(PrimitiveType.Cube, "Hall ground", groundCentre, new Vector3(120f, 1f, HallDepth), 0.18f);

            // Two rows of equal columns, 12 m tall, one every 4 m into the depth.
            // Equal things that get smaller further away: that is perspective.
            for (float depth = 2f; depth < HallDepth; depth += 4f)
                for (int side = -1; side <= 1; side += 2) // side -1 = left row, +1 = right row
                {
                    Vector3 columnCentre = new Vector3(side * 7.5f, GroundY + 6f, wallZ + depth);
                    Shape(PrimitiveType.Cube, "Column", columnCentre, new Vector3(0.8f, 12f, 0.8f), 0.9f);
                }

            // Between the rows: spheres resting on the ground.
            // Each entry is (x = metres from the middle, y = metres behind the wall, z = diameter in metres).
            Vector3[] spheres =
            {
                new Vector3(-3.6f, 4.5f, 2.6f),
                new Vector3(2.4f, 3.5f, 1.1f),
                new Vector3(4.6f, 8f, 3.4f),
                new Vector3(-0.8f, 10.5f, 1.8f),
                new Vector3(-5.2f, 13.5f, 2.2f),
                new Vector3(1.6f, 16f, 1.4f),
            };
            foreach (Vector3 s in spheres)
            {
                // its centre is half the diameter above the ground
                Vector3 sphereCentre = new Vector3(s.x, GroundY + s.z * 0.5f, wallZ + s.y);
                Shape(PrimitiveType.Sphere, "Sphere", sphereCentre, Vector3.one * s.z, 0.9f);
            }

            // and two cubes floating above the ground (Update turns them)
            GameObject bigCube = Shape(PrimitiveType.Cube, "Floating cube",
                new Vector3(0.6f, GroundY + 3.6f, wallZ + 6.5f), Vector3.one * 1.5f, 0.9f); // 1.5 m wide
            GameObject smallCube = Shape(PrimitiveType.Cube, "Floating cube",
                new Vector3(-4.4f, GroundY + 5.2f, wallZ + 11f), Vector3.one * 1.1f, 0.9f);  // 1.1 m wide
            floatingCubes.Add(bigCube.transform);
            floatingCubes.Add(smallCube.transform);
        }

        /// <summary>
        /// THE FLOOR: a ground, four invisible edges, and balls with a Rigidbody
        /// (a Rigidbody means: Unity moves it, with gravity, rolling and collisions).
        /// </summary>
        void BuildFloor()
        {
            DeepSpaceMapping m = DeepSpace.Mapping;
            float halfWidth = m.floorWidth * 0.5f;  // metres from the centre to the left / right edge
            float halfDepth = m.floorDepth * 0.5f;  // metres from the centre to the wall / back edge
            GameObject ground = Shape(PrimitiveType.Cube, "Floor ground", new Vector3(0f, GroundY - 0.5f, 0f),
                new Vector3(m.floorWidth, 1f, m.floorDepth), 0.18f);
            ground.layer = DeepSpaceRig.FloorLayer;

            // Edges: 1 m thick, 4 m tall invisible boxes just outside the floor, so the balls stay on it.
            float edgeY = GroundY + 2f;                             // centre height of a 4 m tall box on the ground
            Vector3 sideEdge = new Vector3(1f, 4f, m.floorDepth);   // size of the left and right edges
            Vector3 endEdge = new Vector3(m.floorWidth, 4f, 1f);    // size of the edges at the wall and at the back
            InvisibleWall("Edge left", new Vector3(-halfWidth - 0.5f, edgeY, 0f), sideEdge);
            InvisibleWall("Edge right", new Vector3(halfWidth + 0.5f, edgeY, 0f), sideEdge);
            InvisibleWall("Edge at the wall", new Vector3(0f, edgeY, halfDepth + 0.5f), endEdge);
            InvisibleWall("Edge at the back", new Vector3(0f, edgeY, -halfDepth - 0.5f), endEdge);

            for (int i = 0; i < ballCount; i++)
            {
                float size = ballSize * Random.Range(0.6f, 1.5f); // diameter in metres
                // a random place at least 1 m inside the edges
                // (x first, then z: keep this order to get the same arrangement as before)
                float x = Random.Range(-halfWidth + 1f, halfWidth - 1f);
                float z = Random.Range(-halfDepth + 1f, halfDepth - 1f);
                var place = new Vector3(x, GroundY + size, z);
                GameObject ball = Shape(PrimitiveType.Sphere, "Ball", place, Vector3.one * size, 0.9f);
                ball.layer = DeepSpaceRig.FloorLayer; // floor only: the wall camera does not draw this layer
                Rigidbody body = ball.AddComponent<Rigidbody>(); // <- this one line makes it a physics object
                // Air resistance: a pushed ball slows down and stops. (Unity 6 renamed "drag" to "linearDamping".)
#if UNITY_6000_0_OR_NEWER
                body.linearDamping = body.angularDamping = 0.4f;
#else
                body.drag = body.angularDrag = 0.4f;
#endif
            }
        }

        /// <summary>
        /// A point light, tinted with a person's colour (see lampColour), as a child of <paramref name="parent"/>.
        /// It lights everything up to 8 metres away, in all directions.
        /// </summary>
        void CreateLamp(Transform parent, Participant p)
        {
            Light lamp = new GameObject("Lamp").AddComponent<Light>();
            lamp.transform.SetParent(parent, false);
            lamp.type = LightType.Point;
            // Mostly white light with a little of the person's colour: the scene stays calm and grey, and the
            // small glowing ball and the ring (in the full colour) still say whose lamp it is.
            lamp.color = Color.Lerp(Color.white, p.Color, lampColour);
            lamp.intensity = lampIntensity;
            lamp.range = 8f; // metres
            lamp.renderMode = LightRenderMode.ForcePixel; // always full quality, also with many lamps
            // Shadows take computer time, so only the lamps of the first 6 people throw shadows.
            lamp.shadows = bodies.Count < 6 ? LightShadows.Soft : LightShadows.None;
        }

        // ---- someone arrived: create their body and their two lamps
        void OnEntered(Participant p)
        {
            // FLOOR: an invisible capsule, 2 m tall, standing on the ground under the person.
            // "Kinematic" = physics does not move it, WE move it (in FixedUpdate), and it pushes the balls on its way.
            var bodyObject = new GameObject($"Body {p.Number}");
            bodyObject.transform.SetParent(transform, false);
            bodyObject.transform.position = p.WorldPosition + Vector3.up * GroundY;
            CapsuleCollider capsule = bodyObject.AddComponent<CapsuleCollider>();
            capsule.radius = pushRadius; // metres
            capsule.height = 2f;         // metres
            capsule.center = Vector3.up; // 1 m up, so the capsule stands on the ground
            Rigidbody body = bodyObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            CreateLamp(bodyObject.transform, p);

            // WALL: a small glowing ball in the hall, with a lamp inside
            GameObject glow = Shape(PrimitiveType.Sphere, $"Hall lamp {p.Number}", Vector3.zero,
                Vector3.one * 0.45f, 1f); // 45 cm across
            Destroy(glow.GetComponent<Collider>()); // nothing should bump into it
            Renderer glowRenderer = glow.GetComponent<Renderer>();
            glowRenderer.sharedMaterial = KitDraw.Material(p.Color); // flat colour, not lit
            // no shadow from the ball itself, or it would block the light of its own lamp
            glowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            CreateLamp(glow.transform, p);

            bodies[p.Id] = body;
            hallLamps[p.Id] = glow.transform;
        }

        // ---- someone left: remove their things (each lamp is a child of one of these two objects and goes with it)
        void OnExited(Participant p)
        {
            if (!bodies.ContainsKey(p.Id)) return;
            Destroy(bodies[p.Id].gameObject);
            bodies.Remove(p.Id);
            Destroy(hallLamps[p.Id].gameObject);
            hallLamps.Remove(p.Id);
        }

        // ---- every frame: move the lamps, turn the cubes
        void Update()
        {
            foreach (Participant p in DeepSpace.Participants)
            {
                if (!bodies.ContainsKey(p.Id)) continue;

                // the floor lamp: lampHeight metres above the person's feet (it is the body's only child)
                bodies[p.Id].transform.GetChild(0).localPosition = Vector3.up * lampHeight;

                // the hall lamp: same x as the person; 1 m further from the wall = 1.5 m deeper into the hall
                float depthInHall = 1f + p.DistanceToWall * 1.5f; // metres behind the wall
                float hallZ = DeepSpace.Mapping.WallZ + depthInHall;
                hallLamps[p.Id].position = new Vector3(p.FloorPosition.x, GroundY + lampHeight, hallZ);
            }

            Vector3 turnSpeed = new Vector3(8f, 12f, 0f); // degrees per second around x and y
            foreach (Transform cube in floatingCubes) cube.Rotate(turnSpeed * Time.deltaTime);
        }

        // ---- every physics step (50 times per second): move the bodies.
        // MovePosition (instead of setting the position) lets a body push things on its way.
        void FixedUpdate()
        {
            foreach (Participant p in DeepSpace.Participants)
                if (bodies.ContainsKey(p.Id)) bodies[p.Id].MovePosition(p.WorldPosition + Vector3.up * GroundY);
        }

        // ---- after the rig has placed its flat (orthographic) wall camera: make it a perspective camera,
        // for this scene only. The camera steps back from the wall until its view is exactly as tall as the wall,
        // so the wall becomes a "window" into the hall.
        void LateUpdate()
        {
            DeepSpaceMapping m = DeepSpace.Mapping;
            if (DeepSpace.Rig == null || DeepSpace.Rig.WallCamera == null) return; // no rig: Start already warned
            Camera wallCamera = DeepSpace.Rig.WallCamera;
            float halfAngle = wallFieldOfView * 0.5f * Mathf.Deg2Rad;          // half the opening angle, in radians
            float distance = m.wallHeight * 0.5f / Mathf.Tan(halfAngle);       // metres in front of the wall
            wallCamera.orthographic = false;
            wallCamera.fieldOfView = wallFieldOfView;
            wallCamera.transform.position = new Vector3(0f, m.wallHeight * 0.5f, m.WallZ - distance);
            // draw only what is behind the wall (and the caption, 6 cm in front of it)
            wallCamera.nearClipPlane = distance - 0.2f;
        }
    }
}
