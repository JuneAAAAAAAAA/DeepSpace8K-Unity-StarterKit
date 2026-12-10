// Deep Space 8K Unity Starter Kit
// The room view: a live picture of the Deep Space room in Unity's Game view. It exists only in the Unity Editor.
//
// Why: the normal preview shows the wall and the floor as two flat pictures, one above the other. That is exact,
// but it does not show how the two belong together: the wall STANDS at the far edge of the floor, and the people
// walk ON the floor picture. The room view shows that. You look from the back of the room towards the wall:
//
//          +--------------------------+
//          |           wall           |      the wall picture, standing (16 x 9 m)
//          |                          |
//          +--------------------------+
//         /        o          o        \     the floor picture, lying (16 x 9 m),
//        /        /|\        /|\        \    with a plain figure where every person is
//       +--------------------------------+
//
// How: in the room view the wall camera and the floor camera do not draw into the Game view. Each of them draws its
// whole picture into a texture. Two flat rectangles ("quads") show these textures, one standing and one lying, and
// one more camera (the room camera) looks at them in perspective. The figures are a capsule and a sphere in dark
// grey, 1.7 m tall; they follow DeepSpace.Participants (real tracking, the mouse person and the walkers alike).
// A figure hides most of the ring it stands on, so its number floats above its head, in the person's colour.
// All of this is built far away from the real scene (1000 m to the right), so wall and floor never see it.
//
// On and off: the Tab key steps through wall + floor, wall, floor, room (see KitEditorGuide). The room view is on
// while DeepSpaceRig.EditorPreviewSurfaces is Room. When it is off, nothing of it is drawn and the two cameras draw
// into the Game view again, exactly as before.
//
// In a built app this component is never created (KitHintBar adds it only when Application.isEditor is true), and
// it never switches on outside the Editor (see Allowed). So it cannot appear in an exhibition.
//
// It is a picture to understand the room, not a simulation of the projectors: no light, no shadows, no photo.

using System.Collections.Generic;
using UnityEngine;

namespace DeepSpaceKit
{
    /// <summary>Editor-only room view: the room in perspective with the live wall and floor pictures and one plain figure per person.</summary>
    [AddComponentMenu("")] // not in the Add Component menu: KitHintBar creates it
    public class KitRoomPreview : MonoBehaviour
    {
        /// <summary>Height of a figure in metres (the top of its head).</summary>
        public const float FigureHeight = 1.7f;
        /// <summary>Where the room view is built, in world metres: far to the right of the real scene, so the wall and floor cameras never see it.</summary>
        public static readonly Vector3 StagePosition = new Vector3(1000f, 0f, 0f);
        /// <summary>One line that says what the room view is (shown under the picture, and used in the docs).</summary>
        public const string Explanation = "Room view: wall and floor as they stand in the Deep Space, seen from the back. Grey figure = a person.";

        const int TextureWidth = 1920;                 // pixels of the wall and floor textures (their height follows the surface's shape)
        const float OutlineWidth = 0.04f;              // metres: the thin lines around the two surfaces
        const float NumberHeight = 0.36f;              // metres: letter height of the number above a figure's head
        const float NumberGap = 0.22f;                 // metres: free space between the head and the number
        static readonly Color FigureColour = KitPalette.TextFaint;        // calm dark grey: people in a projection room are silhouettes
        static readonly Color RoomColour = KitPalette.Hex(0x030304);     // the dark room around the two pictures

        /// <summary>The room view of the current scene, or null (always null in a built app).</summary>
        public static KitRoomPreview Instance { get; private set; }

        /// <summary>True while the room view is shown.</summary>
        public bool IsOn { get; private set; }
        /// <summary>How many figures stand in the room view right now (one per person; 0 while it is off).</summary>
        public int FigureCount => figures.Count;
        /// <summary>The camera that looks at the room from the back. Null until the room view was switched on once.</summary>
        public Camera RoomCamera { get; private set; }
        /// <summary>The live pictures of wall and floor (null while the room view is off).</summary>
        public RenderTexture WallPicture { get; private set; }
        public RenderTexture FloorPicture { get; private set; }

        Transform stage;                      // parent of everything in the room view; local positions = room metres
        Transform wallQuad, floorQuad;
        LineRenderer wallOutline, floorOutline;
        Material wallMaterial, floorMaterial, figureMaterial;
        readonly Dictionary<int, Transform> figures = new Dictionary<int, Transform>(); // Participant.Id -> its figure
        readonly List<int> gone = new List<int>();                                       // (reused every frame)

