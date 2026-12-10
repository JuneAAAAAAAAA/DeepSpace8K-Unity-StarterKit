// Deep Space 8K Unity Starter Kit
// The settings file: [App]_Data/Settings/DeepSpaceSettings.txt (JSON).
//
// The first five fields keep the names used by Tiago Martins' template (2023) and by Bubble Tea
// (2026), so an existing settings file keeps working:
//   showDebugUi, wallCameraDisplayIndex, floorCameraDisplayIndex, tuioPort  (Tiago Martins)
//   noCursor                                                               (Yenchun Lin, Bubble Tea, April 2026)
// Everything after that is new in the kit. Missing fields keep their defaults.
// Integers are used for on/off values (0 or 1), like the original file, so it stays easy to edit
// in Notepad on the Deep Space computer.

using UnityEngine;

namespace DeepSpaceKit
{
    [System.Serializable]
    public class DeepSpaceSettingsData
    {
        [Header("Original template fields (Tiago Martins, 2023)")]
        [Tooltip("1 = the H key shows and hides the on-screen data display (it starts hidden). 0 = the plain H key is switched off (use 0 for an exhibition); Ctrl + H, the technician's key, still shows it.")]
        public int showDebugUi = 1;
        [Tooltip("Which display the WALL camera renders to. 0 = Display 1. Swap the two indices if wall and floor appear the wrong way round.")]
        public int wallCameraDisplayIndex = 0;
        [Tooltip("Which display the FLOOR camera renders to. 1 = Display 2.")]
        public int floorCameraDisplayIndex = 1;
        [Tooltip("UDP port the tracking system sends TUIO to. Deep Space default: 3333.")]
        public int tuioPort = 3333;

        [Header("Bubble Tea addition (Yenchun Lin, April 2026)")]
        [Tooltip("1 = hide the mouse cursor in the built app (exhibition mode). Re-applied whenever the window regains focus.")]
        public int noCursor = 1;

        [Header("Kit: projection layout")]
        [Tooltip("\"dual\" = wall and floor on two displays (Ars Electronica Center Deep Space 8K).\n\"stacked\" = one window, wall on top and floor below (laptop preview, 3840x4320 single-display setups).\n\"auto\" = stacked in the Editor and when only one display is connected, dual otherwise.")]
        public string displayLayout = "auto";
        [Tooltip("1 = put the app in fullscreen when it starts (built app only).")]
        public int fullscreen = 1;

        [Header("Kit: room size in metres (measure on site)")]
        public float floorWidthMeters = 16f;
        public float floorDepthMeters = 9f;
        public float wallWidthMeters = 16f;
        public float wallHeightMeters = 9f;

        [Header("Kit: tracking calibration")]
        public int flipX = 0;
        public int flipY = 0;
        public float scaleX = 1f;
        public float scaleY = 1f;
        public float offsetXMeters = 0f;
        public float offsetYMeters = 0f;

        [Header("Kit: tracking behaviour")]
        [Tooltip("Seconds without any TUIO mention before a person is removed (safety net for lost messages). 0 = off.")]
        public float staleTimeoutSeconds = 3f;
        [Tooltip("Position smoothing time in seconds. 0 = raw data. 0.1 is a calm default.")]
        public float smoothingSeconds = 0.1f;
        [Tooltip("Maximum number of people handled at once (0 = no limit). Protects heavy scenes in a crowded space.")]
        public int maxParticipants = 0;
        [Tooltip("Write a tracking status line to the log every this many seconds (0 = off). Handy in a built app: Player.log then shows people, packets/s and errors after an evening.")]
        public float statusLogSeconds = 0f;

        [Header("Kit: simulator")]
        [Tooltip("1 = the mouse/keyboard simulator is also active in the built app, from the start (F1 only shows / hides its key help). In the Editor it is always active.")]
        public int simulatorInBuild = 0;

        [Header("Kit: what visitors see")]
        [Tooltip("1 = the kit's numbered ring under each person (PersonTags) is drawn. 0 = these rings are not drawn " +
                 "(set by the box \"Show the numbered rings under people\" in Build for the Venue).")]
        public int showPersonTags = 1;

        [Header("Kit: keyboard at the venue")]
        [Tooltip("Built app only. 1 = the technician keys work: Ctrl + H (data display), Ctrl + T (self-test), Ctrl + 2 " +
                 "(calibration scene 02) and, inside 02, the Shift calibration keys. 0 = these keys are off too, so a visitor " +
                 "at the keyboard cannot change anything during opening hours (Alt + F4 still quits: that is Windows). " +
                 "In the Unity Editor the keys always work. Set by the box \"Technician keys work\" in Build for the Venue.")]
        public int technicianKeys = 1;

        public DeepSpaceMapping ToMapping()
        {
            return new DeepSpaceMapping
            {
                floorWidth = Mathf.Max(0.1f, floorWidthMeters),
                floorDepth = Mathf.Max(0.1f, floorDepthMeters),
                wallWidth = Mathf.Max(0.1f, wallWidthMeters),
                wallHeight = Mathf.Max(0.1f, wallHeightMeters),
                calibration = new TrackingCalibration
                {
                    flipX = flipX != 0,
                    flipY = flipY != 0,
                    scale = new Vector2(scaleX == 0f ? 1f : scaleX, scaleY == 0f ? 1f : scaleY),
                    offsetMeters = new Vector2(offsetXMeters, offsetYMeters),
                },
            };
        }

        public DeepSpaceSettingsData Clone() => (DeepSpaceSettingsData)MemberwiseClone();

        public string ToJson() => JsonUtility.ToJson(this, true);

        /// <summary>Parses JSON on top of the defaults. Unknown fields are ignored, missing fields keep defaults.</summary>
        public static bool TryParse(string json, out DeepSpaceSettingsData data, out string error)
        {
            data = new DeepSpaceSettingsData();
            error = null;
            if (string.IsNullOrWhiteSpace(json))
            {
                error = "settings file is empty";
                return false;
            }
            try
            {
                JsonUtility.FromJsonOverwrite(json, data);
                return true;
            }
            catch (System.Exception e)
            {
                data = new DeepSpaceSettingsData();
                error = e.Message;
                return false;
            }
        }
    }
}
