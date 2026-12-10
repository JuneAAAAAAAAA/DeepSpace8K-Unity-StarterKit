# Deep Space 8K · Unity Starter Kit

by Yenchun Lin

![The Start Here scene in perspective: the example menu on the wall, numbered rings for three people on the floor](docs/images/hero.png)

A Unity starter kit for the Deep Space 8K at the Ars Electronica Center, Linz: a 16 × 9 m wall projection and a
16 × 9 m floor projection with people tracking. It contains a camera rig for both surfaces, TUIO tracking in metres,
a simulator, 11 examples (with a Start Here menu and an empty scene to start from) and a venue build tool.

## Quick start

**Requires:** Unity Hub and Unity 6.3 LTS (6000.3) or newer ([install steps](docs/QUICK_START.md#1-install-and-open)).

1. On this repository page, click **<> Code › Download ZIP** and unzip it.
2. In Unity Hub, click **Projects › Add › Add project from disk** and choose the folder that contains `Assets`.
   The first opening takes a few minutes.
3. Press **Play**. The scene `00_StartHere` shows the wall on top and the floor below.
4. Hold the left mouse button on the floor. A ring appears: the mouse acts as one tracked person.
5. Click a row of the menu, or press **1**–**9** or **0** (= 10), to open an example; 11 and the Empty Project open with a click.
   **Esc** returns to the menu; **F1** lists all keys.

![Quick start in the Unity Editor: Play, hold the mouse on the floor to add a person, 3 opens an example, Shift + 3 adds three walkers, Esc returns to the menu, Stop](docs/media/QuickStart.gif)

Next: [Quick Start](docs/QUICK_START.md) (parameters, copies, venue build) · [Examples](docs/EXAMPLES.md) ·
[Recipes](docs/RECIPES.md)

## Examples

Start with **03**; **01** and **02** are venue setup tools.

| | Example | Topic |
|---|---|---|
| [![00 Start Here: the example menu](docs/media/00_StartHere.gif)](docs/images/00_StartHere.png) | **00 Start Here** | menu: a key or a click opens an example |
| [![01 Wall & Floor: a violet frame around the wall picture, a lime frame around the floor picture](docs/media/01_WallFloorIdentity.gif)](docs/images/01_WallFloorIdentity.png) | **01 Wall & Floor** | which output is the wall, which the floor |
| [![02 Coordinates & Calibration: metre grid and probe cross on the floor](docs/media/02_CoordinatesAndCalibration.gif)](docs/images/02_CoordinatesAndCalibration.png) | **02 Coordinates & Calibration** | positions in metres; on-site calibration |
| [![03 Follow Dots: a numbered ring follows each person](docs/media/03_FollowDots.gif)](docs/images/03_FollowDots.png) | **03 Follow Dots** | arrive → create, move → update, leave → remove |
| [![04 Data Inspector: values of each person with units](docs/media/04_DataInspector.gif)](docs/images/04_DataInspector.png) | **04 Data Inspector** | position, speed, direction, time per person |
| [![05 Zones: floor zones light up when occupied](docs/media/05_Zones.gif)](docs/images/05_Zones.png) | **05 Zones** | floor areas that detect entering and leaving |
| [![06 Across the Seam: light runs down the wall and across the floor](docs/media/06_AcrossTheSeam.gif)](docs/images/06_AcrossTheSeam.png) | **06 Across the Seam** | one object seen by both cameras |
| [![07 Connections: lines between people standing close](docs/media/07_Connections.gif)](docs/images/07_Connections.png) | **07 Connections** | lines between people close together |
| [![08 Wall Mirror: floor positions shown on the wall](docs/media/08_WallMirror.gif)](docs/images/08_WallMirror.png) | **08 Wall Mirror** | floor positions shown on the wall |
| [![09 Trails & Sparks: trails and sparks behind moving people](docs/media/09_TrailsAndSparks.gif)](docs/images/09_TrailsAndSparks.png) | **09 Trails & Sparks** | paths as trails, speed as sparks |
| [![10 Falling Balls: balls fall down the wall and pile up on the floor](docs/media/10_FallingBalls.gif)](docs/images/10_FallingBalls.png) | **10 Falling Balls** | wall and floor as one surface; people are balls in the pile |
| [![11 Unity 3D Showcase: lamps, shadows and physics balls](docs/media/11_Unity3DShowcase.gif)](docs/images/11_Unity3DShowcase.png) | **11 Unity 3D Showcase** | perspective, lights, shadows, physics |
| [![Empty Project: a ring and a wall light per person](docs/media/EmptyProject.gif)](docs/images/EmptyProject.png) | **Empty Project** | an empty scene to start from |

Clips are recorded in the Editor with simulated people, not in the Deep Space; click one for a still.
Details: [EXAMPLES.md](docs/EXAMPLES.md).

## Use in another Unity project

In **Window › Package Manager › +**, choose **Add package from tarball…** with the `.tgz` from the **Releases** page, or
**Add package from git URL…** with:

```
https://github.com/JuneAAAAAAAAA/DeepSpace8K-Unity-StarterKit.git?path=/Packages/com.yenchunlin.deepspace8k-starterkit#v1.0.0
```

Then import **Samples › Examples**. Details: [Quick Start](docs/QUICK_START.md#6-add-the-kit-to-another-project).

## Documentation

- [Quick Start](docs/QUICK_START.md) · [Examples](docs/EXAMPLES.md) · [Recipes](docs/RECIPES.md)
- About the Deep Space 8K: [Ars Electronica Center](https://ars.electronica.art/solutions/en/deepspace) ·
  [Deep Space 8K introduction](https://webarchive.ars.electronica.art/festival/2015/postcity/en/deep-space/index.html)
- [Credits](CREDITS.md) · [Licence](LICENSE)

## Code at a glance

```csharp
foreach (Participant p in DeepSpace.Participants)
    Debug.Log($"#{p.Number} stands at {p.WorldPosition} m, walks {p.Speed:0.0} m/s, {p.DistanceToWall:0.0} m from the wall");
```

- **1 Unity unit = 1 metre.** Origin at the floor centre, +X right, +Y up, +Z towards the wall.
- **TUIO 1.1** `/tuio/2Dcur` over UDP port **3333**, packets of any size.
- **One settings file**, `DeepSpaceSettings.txt`: display order, port, room size, calibration; editable on site.
- **Simulator** with mouse, keys, walkers, an enter-and-exit scenario and a network loopback mode. Built-in render pipeline, no
  Asset Store assets.

**Status:** version 1.0 (December 2026).

## Credits and licence

Based on the work of **Tiago Martins** (Kunstuni Linz Deep Space template, 2023, MIT) and **Yenchun Lin (林彥均)** (*Bubble Tea*, Ars Electronica Festival, September 2026).
Thanks to **Holunder Heiß** for the guidance in class and for testing together in the Deep Space. Code taken over from earlier work is labelled in the source (`[Tiago Martins · 2023]`,
`[Bubble Tea · Yenchun Lin · 2026-07]`). Full credits: [CREDITS.md](CREDITS.md).

[MIT License](LICENSE), © 2026 Yenchun Lin. Copies or substantial parts of the code must include the copyright and licence notice. The parts adapted from Tiago
Martins' template keep his MIT notice: [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) (in the package folder: `Third Party Notices.md`).