        /// <summary>
        /// The rule for "may the room view be shown?": only in the Unity Editor, never in exhibition mode, and only in the
        /// "stacked" preview (wall and floor in one window). A plain function, so that it can be tested.
        /// </summary>
        public static bool Allowed(bool isEditor, bool exhibitionMode, DisplayLayout layout) => isEditor && !exhibitionMode && layout == DisplayLayout.Stacked;

        void Awake()
        {
            Instance = this;
        }

        // After everything else in the frame: KitEditorGuide (Tab) has decided what the preview shows, and the
        // people have their positions of this frame.
        void LateUpdate()
        {
            DeepSpaceRig rig = DeepSpace.Rig;
            bool wanted = rig != null && rig.EditorPreviewSurfaces == DeepSpaceRig.PreviewSurfaces.Room
                          && Allowed(Application.isEditor, rig.ExhibitionMode, rig.ActiveLayout)
                          && rig.WallCamera != null && rig.FloorCamera != null;
            if (wanted && !IsOn) SwitchOn(rig);
            if (!wanted && IsOn) SwitchOff();
            if (!IsOn) return;

            PlaceRoom(rig.Mapping);
            RoomCamera.rect = rig.EditorRoomRect;
            FollowPeople();
        }

        void OnDisable()
        {
            if (IsOn) SwitchOff();
        }

        void OnDestroy()
        {
            if (stage != null) Destroy(stage.gameObject);
            if (Instance == this) Instance = null;
        }

        // ---------------------------------------------------------------- on and off

        /// <summary>Sends the wall and floor cameras into two textures and shows the room.</summary>
        void SwitchOn(DeepSpaceRig rig)
        {
            if (stage == null) BuildStage();
            DeepSpaceMapping m = rig.Mapping;
            // The textures have the shape of the surfaces (16 x 9 m -> 1920 x 1080 pixels), so nothing is stretched.
            WallPicture = NewPicture("Room view: wall picture", Mathf.RoundToInt(TextureWidth * m.wallHeight / m.wallWidth));
            FloorPicture = NewPicture("Room view: floor picture", Mathf.RoundToInt(TextureWidth * m.floorDepth / m.floorWidth));
            rig.WallCamera.targetTexture = WallPicture;
            rig.FloorCamera.targetTexture = FloorPicture;
            wallMaterial.mainTexture = WallPicture;
            floorMaterial.mainTexture = FloorPicture;

            stage.gameObject.SetActive(true);
            IsOn = true;
            rig.FitStackedPreview(); // the rig gives both cameras their whole texture, and the room its place in the Game view
        }

        /// <summary>Removes the figures and lets the wall and floor cameras draw into the Game view again.</summary>
        void SwitchOff()
        {
            IsOn = false;
            foreach (Transform figure in figures.Values) if (figure != null) Destroy(figure.gameObject);
            figures.Clear();
            if (stage != null) stage.gameObject.SetActive(false);

            DeepSpaceRig rig = DeepSpace.Rig;
            if (rig != null)
            {
                if (rig.WallCamera != null) rig.WallCamera.targetTexture = null;
                if (rig.FloorCamera != null) rig.FloorCamera.targetTexture = null;
                if (rig.EditorPreviewSurfaces != DeepSpaceRig.PreviewSurfaces.Room && rig.ActiveLayout == DisplayLayout.Stacked)
                    rig.FitStackedPreview(); // back to the two flat pictures in this same frame
            }
            if (WallPicture != null) { WallPicture.Release(); Destroy(WallPicture); WallPicture = null; }
            if (FloorPicture != null) { FloorPicture.Release(); Destroy(FloorPicture); FloorPicture = null; }
        }

        static RenderTexture NewPicture(string pictureName, int height)
        {
            // Smooth edges (anti-aliasing), and smaller copies of the picture ("mipmaps") so that the floor, which is seen
            // at a flat angle, does not flicker.
            return new RenderTexture(TextureWidth, Mathf.Max(16, height), 24)
            {
                name = pictureName,
                antiAliasing = 4,
                useMipMap = true,
                autoGenerateMips = true,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
            };
        }

        // ---------------------------------------------------------------- the room

