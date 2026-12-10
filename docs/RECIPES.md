# Recipes

Short code snippets for common tasks. Each recipe states where to paste it.

## Before you start: a project script

1. Choose **Deep Space Kit › New Project…**, enter a name (e.g. `FloorPoem`) and click **Create**. The kit creates
   `Assets/Projects/FloorPoem/` with a scene and a script `FloorPoem`, attached to the object **Content**.
   A copy made with **Deep Space Kit › Duplicate This Example…** has its script on **Example**: read **Example**
   wherever a recipe says **Content**.
2. Open `FloorPoem.cs` in the code editor (double-click it in the Project window).
3. Paste at the place the recipe names. A copy of Empty Project marks these places with `// (A)` … `// (F)` comments (shortened):

```csharp
public class FloorPoem : MonoBehaviour
{
    [Header("Parameters")]
    // ... the public settings ...
    // (A) settings ("fields") go here, below the public ones

    void Start()                                    // (B) runs once, when Play starts
    {
        // (B) add Start lines here
        // Additional Start lines go ABOVE this line
        if (DeepSpace.MissingRig(this)) return;                          // no rig in the scene: stop here
        DeepSpace.Tracking.ParticipantEntered += OnParticipantEntered;   // these lines connect (C) and (F)
        DeepSpace.Tracking.ParticipantExited += OnParticipantExited;     // to the kit (see recipe 0)
        foreach (Participant p in DeepSpace.Participants) OnParticipantEntered(p);
    }

    void OnDestroy()                                // when the scene closes: disconnect them again
    {
        if (DeepSpace.Tracking == null) return;
        DeepSpace.Tracking.ParticipantEntered -= OnParticipantEntered;
        DeepSpace.Tracking.ParticipantExited -= OnParticipantExited;
    }

    void OnParticipantEntered(Participant p)        // (C) runs once, when a person steps onto the floor
    {
    }

    void Update()                                   // runs every frame (about 60 times a second)
    {
        foreach (Participant p in DeepSpace.Participants)
        {
            // (D) INSIDE THE LOOP: runs for every person, every frame
        }
        // (E) AFTER THE LOOP: runs once per frame
    }

    void OnParticipantExited(Participant p)         // (F) runs once, when a person leaves
    {
    }
}
```

