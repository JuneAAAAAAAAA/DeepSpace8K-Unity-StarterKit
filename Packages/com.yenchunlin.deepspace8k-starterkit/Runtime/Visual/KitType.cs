// Deep Space 8K Unity Starter Kit
// Recommended text sizes for the projection, as letter heights in METRES (height of a capital
// letter on the wall or floor). Use them with KitDraw.Label so that all scenes share one scale.
//
// Rule of thumb: a letter should be at least 1/100 of the viewing distance tall.
//   Wall:  watched from up to 9 m away  -> at least 9 cm, comfortable from 18 cm.
//   Floor: read while standing on it, at a flat angle that squeezes the letters -> same sizes or bigger.
// The Deep Space projects 3840 px over about 16 m, so 1 m = 240 px and Caption (18 cm) = 43 px.
//
// Keep a screen calm: use at most THREE sizes on one surface (a title, a body size, a small size),
// for example Heading + Body + Caption for a screen with a lot to read, or Giant + Body + Caption for one word.

namespace DeepSpaceKit
{
    public static class KitType
    {
        /// <summary>One word that fills the surface (WALL, FLOOR). 2 m.</summary>
        public const float Giant = 2.0f;
        /// <summary>Scene title. 80 cm.</summary>
        public const float Title = 0.8f;
        /// <summary>Section heading. 42 cm.</summary>
        public const float Heading = 0.42f;
        /// <summary>Normal reading text. 26 cm.</summary>
        public const float Body = 0.26f;
        /// <summary>Small print: readouts and captions. 18 cm. Do not go smaller on the projection.</summary>
        public const float Caption = 0.18f;
    }
}
