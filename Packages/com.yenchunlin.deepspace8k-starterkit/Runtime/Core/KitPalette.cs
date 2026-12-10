// Deep Space 8K Unity Starter Kit
// The kit's colour system. Every example uses these colours so the kit reads as one family.
//
// THE CALM SYSTEM (December 2026 redesign)
// Inspired by the Ars Electronica look: black and white, one clean sans-serif, a lot of empty space.
//
//  1. Mostly monochrome. Near-black backgrounds (a projector cannot show black: "black" is simply the
//     unlit surface, so dark backgrounds keep the room dark), white text, thin bright lines, and two
//     greys (TextDim for secondary text, TextFaint for hairlines). Wall and floor use the SAME
//     near-black background.
//
//  2. Wall violet and floor lime are SMALL MARKERS only: a thin strip along an edge, a small square
//     in front of a name. Never a filled background, never a card colour.
//        WALL  = violet      FLOOR = lime
//     Convention: the edge that wall and floor share is drawn on the floor in the WALL colour and on
//     the wall in the FLOOR colour ("the other surface starts here").
//
//  3. Colour means "a person". The ten People colours appear only on a person's own marker
//     (the ring and number under their feet) and on things that person makes. They start from the
//     Okabe-Ito palette (made for colour-blind readers) and also differ in BRIGHTNESS. Checked with a
//     computer simulation of the two common kinds of red-green colour blindness (Vienot 1999, colour
//     distance CIE76): the two closest colours are still about 21 apart (deuteranopia) and 16 apart
//     (protanopia); with normal vision 29. That is a calculation, not a test with real people or on the
//     real projectors, so colour is never the only cue: always show Participant.Number as well.
//
//  4. At most ONE accent colour per element. The usual accent is plain white: a selected item is a
//     white block with dark text (see Selected / TextOn). Good / Warning / Error are status colours
//     and are always used together with words, never alone.
//
//  5. Axes follow the Unity convention: X red, Y green, Z blue. They appear only in the room guides
//     (key G) and in example 02.
//
//  6. Type: one font, at most three sizes on a screen (title, body, small). Sizes are in KitType
//     (Runtime/Visual/KitType.cs). Short plain sentences; technical words live in the data display (key H).
//
// Older names (Panel, WallDeep, FloorDeep, ...) are kept so existing code keeps working; their values
// are now neutral greys.

using UnityEngine;

namespace DeepSpaceKit
{
    public static class KitPalette
    {
        // ---- backgrounds (near-black = "projector off")
        /// <summary>Near-black. The neutral background.</summary>
        public static readonly Color Night = Hex(0x060607);
        /// <summary>Default wall background: the same near-black as the floor (the surfaces are told apart by a thin edge strip, not by a tint).</summary>
        public static readonly Color WallBase = Hex(0x08080A);
        /// <summary>Default floor background: the same near-black as the wall.</summary>
        public static readonly Color FloorBase = Hex(0x08080A);
        /// <summary>A panel standing a little in front of the background: a dark neutral grey.</summary>
        public static readonly Color Panel = Hex(0x17171A);
        /// <summary>A slightly brighter panel (hover, a quiet highlight). For a real selection use <see cref="Selected"/>.</summary>
        public static readonly Color PanelBright = Hex(0x2A2A2F);
        /// <summary>Fill of the ONE selected item on a screen: white. Put <see cref="Ink"/> text on it.</summary>
        public static readonly Color Selected = Hex(0xF4F4F1);

        // ---- identity colours of the two surfaces: small markers only (see rule 2)
        /// <summary>Wall identity colour: violet. Use it for thin strips and small squares only.</summary>
        public static readonly Color Wall = Hex(0x7A5CFF);
        /// <summary>Lighter wall violet, for a small word or thin line on the dark background.</summary>
        public static readonly Color WallLight = Hex(0xA897FF);
        /// <summary>Old "dark wall violet". Now a neutral dark grey with only a breath of violet.</summary>
        public static readonly Color WallDeep = Hex(0x18171F);
        /// <summary>Floor identity colour: lime. Use it for thin strips and small squares only.</summary>
        public static readonly Color Floor = Hex(0xC8F53C);
        /// <summary>Old "dark floor green". Now a neutral dark grey with only a breath of green.</summary>
        public static readonly Color FloorDeep = Hex(0x171A14);
        /// <summary>Dark text colour for bright fills (white, lime, a person's colour).</summary>
        public static readonly Color Ink = Hex(0x0A0A0C);