**Copies of examples.** Copies made with **Duplicate This Example** have both event methods, connected at the end of
`Start`. **In copies of 03, 10 and 11, (C) is `OnEntered` and (F) is `OnExited`; in copies of 04, 08 and 09, (F) is
`OnExited`. Paste there; do not do recipe 0.**
A note above `Start` in the copy says the same. A script without `OnParticipantEntered` / `OnParticipantExited` needs
[recipe 0](#0-get-enter-and-leave-events-in-any-script) first. Recipes **3** and **9** need the Empty Project template.
In a copy, (D) and (E) mean the `foreach (Participant p in DeepSpace.Participants)` loop in its `Update`; if there
is none (07), copy the empty loop from the Empty Project template into `Update`.

**Namespaces.** Copies made by the kit already have them. Another script needs `using System.Collections.Generic;`,
`using DeepSpaceKit;` and `using DeepSpaceKit.Examples;` at the top.

**Pasting.** Paste inside the `{ }` of the place, e.g. before the closing `}`. In (B) `Start`, paste **above**
`// Additional Start lines go ABOVE this line`: the lines after it call (C) for people already on the floor, so
everything (C) uses must exist first. Save (Ctrl+S) and press Play once Unity has compiled. A red Console error
usually means a missing `;`, a missing `}`, or a recipe pasted outside its `{ }`.

> **Parameters values are stored in the scene** and override the number in the code. To apply a changed default,
> edit the value in the Inspector and save the scene, or use the component's **⋮ › Reset**.
> Unity discards changes made during Play mode.

`p` is "this person". Positions are in metres. Floor: x −8 … +8 (left → right), z −4.5 (far edge) … +4.5 (wall).
Wall: x −8 … +8, y 0 … 9 (height above the floor).

**Testing** (Play mode, mouse over the floor): hold the left button = a person at the mouse; right-click = a person who
stays (right-click again removes it); **Shift + 1 … 9** = that many walkers, **Shift + 0** = none.

Recipes 0–14 compile as written; 1–12 were also pasted together into one copy of the Empty Project template. Recipes 13 and 14
are compile-checked only, not yet watched in Play.

| # | Recipe |
|---|---|
| 0 | [Get enter and leave events in any script](#0-get-enter-and-leave-events-in-any-script) |
| 1 | [Do something when a person enters or leaves](#1-do-something-when-a-person-enters-or-leaves) |
| 2 | [Put an object under each person](#2-put-an-object-under-each-person) |
| 3 | [Change colour by speed](#3-change-colour-by-speed) (needs the Empty Project template) |
| 4 | [Something happens when two people are close](#4-something-happens-when-two-people-are-close) |
| 5 | [Count people and show it on the wall](#5-count-people-and-show-it-on-the-wall) |
| 6 | [Make the wall react to the person nearest to it](#6-make-the-wall-react-to-the-person-nearest-to-it) |
| 7 | [Play a sound when someone enters](#7-play-a-sound-when-someone-enters) |
| 8 | [Spawn a prefab at a person's position](#8-spawn-a-prefab-at-a-persons-position) |
| 9 | [Add a "Parameters" slider](#9-add-a-parameters-slider) (needs the Empty Project template) |
| 10 | [Trigger something from a place on the floor](#10-trigger-something-from-a-place-on-the-floor) |
| 11 | [Leave a trail of dots behind people](#11-leave-a-trail-of-dots-behind-people) |
| 12 | [Change the wall's background with the number of people](#12-change-the-walls-background-with-the-number-of-people) |
| 13 | [Emit a burst when someone enters](#13-emit-a-burst-when-someone-enters) |
| 14 | [Draw a line from each person to a point on the wall](#14-draw-a-line-from-each-person-to-a-point-on-the-wall) |

## 0. Get enter and leave events in any script

The script is notified once when a person arrives and once when they leave (a copy of Empty Project already has this).
**Where:** the first block at the **end** of (B) `Start`; the three methods inside the class, next to `Start()`.

```csharp
// (B) the END of Start: "kit, call my two methods when someone arrives or leaves"
// Additional Start lines go ABOVE this line
if (DeepSpace.MissingRig(this)) return;                          // no rig in the scene: one warning, no errors
DeepSpace.Tracking.ParticipantEntered += OnParticipantEntered;
DeepSpace.Tracking.ParticipantExited += OnParticipantExited;
// people who were already on the floor before this script started get their turn too
foreach (Participant p in DeepSpace.Participants) OnParticipantEntered(p);

// inside the class, next to Start(): the two places (C) and (F), and the clean-up
void OnParticipantEntered(Participant p)        // (C) once, when a person steps onto the floor
{
}

void OnParticipantExited(Participant p)         // (F) once, when a person leaves
{
}

void OnDestroy()                                // when the scene closes: "kit, stop calling me"
{
    if (DeepSpace.Tracking == null) return;
    DeepSpace.Tracking.ParticipantEntered -= OnParticipantEntered;
    DeepSpace.Tracking.ParticipantExited -= OnParticipantExited;
}
```

**Result:** the empty places (C) and (F). To check, put `Debug.Log("hello " + p.Number);` into (C) and hold the mouse
on the floor.

- If the script already has `OnDestroy`, put the three `-=` lines into it. Without them, the kit calls a destroyed
  script after a scene change.
- The `foreach` line calls (C) at once for people already on the floor: whatever (C) uses must exist by then, or Unity
  stops with a `NullReferenceException`.
- The file needs `using DeepSpaceKit;` (or `namespace DeepSpaceKit.Examples`, as in the kit's scripts).

## 1. Do something when a person enters or leaves

A greeting on the wall when someone arrives, a goodbye when they leave.
**Where:** the first block in (C) `OnParticipantEntered`, the second in (F) `OnParticipantExited`.

```csharp
// (C) OnParticipantEntered
TextMesh hello = KitDraw.Label(transform, "hello", "hello " + p.Number, 0.6f, p.Color, Surface.Wall);
hello.transform.position = KitDraw.OnSurface(Surface.Wall, 0f, 5f);  // wall centre, 5 m above the floor
FadeOut.After(hello.gameObject, 2f);                                    // fades away after 2 seconds

// (F) OnParticipantExited
TextMesh bye = KitDraw.Label(transform, "bye", "bye " + p.Number, 0.6f, p.Color, Surface.Wall);
bye.transform.position = KitDraw.OnSurface(Surface.Wall, 0f, 5f);
FadeOut.After(bye.gameObject, 2f);
```

**Result:** "hello 1" on the wall in the person's colour, "bye 1" on leaving. `0.6f` is the letter height in metres.

## 2. Put an object under each person

A flat coloured block follows each person. **Where:** the first line in (A), the next block in (C), the last in (F).

```csharp
// (A) top of the class
readonly Dictionary<int, GameObject> things = new Dictionary<int, GameObject>();

// (C) OnParticipantEntered
GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
cube.transform.localScale = new Vector3(0.6f, 0.1f, 0.6f);    // 60 cm wide, 10 cm high
cube.GetComponent<Renderer>().material.color = p.Color;
cube.AddComponent<FollowParticipant>().Init(p, 0.05f);         // stays on the person, 5 cm up
things[p.Id] = cube;

// (F) OnParticipantExited
if (things.TryGetValue(p.Id, out GameObject cube)) Destroy(cube);
things.Remove(p.Id);
```

**Result:** a square under every person, removed when they leave. `things` maps each person's id to their cube.
Keep floor objects flat: the floor camera only sees things lower than 20 cm.

## 3. Change colour by speed

A person's ring is blue while standing and red when running. **Needs the Empty Project template** (a copy made with New Project…).

**Where:** (D) inside the loop, **instead of** the line `PersonTags.SetColor(onFloor, ringColor);`
(it is inside `if (floorObjects.TryGetValue(...)) { … }`).
The ring then ignores **Ring Colour** and **Use Each Persons Colour**.

```csharp
float fast = Mathf.Clamp01(p.Speed / 2f);                // 0 = standing, 1 = 2 m/s or faster
PersonTags.SetColor(onFloor, Color.Lerp(Color.blue, Color.red, fast));
```

**Result:** slow mouse: blue; fast: red. `Color.Lerp(a, b, t)` mixes `a` (t = 0) and `b` (t = 1); walking is about
1–1.5 m/s. With `p.Age / 30f` instead of `p.Speed / 2f`, the ring turns red over the first 30 seconds.

## 4. Something happens when two people are close

"together" on the wall while any two people stand closer than 1 m. **Where:** (A), (B) `Start`, (E) after the loop.

```csharp
// (A) top of the class
TextMesh togetherText;

// (B) Start, ABOVE the line "Additional Start lines go ABOVE this line"
togetherText = KitDraw.Label(transform, "together", "", 0.8f, Color.white, Surface.Wall);
togetherText.transform.position = KitDraw.OnSurface(Surface.Wall, 0f, 5f);

// (E) Update, after the loop
IReadOnlyList<Participant> people = DeepSpace.Participants;
bool someoneClose = false;
for (int i = 0; i < people.Count; i++)
    for (int j = i + 1; j < people.Count; j++)                   // every pair once
        if (people[i].DistanceTo(people[j]) < 1f) someoneClose = true;   // closer than 1 metre
togetherText.text = someoneClose ? "together" : "";
```

**Result:** right-click to place a person, then move the mouse person close to it. Example 07 draws lines between close people.

## 5. Count people and show it on the wall

A big "3 people" in the middle of the wall. **Where:** (A), (B) `Start`, (E) after the loop.

```csharp
// (A) top of the class
TextMesh countText;

// (B) Start, ABOVE the line "Additional Start lines go ABOVE this line"
countText = KitDraw.Label(transform, "count", "", 2f, Color.white, Surface.Wall);
countText.transform.position = KitDraw.OnSurface(Surface.Wall, 0f, 4.5f);   // the middle of the wall

// (E) Update, after the loop
int count = DeepSpace.Participants.Count;
countText.text = count == 1 ? "1 person" : count + " people";
```

**Result:** the number follows the people (**Shift + 1 … 9** for walkers).

## 6. Make the wall react to the person nearest to it

A circle on the wall follows whoever is closest to the wall and glows brighter the closer they get.
**Where:** (A), (B) `Start`, (E) after the loop.

```csharp
// (A) top of the class
MeshRenderer spot;

// (B) Start, ABOVE the line "Additional Start lines go ABOVE this line"
spot = KitDraw.Disc(transform, "spot", 1.5f, Color.white, Surface.Wall);    // 1.5 m radius

// (E) Update, after the loop
Participant nearest = null;
foreach (Participant person in DeepSpace.Participants)
    if (nearest == null || person.DistanceToWall < nearest.DistanceToWall) nearest = person;
spot.enabled = nearest != null;                                              // nobody there: hide it
if (nearest != null)
{
    spot.transform.position = DeepSpace.Mapping.FloorToWallAbove(nearest.FloorPosition, 4.5f);
    float closeness = 1f - nearest.DistanceToWall / DeepSpace.Mapping.floorDepth;   // 1 = at the wall, 0 = far edge
    KitDraw.SetColor(spot, KitPalette.WithAlpha(nearest.Color, closeness));
}
```

**Result:** moving towards the top edge of the floor view (the wall side) brightens the circle in front.
`FloorToWallAbove` = the point on the wall in front of a floor spot.

## 7. Play a sound when someone enters

A short ping per new person, a different note each; no sound file needed. **Where:** (A), (B) `Start`, (C).

```csharp
// (A) top of the class
AudioSource speaker;

// (B) Start, ABOVE the marked line: make a speaker and compute a quarter second of a 660 Hz tone that fades out
speaker = gameObject.AddComponent<AudioSource>();
float[] samples = new float[11025];                       // a quarter of a second (44100 samples per second)
for (int i = 0; i < samples.Length; i++)
    samples[i] = Mathf.Sin(i * 2f * Mathf.PI * 660f / 44100f) * (1f - i / (float)samples.Length);
speaker.clip = AudioClip.Create("ping", samples.Length, 1, 44100, false);
speaker.clip.SetData(samples, 0);

// (C) OnParticipantEntered
speaker.pitch = 1f + (p.Number % 5) * 0.25f;   // each person a slightly different note
speaker.PlayOneShot(speaker.clip);
```

**With a sound file** (`.wav`, `.mp3` or `.ogg` in the Project window), use this instead and drag the file onto
**Enter Sound** in the Inspector:

```csharp
// (A) top of the class: the sound appears as a slot in the Inspector; drag the file onto it
public AudioClip enterSound;
AudioSource speaker;

// (B) Start, ABOVE the line "Additional Start lines go ABOVE this line"
speaker = gameObject.AddComponent<AudioSource>();

// (C) OnParticipantEntered
if (enterSound != null) speaker.PlayOneShot(enterSound);
```

## 8. Spawn a prefab at a person's position

A prefab appears where a person steps in and disappears after 5 s. First make the prefab: build an object (e.g. a
cylinder scaled to 0.5 × 0.05 × 0.5), drag it from the Hierarchy into the Project window, delete it from the scene.
**Where:** (A), (C) `OnParticipantEntered`.

```csharp
// (A) top of the class: two slots in the Inspector
[Tooltip("Drag a prefab from the Project window here.")]
public GameObject myPrefab;
[Tooltip("Seconds until a spawned copy is removed again. 0 = never.")]
public float lifetimeSeconds = 5f;

// (C) OnParticipantEntered
if (myPrefab != null)                                                  // nothing dragged in yet: do nothing
{
    GameObject copy = Instantiate(myPrefab, p.WorldPosition, Quaternion.identity, transform);
    if (lifetimeSeconds > 0f) Destroy(copy, lifetimeSeconds);
}
```

**Then** select **Content** and drag the prefab onto **My Prefab**. Sizes are metres; on the floor keep it below 20 cm
(the floor camera looks down from 50 cm). For the wall, use `DeepSpace.Mapping.FloorToWallAbove(p.FloorPosition, 3f)`
as the position (3 m up, in front of the person).

## 9. Add a "Parameters" slider

A value to drag in the Inspector during Play: how much the wall lights pulse. **Needs the Empty Project template**; the first
block (the two sliders) works in any script.

**Where:** (A) next to the other "Parameters" fields; the second block in (D), **instead of** the two lines
`float diameter = wallLightRadius * 2f;` and `onWall.transform.localScale = new Vector3(diameter, diameter, 1f);`.

```csharp
// (A) top of the class
[Tooltip("How much the wall light pulses, in metres. 0 = not at all.")]
[Range(0f, 2f)] public float pulseSize = 0.5f;
[Tooltip("Pulses per second.")]
[Range(0.1f, 5f)] public float pulseSpeed = 1f;

// (D) inside the loop, inside if (wallObjects.TryGetValue(...)) { … }
float radius = 0.3f + pulseSize * (0.5f + 0.5f * Mathf.Sin(Time.time * pulseSpeed * 2f * Mathf.PI));
onWall.transform.localScale = new Vector3(radius * 2f, radius * 2f, 1f);   // a disc's scale = its diameter
```

**Result:** sliders **Pulse Size** and **Pulse Speed** on **Content**, live during Play.

- `public` shows a value in the Inspector; `[Range(min, max)]` makes a slider; `[Tooltip("…")]` adds hover text;
  `[Header("…")]` titles a group.
- Only values read in `Update()` change things during Play; values read in `Start()` apply at the next Play.
- To keep values changed during Play: before stopping, **⋮ › Copy Component**; after stopping, **Paste Component Values**.

## 10. Trigger something from a place on the floor

A ring on the floor; while anybody stands in it, the wall glows orange. **Where:** (A), (B) `Start`, (E) after the loop.

```csharp
// (A) top of the class
public Vector2 hotspot = new Vector2(4f, 2f);   // floor metres: 4 m right of centre, 2 m towards the wall
public float hotspotRadius = 1f;               // metres
MeshRenderer wallGlow;

// (B) Start, ABOVE the line "Additional Start lines go ABOVE this line"
KitDraw.Ring(transform, "hotspot", hotspotRadius, 0.03f, Color.white, Surface.Floor).transform.position = KitDraw.OnSurface(Surface.Floor, hotspot.x, hotspot.y);
wallGlow = KitDraw.Rect(transform, "wall glow", new Vector2(16f, 9f), Color.clear, Surface.Wall);
wallGlow.transform.position = KitDraw.OnSurface(Surface.Wall, 0f, 4.5f, 1f);   // covers the whole wall

// (E) Update, after the loop
bool someoneThere = false;
foreach (Participant person in DeepSpace.Participants)
    if (person.DistanceTo(hotspot) < hotspotRadius) someoneThere = true;
KitDraw.SetColor(wallGlow, someoneThere ? new Color(1f, 0.5f, 0f, 0.6f) : Color.clear);   // orange, a bit see-through
```

**Result:** the wall turns orange while someone is in the ring. Several zones with enter / leave events: example 05.

## 11. Leave a trail of dots behind people

Each person drops a dot four times a second; each dot disappears after 6 s. **Where:** (A), (E) after the loop.

```csharp
// (A) top of the class
float nextDrop;   // the time (in seconds) of the next drop

// (E) Update, after the loop
if (Time.time >= nextDrop)
{
    nextDrop = Time.time + 0.25f;                                   // 4 times per second
    foreach (Participant person in DeepSpace.Participants)
    {
        MeshRenderer dot = KitDraw.Disc(transform, "dot", 0.08f, person.Color, Surface.Floor);
        dot.transform.position = person.WorldPosition + Vector3.up * 0.01f;
        Destroy(dot.gameObject, 6f);                                // gone after 6 seconds
    }
}
```

**Result:** dotted paths; faster walking spaces the dots further apart. `Time.time` = seconds since Play started.
Smooth trails with a `TrailRenderer`: example 09.

## 12. Change the wall's background with the number of people

An empty room has a black wall; more people make it deeper violet. **Where:** (E) after the loop.

```csharp
float full = Mathf.Clamp01(DeepSpace.Participants.Count / 10f);   // 0 = empty, 1 = 10 people or more
if (DeepSpace.Rig != null)
    DeepSpace.Rig.WallCamera.backgroundColor = Color.Lerp(Color.black, new Color(0.2f, 0.1f, 0.6f), full);
```

**Result:** **Shift + 1**, **5**, **9** brighten the wall step by step. Colours are red, green, blue from 0 to 1
(`new Color(1f, 0.5f, 0f)` = orange). Use `FloorCamera` for the floor.

## 13. Emit a burst when someone enters

Dots in the person's colour fly out from their feet and fade. **Where:** (A), (B) `Start` (above the marked line), (C).

```csharp
// (A) top of the class
ParticleSystem burst;

// (B) Start, ABOVE the line "Additional Start lines go ABOVE this line"
burst = ExampleSetup.CreateParticles(transform, "Burst", Surface.Floor, 2000);   // up to 2000 dots at a time

// (C) OnParticipantEntered
for (int i = 0; i < 40; i++)                                                  // 40 dots per person
{
    Vector2 away = Random.insideUnitCircle.normalized * Random.Range(1f, 3f);  // a direction on the floor, 1–3 m/s
    burst.Emit(new ParticleSystem.EmitParams
    {
        position = p.WorldPosition + Vector3.up * 0.03f,                       // at the feet, 3 cm above the floor
        velocity = new Vector3(away.x, 0f, away.y),                            // flat: y = 0 keeps it on the floor
        startColor = p.Color,
        startSize = Random.Range(0.05f, 0.15f),                                // metres
        startLifetime = Random.Range(0.5f, 1.2f),                              // seconds
    }, 1);
}
```

**Result:** a ring of dots that fades within about a second. `ExampleSetup.CreateParticles` makes a particle system
on one surface that emits only on `Emit` (example 09's sparks). More dots: raise `40`; softer: `Random.Range(0.3f, 1f)`.

- On the wall: `Surface.Wall`, `position = DeepSpace.Mapping.FloorToWallAbove(p.FloorPosition, 3f)` and
  `velocity = new Vector3(away.x, away.y, 0f)`.
- `ExampleSetup` is in `DeepSpaceKit.Examples`; a new script needs `using DeepSpaceKit.Examples;`.

## 14. Draw a line from each person to a point on the wall

A line in each person's colour runs from their feet over the edge and up to one point on the wall. Floor and wall
have separate cameras, so it is two lines meeting at the edge. The meeting point: fold the wall down flat beyond the
floor (the point lies `wallPoint.y` m past the edge), draw a straight line from the feet, and take where it crosses
the edge. **Where:** (A), (C), (D) inside the loop, (F).

```csharp
// (A) top of the class
[Tooltip("The point on the wall: x = metres right of the centre, y = metres above the floor.")]
public Vector2 wallPoint = new Vector2(0f, 6f);
readonly Dictionary<int, LineRenderer[]> lines = new Dictionary<int, LineRenderer[]>();

// (C) OnParticipantEntered: two lines per person, 4 cm wide, one on the floor and one on the wall
lines[p.Id] = new[]
{
    KitDraw.Line(transform, "line on the floor " + p.Number, p.Color, 0.04f, Surface.Floor),
    KitDraw.Line(transform, "line on the wall " + p.Number, p.Color, 0.04f, Surface.Wall),
};

// (D) inside the loop
if (lines.TryGetValue(p.Id, out LineRenderer[] pair))
{
    float edge = DeepSpace.Mapping.WallZ;            // z of the floor's edge at the wall (4.5 m); the wall stands there
    Vector2 feet = p.FloorPosition;                  // x = right of centre, y = towards the wall (metres)
    // folded flat, the wall point is wallPoint.y metres beyond the edge; t = how far along the line the edge is
    float t = (edge - feet.y) / Mathf.Max(0.001f, edge + wallPoint.y - feet.y);
    float cornerX = Mathf.Lerp(feet.x, wallPoint.x, t);                       // where the line crosses the edge
    pair[0].SetPosition(0, KitDraw.OnSurface(Surface.Floor, feet.x, feet.y)); // floor: feet → edge
    pair[0].SetPosition(1, KitDraw.OnSurface(Surface.Floor, cornerX, edge));
    pair[1].SetPosition(0, KitDraw.OnSurface(Surface.Wall, cornerX, 0f));     // wall: bottom edge → the point
    pair[1].SetPosition(1, KitDraw.OnSurface(Surface.Wall, wallPoint.x, wallPoint.y));
}

// (F) OnParticipantExited
if (lines.TryGetValue(p.Id, out LineRenderer[] gone))
{
    Destroy(gone[0].gameObject);
    Destroy(gone[1].gameObject);
}
lines.Remove(p.Id);
```

**Result:** lines to the point 6 m up the middle of the wall; walking sideways slides the corner along the edge.
**Wall Point** moves the point during Play. `Dictionary` needs `using System.Collections.Generic;` (the Empty Project template has it).

## Reference

- `DeepSpace.Participants` = everyone on the floor. A person `p`: `p.WorldPosition` (metres), `p.Speed` (m/s),
  `p.Direction`, `p.DistanceToWall` (m), `p.Age` (s), `p.Number`, `p.Color`. All live in example 04.
- `KitDraw` helpers: `Disc`, `Ring`, `Rect`, `RoundedRect`, `Line`, `Segment`, `Arrow`, `Label`, `SetColor`, on
  `Surface.Floor` or `Surface.Wall`; sizes and widths in metres.
- **`KitDraw.OnSurface(surface, a, b)`**: surface coordinates → world position (floor x, z from the floor centre;
  wall x, y with y = height). An optional fourth number lifts the point towards the camera in **millimetres**
  (default `10` = 1 cm); a bigger lift draws on top. **`KitDraw.Lift(surface, mm)`** gives the same offset as a vector.
  Keep floor things below 200 mm.
- **`KitDraw.Line(parent, name, colour, width, surface, points = 2)`** returns a `LineRenderer`: points are world
  positions set with `line.SetPosition(i, …)` (use `KitDraw.OnSurface`); `width` in metres for the whole line;
  rounded ends (`KitDraw.Segment` for square ends); one colour (set `startColor` / `endColor` for a gradient); no
  shadows; on the surface's layer only. A line cannot bend from floor to wall: use one per surface (recipe 14).
- Floor ↔ wall: `DeepSpace.Mapping.FloorToWallAbove(...)` and `FloorToWallUnfolded(...)` (example 08).
- The header comments of example scripts 03–11 end with "TRY CHANGING" and "CHALLENGE" ideas.
