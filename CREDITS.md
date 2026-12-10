# Credits

This kit builds on the work listed below.

> To change the wording of a credit, open an issue on GitHub or contact Yenchun Lin.

## People

**Yenchun Lin (林彥均)** — initiator and owner of the kit. Artist of *Bubble Tea* (Ars Electronica Festival, September 2026),
whose tracking fixes the kit keeps. Also the seed ideas for the first examples.

**Tiago Martins** — author of the *KunstuniLinz-DeepSpace-Unity* template (2023, MIT licence): the TUIO cursor manager
whose structure and comments the kit still follows, the settings file, display activation, and documentation.

**Holunder Heiß** — thanks for the guidance in class and for testing together in the Deep Space.

## Code lineage

| Work | Author | Licence | How it relates to the kit |
|---|---|---|---|
| KunstuniLinz-DeepSpace-Unity | Tiago Martins, 2023 ("Copyright (c) 2023 Tiago M.") | MIT | `TuioCursorManager` logic, method names and comments (via Bubble Tea), settings file format, display handling; adapted code is tagged `[Tiago Martins · 2023]` |
| Bubble Tea tracking and settings code | Yenchun Lin, 2026 | MIT, together with the kit | preserved and tagged `[Bubble Tea · Yenchun Lin · 2026-01]`, `2026-04` or `2026-07` (the month it was written) |
| `tuio_stress_test.py` | Yenchun Lin, 2026 | as above | idea ported to C# (`TuioFrameBuilder`, simulator loopback mode) |

## Standards

- **TUIO 1.1** protocol (`/tuio/2Dcur` profile), by Martin Kaltenbrunner and co-authors.
- **Open Sound Control (OSC) 1.0** specification, by Matt Wright / CNMAT, UC Berkeley.

## Places

- **Ars Electronica Center, Linz** — home of the Deep Space 8K.
- **University of Arts Linz (Kunstuniversität Linz)** — the course in which these tools were made and used.

## Tools

- Unity 2022.3 LTS and Unity 6.3 LTS.
- The kit's code, tests and documentation were written with the help of Claude (Anthropic), an AI assistant, under Yenchun Lin's
  direction and review.

## Everything is the kit's own

Every shape, grid and texture is drawn in code, and the kit uses only Unity's own packages. (Tiago's template used
the free Gridbox Prototype Materials; the kit draws its grid in code instead. *Bubble Tea*'s artwork and plugins
stay with *Bubble Tea*.)
