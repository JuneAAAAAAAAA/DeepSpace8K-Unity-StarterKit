# Example guide

The 11 examples, the Start Here menu (00) and the Empty Project are scenes in
`Assets/Samples/Deep Space 8K Starter Kit/1.0.0/Examples/Scenes`, each with one main script in
`Examples/Scripts`. In another project, import them as the package's **Examples** sample
([Quick Start](QUICK_START.md#6-add-the-kit-to-another-project)). Each script opens with a comment: what you see, what it
teaches, values to change and a challenge. Start with **03**; **01** and **02** are venue setup tools.
Clips and screenshots are simulator recordings on a laptop, wall on top, floor below.

## Common to all examples

| Key | Action |
|---|---|
| **1** … **9**, **0** | open example 01 … 09, 10 (11 and Empty Project: click their row in the menu) |
| **Esc** | Start Here menu |
| **H** · **G** · **F1** | data panel · metre grid · list of all keys |
| **F2** | hide / show the help (the panel beside the picture, header "Help · F2 hides", and the hint line) |
| **Tab** | Editor only: wall + floor, wall, floor, room view ([Quick Start](QUICK_START.md#2-press-play), [clip](media/RoomPreview.gif)) |

In a venue build these keys are off; the technician keys stay on ([On site](QUICK_START.md#on-site)). F1 lists all keys, also the simulator keys.

- **Parameters.** In 03–11 and Empty Project the object **Example** (in Empty Project: **Content**) has a **Parameters** group. During Play
  the kit selects it, so the Inspector shows it. Hover a name for its tooltip. Unity discards changes made during Play
  mode: see [Keep changed values](QUICK_START.md#keep-changed-values).
- **Live rows.** The help panel also shows live values: 02 the probe's position in metres, 03 the last arrival or
  departure, 04 the first rows of the data table. In a small Game view these rows are among the first things left out.
- **Copies.** Edit a copy made with **Deep Space Kit › Duplicate This Example…** (03–11, Empty Project; not during Play), not the
  original. Copies go to `Assets/Projects/<name>/` and have a **Show The Example Text On The Wall** checkbox.
- **Generated scenes.** `Packages/com.yenchunlin.deepspace8k-starterkit/Editor/KitSceneBuilder.cs` creates the scenes
  (**Deep Space Kit › Maintainers › Rebuild All Example Scenes**). A rebuild or kit update overwrites them.

| # | Scene | Script | Open with | Walkers at start |
|---|---|---|---|---|
| 00 | `00_StartHere` | `E00_StartHere.cs` | **Esc** | 0 |
| 01 | `01_WallFloorIdentity` | `E01_WallFloorIdentity.cs` | **1** | 0 |
| 02 | `02_CoordinatesAndCalibration` | `E02_CoordinatesAndCalibration.cs` | **2** | 1 |
| 03 | `03_FollowDots` | `E03_FollowDots.cs` | **3** | 3 |
| 04 | `04_DataInspector` | `E04_DataInspector.cs` | **4** | 3 |
| 05 | `05_Zones` | `E05_Zones.cs` | **5** | 4 |
| 06 | `06_AcrossTheSeam` | `E06_AcrossTheSeam.cs` | **6** | 4 |
| 07 | `07_Connections` | `E07_Connections.cs` | **7** | 5 |
| 08 | `08_WallMirror` | `E08_WallMirror.cs` | **8** | 3 |
| 09 | `09_TrailsAndSparks` | `E09_TrailsAndSparks.cs` | **9** | 4 |
| 10 | `10_FallingBalls` | `E10_FallingBalls.cs` | **0** | 3 |
| 11 | `11_Unity3DShowcase` | `E11_Unity3DShowcase.cs` | menu row | 4 |
| + | `EmptyProject` | `MyFirstInteraction.cs` | menu row | 0 |

## 00 · Start Here

![00 Start Here: the wall lists the examples, rings with numbers follow people on the floor](media/00_StartHere.gif)

**Shows:** the wall lists all examples (number, title, one line; the selected row is a white block). The floor says
"Each ring is a person on the floor." and "Hold the left mouse button on the floor to add a person. Press an example's key or
click its row to open it."
**Keys:** a click on a row, or an example's key (1–9, 0); arrow keys select, **Enter** opens.
**Script:** the `entries` list in `E00_StartHere.cs` (scene name, number, title, line). A new entry also needs the
scene in **File › Build Profiles** (Unity 2022.3: **File › Build Settings**).

## 01 · Wall & Floor

![01 Wall & Floor: violet frame and WALL on the wall, lime frame and FLOOR on the floor](media/01_WallFloorIdentity.gif)

**Shows:** **WALL** with a violet frame, **FLOOR** with a lime frame. Each shared edge shows the other surface's
colour: lime along the bottom of the wall, violet along the floor edge at the wall. The frames pulse while the app runs.
**On site:**
- FLOOR on the wall: swap `wallCameraDisplayIndex` and `floorCameraDisplayIndex` in the settings file (no rebuild).
- Writing mirrored or upside down: the projector or graphics output is flipped; change it there. Writing correct but
  positions mirrored: **Shift + X** / **Shift + Y** in 02, or `flipX` / `flipY`.
- Violet floor edge on the far side: the floor picture is turned around. A missing frame side: cropped or shifted.

**Parameters:** **Wall Color**, **Floor Color**, **Pulse** (0 = off). **Script:** `BuildWall()`, `BuildFloor()`.

## 02 · Coordinates & Calibration

![02 Coordinates & Calibration: a probe cross follows the mouse over the metre grid, the wall gives its position in metres](media/02_CoordinatesAndCalibration.gif)

Caption: "Floor positions in metres from the centre." · "Hold the mouse in a corner."

**Shows:** a metre grid and a white probe cross on the floor. The probe follows the mouse, or without a mouse (on site)
the person with the lowest number. The wall gives its position in two lines, "6.4 m right of centre" and
"5.4 m in front of the wall" ("At the centre" near the centre line). **H** shows the same point as numbers (x and z in
metres, raw tracking values). WALL and FLOOR lines and the violet floor edge repeat the check of 01, so 02 also works
in a venue build (**Ctrl+2**). On the right, one quiet line: "Calibration: hold Shift". The full calibration panel
appears only while Shift is held, while the values are CHANGED, or for 5 s after **Shift + P**.

**Calibration keys** (only with **Shift** held; live, not saved):

| Keys | Action | Setting |
|---|---|---|
| **Shift + ← / →** | move 5 cm left / right | `offsetXMeters` |
| **Shift + ↑ / ↓** | move 5 cm towards / away from the wall | `offsetYMeters` |
| **Shift + [** / **]** (German keyboard: **Shift + −** / **+**, or keypad **−** / **+**) | 1 % smaller / bigger | `scaleX`, `scaleY` |
| **Shift + X** / **Shift + Y** | mirror left-right / near-far | `flipX` / `flipY` |
| **Shift + Backspace** | back to the values from the settings file | |
| **Shift + P** | save the values to `CALIBRATION_….txt` next to the app (Editor: Console) | |

On site, with one person on the floor (the probe follows them):

1. The person walks to the right: if the cross moves left, **Shift + X**; towards the wall: if it moves away, **Shift + Y**.
2. The person stands on the floor centre: **Shift + arrows** until the cross is under them.
3. The person stands in a corner: **Shift + [** / **]** until the cross is under them.
4. **Shift + P**, then copy the saved values into the settings file.

After a change the wall says "CHANGED · not saved · Shift + P saves the values to a file". Changes stay until the app
closes or Play stops, also in scenes opened after 02. Copy the saved values into the settings file before a restart.
While Shift is held, the floor corners show the raw values the tracking sends for them.

**Parameters:** **Offset Step** (0.05 m), **Scale Step** (0.01 = 1 %), **Surface Pixels** (3840 × 2160, for the pixel
readout). **Script:** `UpdateProbe()`, `HandleCalibrationKeys()`.

## 03 · Follow Dots

![03 Follow Dots: a numbered ring follows each person, the wall shows how many people are on the floor](media/03_FollowDots.gif)

Caption: "A numbered ring follows every person." · "Press E: two people come and go."

**Shows:** a numbered ring per person; "2 arrives" / "1 leaves" for about 2 s beside the ring (the two newest only).
The wall shows how many people are on the floor. This is the basic loop of most scenes:
arrive → create (`OnEntered`, once) · every frame → move (`Update`) · leave → remove (`OnExited`, once).
Every appearance gets a new number: the tracking does not recognise people.
**Parameters:** **Ring Radius** (0.3 m), **Use Each Persons Colour**, **Ring Colour** (picking one unticks
**Use Each Persons Colour**), **Message Seconds** (2 s).
**Code to change:** the text `p.Number + " arrives"` in `OnEntered()`; `Vector3.up * 0.03f` → `Vector3.forward * 1f`
in `Update()` (the ring floats 1 m in front). Challenge: turn the big number red above 3 people.

## 04 · Data Inspector

![04 Data Inspector: an arrow per person shows walking direction and speed, the wall lists each person's values](media/04_DataInspector.gif)

Caption: "What the kit measures for each person." · "Walk fast, then stand still."

**Shows:** a ring and a velocity arrow per person (longer = faster); the wall lists one row per person:

| Column | Code | Meaning |
|---|---|---|
| left / right | `p.FloorPosition.x` | metres from the floor centre ("2.0 m left"; left is negative in code) |
| from the wall | `p.DistanceToWall` | metres; 0 = at the wall, 9 = far edge |
| speed | `p.Speed` | m/s; walking is about 1–1.5 |
| time here | `p.Age` | seconds since arrival |
| walked | `p.DistanceTravelled` | metres since arrival |

**Parameters:** **Arrow Meters Per Speed** (1), **Text Refresh Rate** (10 per second; 60 flickers), **Rows Shown** (8).
**Code to change:** km/h instead of m/s in `WriteTable()`. Challenge: add a column with `p.HeadingDegrees`.

## 05 · Zones

![05 Zones: four floor circles light up while occupied, each lights a circle on the wall](media/05_Zones.gif)

Caption: "Each zone lights its circle on the wall." · "Hold the mouse inside zone A."

**Shows:** four floor circles, A–D, brighter while occupied; above each, a wall circle that lights up and a count of
people inside. "Inside" = closer to the centre than the radius. An event fires when a zone becomes occupied or empty.
**Parameters:** **Zones** (each **Center** in floor metres, x = right, y = towards the wall, and **Radius**; editable
during Play), **Light Colour**, **Exit Margin** (0.25 m; at 0 a person on the edge makes the zone flicker),
**Fade Speed** (4). Under **Events**: **On Zone Occupied**, **On Zone Emptied** (called with the zone name, no code).
Challenge: a fifth zone "E" in the middle and a word on the wall when all zones are occupied.

## 06 · Across the Seam

![06 Across the Seam: light runs down the wall above each person, crosses the seam and gathers in a glow at their feet](media/06_AcrossTheSeam.gif)

Caption: "Light runs down the wall and across the floor to each person." · "Stand still, then walk sideways."

**Shows:** above each person, a line of light with beads runs down the wall, crosses the seam, slows on the floor and
gathers in a soft glow with rings at the person's feet. Walking on leaves the old glow to fade; when the person
leaves, the glow fades away.
**Idea:** wall and floor are two cameras looking at one 3D world. The wall is the plane z = 4.5 m, the floor the plane
y = 0; they meet at the seam. Each bead is one
GameObject on the Default layer, drawn by both cameras; it only stores how far it has run. `PointOnPath()` turns that
into a 3D point: the first 9 m go down the wall, the rest from the seam to the feet. Nothing is copied between pictures.
**Parameters:** **Bead Rate** (4 beads/s), **Gravity** (6 m/s²; Earth is 9.8), **Glow Size** (1.1 m),
**Fade Seconds** (4 s), **Use Each Persons Colour** (unticked: everything white).
**Code to change:** in `PointOnPath()`, `Vector3.MoveTowards(seam, feet, onFloor)` → `seam + Vector3.back * onFloor`
(the light no longer finds the person). Challenge: run down the wall at a slant, meeting the seam 2 m to the right.

## 07 · Connections

![07 Connections: lines join people who stand close together, the wall shows the same network as a star map](media/07_Connections.gif)

Caption: "A line joins people closer than 3 m." (the value follows **Connect Distance**) · "Move the mouse near another person."

**Shows:** a line between every two people closer than **Connect Distance**; closer = thicker and brighter. The wall
shows the network as a star map: each person is a dot in front of them, higher the further they are from the wall.
Pairs grow fast (10 people = 45 pairs, 30 = 435); the lines are created once and reused.
**Parameters:** **Connect Distance** (3 m), **Max Line Width** (0.08 m), **Line Colour**.
**Code to change:** `0.35f + 0.65f * closeness` → `closeness` in `Update()` (lines fade out at the limit); `0.6f` →
`0f` in `WallPoint()` (a flat row). Challenge: gold lines when everyone is connected to everyone.

## 08 · Wall Mirror

![08 Wall Mirror: a line runs from each person to the wall and up to their twin ring](media/08_WallMirror.gif)

Caption: "Walking back lifts the twin on the wall." · "Press M for another mirror."

**Shows:** a line from each person to the wall and on up to the person's twin ring on the wall. Two mappings; the position along the wall is always the person's x:
- **Unfolded:** the floor folded up onto the wall; 1 m further from the wall = 1 m higher.
- **Above:** straight in front of the person at a fixed height.

**Parameters:** **Mode** (or **M**), **Above Height** (3 m), **Height From Speed** (1, Above mode), **Twin Radius**
(0.3 m); under **More settings**: **Switch Key** (M). Challenge: a third mode "Opposite".

## 09 · Trails & Sparks

![09 Trails & Sparks: fading trails and sparks follow moving people, a wave on the wall grows with movement](media/09_TrailsAndSparks.gif)

Caption: "Trails show each path. Movement feeds the wave." · "Press Shift + 0: the wave calms down."

**Shows:** a fading trail per person, sparks at speed, and one wall wave driven by **Energy** (everyone's speed added
up). A `TrailRenderer` draws the path; a `ParticleSystem` draws many short-lived dots.
**Parameters:** **Trail Seconds** (6 s), **Trail Width** (0.12 m), **Sparks Per Meter** (10; 0 = none),
**Full Energy** (6 m/s); under **More settings**: **Spark Min Speed** (0.4 m/s). **Shift + 0** (simulator) sends the walkers away
and the wave calms down. Challenge: wave colour from calm grey to busy cyan.

## 10 · Falling Balls

![10 Falling Balls: white balls fall down the wall and pile up on the floor; two people are coloured balls in the pile](media/10_FallingBalls.gif)

Caption: "Balls fall down the wall and pile up on the floor." · "Walk into the pile."

**Shows:** wall and floor laid out as one straight, upright surface (as in the stacked preview), like a tall glass: the top of the wall is the top
of the glass, the far edge of the floor its bottom. Balls fall in at the top, run down the wall, cross the seam and
pile up on the floor. Every person is a big coloured ball in the same pile. The physics (Rigidbody, SphereCollider)
runs on that one surface, which stands next to the room (open the Scene tab while playing to watch it); each ball
is then shown twice more, folded onto the wall and onto the floor. While playing, "Example" in the Hierarchy holds
three groups: **Physics**, **Wall copies** and **Floor copies**; select one and press **F** in the Scene view to fly to it.
Example 06 does the opposite: one 3D world with a real corner.
**Parameters:** **Gravity** (4 m/s²), **Drop Rate** (3 balls per second), **Max Balls** (220; then the oldest ball
shrinks away and falls in again), **Ball Size** (0.45 m), **Person Size** (1.1 m).
Challenge: open the bottom of the glass and bring the balls back to the top.

## 11 · Unity 3D Showcase

![11 Unity 3D Showcase: a lit 3D hall on the wall, balls pushed by people on the floor, shadows from a lamp per person](media/11_Unity3DShowcase.gif)

Caption: "Real 3D: lamps, shadows and physics." · "Push a ball, then step back."

**Shows:** the wall is a window into a dark hall with columns, spheres and turning cubes. Each person has a glowing
ball with a lamp in the hall that follows left-right and moves deeper as the person walks away from the wall. On the
floor, people push white balls; the lamps (soft shadows for the first six people) make the balls cast shadows. Four Unity features do the work:
a perspective **Camera** (the rig's wall camera, switched to perspective in `LateUpdate()`), **Light** with soft shadows,
**Rigidbody** (gravity, rolling) and **Collider** (an invisible capsule per person pushes the balls); the light,
the Rigidbody and the capsule are each one `AddComponent<...>()`.
**Parameters:** **Ball Count** (26) and **Ball Size** (0.45 m), used at scene start; **Push Radius** (0.45 m),
**Lamp Intensity** (1.6) and **Lamp Colour** (0.3; 0 = white, 1 = strongly coloured), used when a person arrives;
**Lamp Height** (1.2 m; low = long shadows) and **Wall Field Of View** (50°), live during Play.
Challenge: let the balls roll through the wall into the hall and back.

## Empty Project

![Empty Project: a ring under each person and a round light on the wall in front of them](media/EmptyProject.gif)

Caption: "A ring and a wall light for each person." · "Change the colours under "Parameters"."

**Shows:** a ring under each person and a light on the wall in front of them. Three moments:
arrive → `OnParticipantEntered()` · every frame → `Update()` · leave → `OnParticipantExited()`.
The comment at the top of `MyFirstInteraction.cs` lists the most-used members of `DeepSpace.*`.
**Parameters** (on **Content**): **Use Each Persons Colour**, **Ring Colour** and **Wall Light Colour** (picking one
unticks **Use Each Persons Colour**), **Ring Radius** (0.3 m), **Wall Light Radius** (0.6 m), **Wall Light Height**
(3 m), **Show The Example Text On The Wall** (never shown in an exhibition build).
**Code to change:** add `+ Vector3.up * p.Speed` to the wall light's position in `Update()`. Challenge: grow the light
with `p.Age`.

**New project.** **Deep Space Kit › New Project…** asks for a name (letters and digits, no spaces), copies this scene
and script to `Assets/Projects/<name>/`, adds the scene to the scene list (File › Build Profiles) and opens it. **Duplicate This Example…**
works the same way with a suggested name such as `MyFollowDots`. Next: replace the three TODOs, or use [RECIPES.md](RECIPES.md).