        // ---- guides (Unity convention: X red, Y green, Z blue)
        public static readonly Color AxisX = Hex(0xFF5A5F);
        public static readonly Color AxisY = Hex(0x55D88A);
        public static readonly Color AxisZ = Hex(0x4F9BFF);
        /// <summary>Thin grid lines (every metre).</summary>
        public static readonly Color Grid = new Color(1f, 1f, 1f, 0.09f);
        /// <summary>Strong grid lines (centre lines, borders).</summary>
        public static readonly Color GridStrong = new Color(1f, 1f, 1f, 0.28f);
        /// <summary>A thin bright line that separates things (hairline under a title, between list rows).</summary>
        public static readonly Color Line = new Color(1f, 1f, 1f, 0.22f);

        // ---- text and status
        /// <summary>Main text: almost white.</summary>
        public static readonly Color Text = Hex(0xF4F4F1);
        /// <summary>Secondary text: a middle grey. Still readable on a projection (contrast about 8:1 on Night).</summary>
        public static readonly Color TextDim = Hex(0xA3A3A8);
        /// <summary>Decoration only (hairlines, watermarks). Too dark for information.</summary>
        public static readonly Color TextFaint = Hex(0x4C4C52);
        /// <summary>"Everything is fine" (for example: tracking data is arriving).</summary>
        public static readonly Color Good = Hex(0x3DE0A0);
        /// <summary>"Look at this" (for example: no tracking data for a few seconds).</summary>
        public static readonly Color Warning = Hex(0xFFB020);
        /// <summary>"Something is wrong".</summary>
        public static readonly Color Error = Hex(0xFF5468);

        /// <summary>
        /// Participant colours (see rule 3), ordered so that neighbours in the list look very different.
        /// Each colour also has a different brightness, which is what makes them work for colour-blind viewers.
        /// </summary>
        public static readonly Color[] People =
        {
            Hex(0x5CCBFF), // 1 sky
            Hex(0xFF8C1A), // 2 orange
            Hex(0x00A87C), // 3 green (bluish)
            Hex(0xFA7EC2), // 4 pink
            Hex(0xFFEC70), // 5 yellow
            Hex(0x4A6CF7), // 6 blue
            Hex(0xE03A2A), // 7 vermilion
            // Not white, which is the colour of the text and lines. Moss is at least 31 away from every
            // other person colour (22 deuteranopia, 19 protanopia; same calculation as rule 3), 45 from the text white
            // and the floor lime, and has a contrast of about 7:1 on the near-black background.
            Hex(0x87A55A), // 8 moss
            Hex(0xB066DD), // 9 plum
            Hex(0xD9C8A0), // 10 sand
        };

        /// <summary>English names of the People colours, in the same order (used by the palette sheet and for debugging).</summary>
        public static readonly string[] PeopleNames =
        {
            "sky", "orange", "green", "pink", "yellow", "blue", "vermilion", "moss", "plum", "sand",
        };

        /// <summary>Colour for the n-th person (1-based, as Participant.Number). Repeats when there are more people than colours.</summary>
        public static Color ForNumber(int number)
        {
            int i = Mathf.Abs(number - 1) % People.Length;
            return People[i];
        }

        /// <summary>Same colour with a different alpha.</summary>
        public static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

        /// <summary>Mixes two colours: t = 0 gives a, t = 1 gives b.</summary>
        public static Color Mix(Color a, Color b, float t) => Color.Lerp(a, b, t);

        /// <summary>
        /// The text colour that is readable on this background: <see cref="Ink"/> (dark) on bright fills such as
        /// white, lime or most people colours, <see cref="Text"/> (white) on dark ones such as the wall violet.
        /// Uses the perceived brightness of the background (green counts most, blue least).
        /// </summary>
        public static Color TextOn(Color background)
        {
            float brightness = 0.2126f * background.r + 0.7152f * background.g + 0.0722f * background.b;
            return brightness > 0.48f ? Ink : Text;
        }

        /// <summary>0xRRGGBB -> Color.</summary>
        public static Color Hex(int rgb) => new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);

        /// <summary>Color -> "RRGGBB" (for rich text tags such as &lt;color=#RRGGBB&gt;, and for printing).</summary>
        public static string ToHex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        /// <summary>Wraps text in a rich text colour tag (works in Unity UI Text and in TextMesh).</summary>
        public static string Tint(string text, Color c) => "<color=#" + ToHex(c) + ">" + text + "</color>";
    }
}