        /// <summary>Creates the objects of the room view once: two quads, two outlines and the room camera. They exist only while playing.</summary>
        void BuildStage()
        {
            stage = new GameObject("Room View (Editor only)").transform;
            stage.position = StagePosition;

            // "Unlit" = drawn in its own colours, no light needed.
            wallMaterial = new Material(Shader.Find("Unlit/Texture"));
            floorMaterial = new Material(Shader.Find("Unlit/Texture"));
            figureMaterial = new Material(Shader.Find("Unlit/Color")) { color = FigureColour };

            wallQuad = NewPart(PrimitiveType.Quad, "Wall picture", wallMaterial);   // stands, faces the room (-z)
            floorQuad = NewPart(PrimitiveType.Quad, "Floor picture", floorMaterial); // lies flat, the top of its picture at the wall
            floorQuad.localRotation = Quaternion.Euler(90f, 0f, 0f);
            // the edges of the two surfaces in their identity colours (violet wall, lime floor), as everywhere in the kit
            wallOutline = NewOutline("Wall edge", KitPalette.Wall);
            floorOutline = NewOutline("Floor edge", KitPalette.Floor);

            RoomCamera = new GameObject("Room Camera").AddComponent<Camera>();
            RoomCamera.transform.SetParent(stage, false);
            RoomCamera.clearFlags = CameraClearFlags.SolidColor;
            RoomCamera.backgroundColor = RoomColour;
            RoomCamera.nearClipPlane = 0.3f;
            RoomCamera.farClipPlane = 80f;   // sees the room view only; the real scene is 1000 m away
            RoomCamera.depth = 50f;          // drawn after the black background of the preview
        }

        /// <summary>
        /// Sizes the room from the room size in the settings (metres) and puts the camera at the back of the room.
        /// Room metres: x = right, y = up, z = towards the wall; (0, 0, 0) = the middle of the floor.
        /// </summary>
        void PlaceRoom(DeepSpaceMapping m)
        {
            float halfWidth = m.floorWidth * 0.5f, halfDepth = m.floorDepth * 0.5f;
            wallQuad.localPosition = new Vector3(0f, m.wallHeight * 0.5f, m.WallZ);
            wallQuad.localScale = new Vector3(m.wallWidth, m.wallHeight, 1f);
            floorQuad.localScale = new Vector3(m.floorWidth, m.floorDepth, 1f);

            float halfWall = m.wallWidth * 0.5f;
            SetOutline(wallOutline, new Vector3(-halfWall, 0f, m.WallZ), new Vector3(-halfWall, m.wallHeight, m.WallZ), new Vector3(halfWall, m.wallHeight, m.WallZ), new Vector3(halfWall, 0f, m.WallZ));
            SetOutline(floorOutline, new Vector3(-halfWidth, 0f, halfDepth), new Vector3(-halfWidth, 0f, -halfDepth), new Vector3(halfWidth, 0f, -halfDepth), new Vector3(halfWidth, 0f, halfDepth));

            // The camera: behind the floor's far edge, above head height, looking a little down at the wall.
            // The numbers are for the 16 x 9 m room and grow with a bigger room.
            float size = Mathf.Max(m.floorWidth, m.wallWidth) / 16f;
            RoomCamera.fieldOfView = 38f;
            RoomCamera.transform.localPosition = new Vector3(0f, 8.8f * size, -halfDepth - 15.5f * size);
            RoomCamera.transform.LookAt(stage.TransformPoint(new Vector3(0f, 2.6f * size, 0.6f)));
        }

        // ---------------------------------------------------------------- the figures

        /// <summary>One figure per person: new people get a figure, people who left lose theirs, everybody else is moved.</summary>
        void FollowPeople()
        {
            IReadOnlyList<Participant> people = DeepSpace.Participants;
            for (int i = 0; i < people.Count; i++)
            {
                Participant person = people[i];
                if (!figures.TryGetValue(person.Id, out Transform figure) || figure == null)
                    figures[person.Id] = figure = NewFigure(person);
                figure.localPosition = new Vector3(person.FloorPosition.x, 0f, person.FloorPosition.y); // floor metres = room metres
                figure.GetChild(0).rotation = RoomCamera.transform.rotation;                           // the number (first child) faces the room camera
            }

            if (figures.Count == people.Count) return; // nobody left
            gone.Clear();
            foreach (int id in figures.Keys)
            {
                bool stillHere = false;
                for (int i = 0; i < people.Count && !stillHere; i++) stillHere = people[i].Id == id;
                if (!stillHere) gone.Add(id);
            }
            foreach (int id in gone)
            {
                if (figures[id] != null) Destroy(figures[id].gameObject);
                figures.Remove(id);
            }
        }

        /// <summary>
        /// A plain figure, <see cref="FigureHeight"/> tall, standing on its own origin: a body (capsule) and a head (sphere),
        /// and the person's number above the head. The body is slim, so that the ring on the floor stays visible around the feet.
        /// </summary>
        Transform NewFigure(Participant person)
        {
            Transform figure = new GameObject("Figure " + person.Number).transform;
            figure.SetParent(stage, false);
            // The number: the figure stands on the number that the floor picture shows inside the ring, so
            // it is repeated here above the head, in the person's own colour. It is kept as the FIRST child (FollowPeople
            // turns it towards the camera). Unity draws this kind of text on top of everything, so it is never hidden.
            TextMesh label = KitDraw.Label(figure, "Number", person.Number.ToString(), NumberHeight, person.Color, Surface.Wall, TextAnchor.LowerCenter, FontStyle.Bold);
            label.gameObject.layer = 0;                                                   // (not a part of the wall picture)
            label.transform.localPosition = new Vector3(0f, FigureHeight + NumberGap, 0f);
            Transform body = NewPart(PrimitiveType.Capsule, "Body", figureMaterial);   // Unity's capsule is 2 units tall
            body.SetParent(figure, false);
            body.localPosition = new Vector3(0f, 0.72f, 0f);
            body.localScale = new Vector3(0.34f, 0.72f, 0.24f);                           // feet at 0 m, shoulders at 1.44 m
            Transform head = NewPart(PrimitiveType.Sphere, "Head", figureMaterial);
            head.SetParent(figure, false);
            head.localScale = Vector3.one * 0.27f;
            head.localPosition = new Vector3(0f, FigureHeight - 0.135f, 0f);             // top of the head at 1.7 m
            return figure;
        }

        // ---------------------------------------------------------------- the mouse in the room view

        /// <summary>
        /// Room view: converts a mouse position (screen pixels) into a floor position in metres, if the mouse points at the
        /// floor picture. So "hold the left mouse button on the floor" works in the room view too.
        /// </summary>
        public static bool TryScreenToFloor(Vector3 screenPosition, out Vector2 floor)
        {
            floor = default;
            if (!TryRay(screenPosition, out Ray ray) || ray.direction.y > -1e-5f) return false; // must look down
            Vector3 hit = ray.origin + ray.direction * (-ray.origin.y / ray.direction.y);       // where the ray meets y = 0
            DeepSpaceMapping m = DeepSpace.Mapping;
            if (Mathf.Abs(hit.x) > m.floorWidth * 0.5f || Mathf.Abs(hit.z) > m.floorDepth * 0.5f) return false;
            floor = new Vector2(hit.x, hit.z);
            return true;
        }

        /// <summary>Room view: converts a mouse position into wall normalized coordinates (0..1, v = 0 at the top), if the mouse points at the wall picture.</summary>
        public static bool TryScreenToWall(Vector3 screenPosition, out Vector2 wallNormalized)
        {
            wallNormalized = default;
            DeepSpaceMapping m = DeepSpace.Mapping;
            if (!TryRay(screenPosition, out Ray ray) || ray.direction.z < 1e-5f) return false;  // must look towards the wall
            Vector3 hit = ray.origin + ray.direction * ((m.WallZ - ray.origin.z) / ray.direction.z); // where the ray meets z = wall
            if (Mathf.Abs(hit.x) > m.wallWidth * 0.5f || hit.y < 0f || hit.y > m.wallHeight) return false;
            wallNormalized = new Vector2(hit.x / m.wallWidth + 0.5f, 1f - hit.y / m.wallHeight);
            return true;
        }

        /// <summary>The line from the room camera through a point of the Game view, in room metres. False if the room view is off or the point is outside its picture.</summary>
        static bool TryRay(Vector3 screenPosition, out Ray ray)
        {
            ray = default;
            if (Instance == null || !Instance.IsOn || !Instance.RoomCamera.pixelRect.Contains(screenPosition)) return false;
            Ray world = Instance.RoomCamera.ScreenPointToRay(screenPosition);
            ray = new Ray(world.origin - Instance.stage.position, world.direction); // (the stage is moved, not turned)
            return true;
        }

        // ---------------------------------------------------------------- small helpers

        /// <summary>A Unity primitive (quad, capsule, sphere) without a collider, as a child of the stage.</summary>
        Transform NewPart(PrimitiveType shape, string partName, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(shape);
            part.name = partName;
            Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(stage, false);
            part.GetComponent<Renderer>().sharedMaterial = material;
            return part.transform;
        }

        LineRenderer NewOutline(string outlineName, Color colour)
        {
            var line = new GameObject(outlineName).AddComponent<LineRenderer>();
            line.transform.SetParent(stage, false);
            line.useWorldSpace = false;
            line.widthMultiplier = OutlineWidth;
            line.numCornerVertices = 4;
            line.numCapVertices = 4;
            line.sharedMaterial = KitDraw.Material(Color.white);
            line.startColor = line.endColor = colour;
            return line;
        }

        static void SetOutline(LineRenderer line, params Vector3[] points)
        {
            line.positionCount = points.Length;
            line.SetPositions(points);
        }
    }
}
