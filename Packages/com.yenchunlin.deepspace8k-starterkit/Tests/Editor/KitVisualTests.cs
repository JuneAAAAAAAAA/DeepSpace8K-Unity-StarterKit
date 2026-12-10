// Deep Space 8K Unity Starter Kit — tests for the small text and colour helpers of the visual layer:
// the HUD's text cleaning, the hint line's wording, the "which text colour on this background" rule, the
// exhibition-mode rule, and where the Editor's text panel goes (KitEditorGuide.Layout).

using NUnit.Framework;
using UnityEngine;

namespace DeepSpaceKit.Tests
{
    public class KitVisualTests
    {
        [Test]
        public void Sanitize_RemovesControlCharacters_AndCannotOpenRichTextTags()
        {
            // an error text as it could come from the network layer: a tag, a NUL, a line break and a tab
            string clean = DeepSpaceHud.Sanitize("bad <color=red>packet</color>\0 from\n10.0.0.7\tend");
            StringAssert.DoesNotContain("<", clean);
            StringAssert.DoesNotContain(">", clean);
            foreach (char c in clean) Assert.IsFalse(char.IsControl(c), "no control characters are left");
            StringAssert.Contains("packet", clean, "the readable words are kept");
            StringAssert.Contains("10.0.0.7", clean);
        }

        [Test]
        public void Sanitize_CutsVeryLongTexts_AndAcceptsEmptyOnes()
        {
            Assert.AreEqual("", DeepSpaceHud.Sanitize(null));
            Assert.AreEqual("", DeepSpaceHud.Sanitize(""));
            string clean = DeepSpaceHud.Sanitize(new string('x', 500), maxLength: 40);
            Assert.AreEqual(41, clean.Length, "40 characters and the '…' that shows something was cut");
        }

        [Test]
        public void TextOn_GivesDarkTextOnBrightFills_AndWhiteTextOnDarkOnes()
        {
            Assert.AreEqual(KitPalette.Ink, KitPalette.TextOn(KitPalette.Selected), "white block");
            Assert.AreEqual(KitPalette.Ink, KitPalette.TextOn(KitPalette.Floor), "floor lime");
            Assert.AreEqual(KitPalette.Text, KitPalette.TextOn(KitPalette.Wall), "wall violet");
            Assert.AreEqual(KitPalette.Text, KitPalette.TextOn(KitPalette.Night), "background");
            Assert.AreEqual(KitPalette.Text, KitPalette.TextOn(KitPalette.Panel), "panel");
        }

        [Test]
        public void HintLine_MentionsTheMouse_OnlyWhenTheSimulatorIsOn()
        {
            StringAssert.Contains("mouse", KitHintBar.HintLine(simulatorOn: true));
            StringAssert.DoesNotContain("mouse", KitHintBar.HintLine(simulatorOn: false));
            // the keys that work everywhere are in both versions
            foreach (bool simulatorOn in new[] { true, false })
            {
                StringAssert.Contains("Esc menu", KitHintBar.HintLine(simulatorOn));
                StringAssert.Contains("H data", KitHintBar.HintLine(simulatorOn));
            }
        }

        [Test]
        public void HintLine_NamesEveryExampleKey_AndOnlyTheKeysThatWork()
        {
            StringAssert.Contains("1–9, 0 examples", KitHintBar.HintLine(simulatorOn: true), "0 = example 10");
            StringAssert.Contains("Shift + 0 no walkers", KitHintBar.HintLine(simulatorOn: true), "every scene says how to send walkers away");
            StringAssert.DoesNotContain("walkers", KitHintBar.HintLine(simulatorOn: false), "no simulator, no walkers");
            StringAssert.DoesNotContain("H data", KitHintBar.HintLine(simulatorOn: true, dataKey: false), "\"showDebugUi\": 0 switches the H key off");
        }

        [Test]
        public void Navigation_LastMenuRows_AreInTheBuild()
        {
            // The last two rows of the menu (11 and the Empty Project) open with a click: both scenes must be in Build Settings.
            Assert.GreaterOrEqual(KitNavigation.FindSceneByNumber(11), 0, "11_Unity3DShowcase is in the build");
            Assert.GreaterOrEqual(KitNavigation.FindSceneByName(KitNavigation.EmptyProjectScene), 0, "EmptyProject is in the build");
            Assert.Less(KitNavigation.FindSceneByName("Empty"), 0, "only the exact file name counts");
        }

        // ---------------------------------------------------------------- one key list for the floor line and the Editor panel

        [Test]
        public void Keys_AreOneList_TheEditorPanelOnlyAddsTab()
        {
            var floor = KitHintBar.Hints(simulatorOn: true);
            var editor = KitHintBar.Hints(simulatorOn: true, editor: true);
            Assert.AreEqual(floor.Count + 1, editor.Count, "the panel shows the floor line's keys and Tab");
            foreach (var hint in floor) CollectionAssert.Contains(editor, hint);
            CollectionAssert.Contains(editor, ("Tab", "both, wall, floor, room"));
            Assert.AreEqual("F1", editor[editor.Count - 1].key, "F1 all keys is the last row");
        }

        [Test]
        public void Tab_WordsFollowTheRealOrderOfTheViews()
        {
            // both -> wall -> floor -> room -> both
            var v = DeepSpaceRig.PreviewSurfaces.Both;
            Assert.AreEqual(DeepSpaceRig.PreviewSurfaces.WallOnly, v = KitEditorGuide.Next(v));
            Assert.AreEqual(DeepSpaceRig.PreviewSurfaces.FloorOnly, v = KitEditorGuide.Next(v));
            Assert.AreEqual(DeepSpaceRig.PreviewSurfaces.Room, v = KitEditorGuide.Next(v));
            Assert.AreEqual(DeepSpaceRig.PreviewSurfaces.Both, KitEditorGuide.Next(v));
            Assert.AreEqual("both, wall, floor, room", KitHintBar.TabWords);
        }

        /// <summary>
        /// A small Game view, counted in rows: the caption takes <paramref name="captionRows"/>, the mouse hint 2, every
        /// other key 1, every live row 1, the note and the scene words 1 each. Rough, but the order is what is tested.
        /// </summary>
        static System.Func<KitEditorGuide.HintPlan, bool> FitsInRows(int rows, int captionRows) => plan =>
        {
            int used = captionRows + plan.liveRows + (plan.note ? 1 : 0) + (plan.sceneWords ? 1 : 0);
            foreach (var hint in plan.hints) used += hint.key.StartsWith("Hold") ? 2 : 1;
            return used <= rows;
        };

        [Test]
        public void SmallGameView_LiveRowsGoBeforeAnyKey_AndEscStays()
        {
            // like 03 at 640 x 340: caption (4 rows) + 2 live rows ("People now", "Last") + note + 8 key rows
            var keys = KitHintBar.Hints(simulatorOn: true, editor: true);
            var plan = KitEditorGuide.PlanHints(keys, liveRows: 2, sceneWords: false, note: true, FitsInRows(13, captionRows: 4));
            Assert.IsFalse(plan.note, "the Play-mode note goes first");
            Assert.AreEqual(keys.Count, plan.hints.Count, "no key row is left out while live rows can go");
            Assert.AreEqual(1, plan.liveRows, "03's \"Last:\" row goes before any key");

            // like 04 at 820 x 460: a six-row table that does not fit
            plan = KitEditorGuide.PlanHints(keys, liveRows: 6, sceneWords: true, note: true, FitsInRows(12, captionRows: 4));
            Assert.AreEqual(0, plan.liveRows, "all table rows go before a key row");
            Assert.IsFalse(plan.sceneWords);
        }

        [Test]
        public void TinyGameView_KeepsMouseNumbersEscAndF1Last()
        {
            foreach (bool simulatorOn in new[] { true, false })
            {
                var keys = KitHintBar.Hints(simulatorOn, editor: true);
                var plan = KitEditorGuide.PlanHints(keys, liveRows: 3, sceneWords: true, note: true, FitsInRows(1, captionRows: 4));
                var kept = plan.hints.ConvertAll(h => h.key);
                CollectionAssert.Contains(kept, "Esc", "Esc is never left out");
                CollectionAssert.Contains(kept, "1–9, 0", "the example keys are never left out");
                CollectionAssert.DoesNotContain(kept, "Tab");
                CollectionAssert.DoesNotContain(kept, "H");
                if (simulatorOn)
                {
                    CollectionAssert.Contains(kept, "Hold left mouse on floor");
                    Assert.AreEqual("F1", kept[kept.Count - 1], "F1 all keys stays, as the last row, to show what was left out");
                }
            }
        }

        [Test]
        public void BigGameView_LeavesNothingOut()
        {
            var keys = KitHintBar.Hints(simulatorOn: true, editor: true);
            var plan = KitEditorGuide.PlanHints(keys, liveRows: 2, sceneWords: true, note: true, FitsInRows(40, captionRows: 4));
            Assert.AreEqual(keys.Count, plan.hints.Count);
            Assert.AreEqual(2, plan.liveRows);
            Assert.IsTrue(plan.note && plan.sceneWords);
        }

        [Test]
        public void ExhibitionMode_IsABuiltAppWithNoCursor_NeverTheEditor()
        {
            Assert.IsTrue(DeepSpaceRig.IsExhibitionMode(isEditor: false, noCursor: 1), "built app, noCursor 1: hint line and captions are hidden");
            Assert.IsFalse(DeepSpaceRig.IsExhibitionMode(isEditor: false, noCursor: 0), "built app, noCursor 0: a test run with hints");
            Assert.IsFalse(DeepSpaceRig.IsExhibitionMode(isEditor: true, noCursor: 1), "the Editor always shows the teaching texts");
        }

        [Test]
        public void AllKeysList_EveryRowFitsOnTheFloor()
        {
            // The list of all keys (F1) is drawn on the 16 m wide floor: no row may run off its right edge.
            float room = DeepSpaceMapping.Default.floorWidth - KitHintBar.SideMargin * 2f - KitHintBar.KeyColumnLeft;
            foreach (string row in KitHintBar.KeyRows)
                Assert.LessOrEqual(KitDraw.TextWidth(row, KitHintBar.LetterHeight), room, "too long for the floor: " + row);
        }

        [Test]
        public void StartHereFloorTexts_FitTheFloor_AndNameNoReader()
        {
            // The two fixed sentences of 00 on the 16 m wide floor: every line inside 14 m, no "you" label.
            Assert.LessOrEqual(KitDraw.TextWidth(DeepSpaceKit.Examples.E00_StartHere.FloorSentence, DeepSpaceKit.Examples.E00_StartHere.FloorSentenceSize, FontStyle.Bold),
                DeepSpaceKit.Examples.E00_StartHere.FloorTextMaxWidth, "big floor sentence too wide");
            foreach (string line in DeepSpaceKit.Examples.E00_StartHere.FloorLine.Split('\n'))
                Assert.LessOrEqual(KitDraw.TextWidth(line, DeepSpaceKit.Examples.E00_StartHere.FloorLineSize),
                    DeepSpaceKit.Examples.E00_StartHere.FloorTextMaxWidth, "floor line too wide: " + line);
            Assert.LessOrEqual(DeepSpaceKit.Examples.E00_StartHere.FloorTextMaxWidth, DeepSpaceMapping.Default.floorWidth - 1f);
            StringAssert.DoesNotMatch(@"\byou\b", DeepSpaceKit.Examples.E00_StartHere.FloorSentence + " " + DeepSpaceKit.Examples.E00_StartHere.FloorLine);
        }

        [Test]
        public void F2_HasOneWording()
        {
            Assert.AreEqual("F2 hides the help (panel and hint line)", KitHintBar.F2Words);
            string allKeys = string.Join(" ", KitHintBar.KeyRows);
            StringAssert.Contains(KitHintBar.F2Words, allKeys);
            StringAssert.Contains("F2", KitEditorGuide.Header);
        }

        [Test]
        public void PortProblem_IsSaidInPlainWords()
        {
            Assert.AreEqual("Port 3333 is used by another program (for example another Unity or TUIO app). The simulator still works.",
                DeepSpaceTracking.PortProblemInWords(3333, inUse: true));
            StringAssert.DoesNotContain("socket", DeepSpaceTracking.PortProblemInWords(3333, inUse: false));
        }

        // ---------------------------------------------------------------- the Editor's text panel (KitEditorGuide)

        [Test]
        public void EditorGuide_IsOnlyForTheEditorsStackedPreview()
        {
            Assert.IsTrue(KitEditorGuide.ShouldShow(isEditor: true, DisplayLayout.Stacked));
            Assert.IsFalse(KitEditorGuide.ShouldShow(isEditor: false, DisplayLayout.Stacked), "never in a built app");
            Assert.IsFalse(KitEditorGuide.ShouldShow(isEditor: false, DisplayLayout.Dual), "never in a built app");
            Assert.IsFalse(KitEditorGuide.ShouldShow(isEditor: true, DisplayLayout.Dual), "not when wall and floor are on two displays");
        }

        [Test]
        public void EditorGuide_WideGameView_PanelIsAColumn_AndThePictureIsNotMadeSmaller()
        {
            // Unity's default layout on a laptop: the Game view is about 820 x 460 pixels. Wall above floor = 16:18.
            var screen = new Vector2(820f, 460f);
            KitEditorGuide.Layout(screen, 16f / 18f, 1f, out Rect panel, out Rect picture, out bool column);
            Assert.IsTrue(column, "a wide Game view has room beside the picture");
            Assert.IsFalse(panel.Overlaps(picture), "the panel never covers the picture");
            Assert.AreEqual(screen.x, panel.width + picture.width, 0.5f, "panel and picture share the width");
            Assert.GreaterOrEqual(panel.width, 230f, "wide enough for readable text");
            float pictureWidth = Mathf.Min(picture.width, picture.height * 16f / 18f);
            Assert.AreEqual(460f * 16f / 18f, pictureWidth, 0.5f, "the picture is as big as it would be without the panel");
        }

        [Test]
        public void EditorGuide_TallGameView_PanelIsAStripAcrossTheTop()
        {
            var screen = new Vector2(500f, 620f);
            KitEditorGuide.Layout(screen, 16f / 18f, 1f, out Rect panel, out Rect picture, out bool column);
            Assert.IsFalse(column, "a narrow Game view: a column would squeeze the picture");
            Assert.IsFalse(panel.Overlaps(picture));
            Assert.AreEqual(screen.x, panel.width, 0.5f);
            Assert.AreEqual(screen.y, panel.height + picture.height, 0.5f, "panel and picture share the height");
        }

        [Test]
        public void EditorGuide_MoreText_MakesTheStripHigher_ButNeverMovesTheColumn()
        {
            // tall Game view: the strip grows with its text (a long caption, live rows from KitHintBar.SetLive), the picture gets the rest
            var tall = new Vector2(500f, 620f);
            KitEditorGuide.Layout(tall, 16f / 18f, 1f, out Rect strip, out _, out bool column);
            KitEditorGuide.Layout(tall, 16f / 18f, 1f, out Rect stripWithRows, out Rect picture, out bool columnWithRows, stripNeeds: 240f);
            Assert.IsFalse(column || columnWithRows, "live rows do not change the kind of layout");
            Assert.Greater(stripWithRows.height, strip.height);
            Assert.AreEqual(tall.y, stripWithRows.height + picture.height, 0.5f);
            // wide Game view: the column has room for them, nothing moves
            var wide = new Vector2(820f, 460f);
            KitEditorGuide.Layout(wide, 16f / 18f, 1f, out Rect panel, out _, out _);
            KitEditorGuide.Layout(wide, 16f / 18f, 1f, out Rect panelWithRows, out _, out _, stripNeeds: 300f);
            Assert.AreEqual(panel, panelWithRows);
        }

        [Test]
        public void EditorGuide_AnyGameViewSize_PanelAndPictureStayInsideAndApart()
        {
            foreach (float scale in new[] { 1f, 1.25f, 1.5f, 2f })
                foreach (var screen in new[] { new Vector2(640, 340), new Vector2(820, 460), new Vector2(1280, 720), new Vector2(1920, 1000), new Vector2(400, 700), new Vector2(300, 200) })
                    foreach (float aspect in new[] { 16f / 18f, 16f / 9f })
                    {
                        KitEditorGuide.Layout(screen, aspect, scale, out Rect panel, out Rect picture, out _);
                        var view = new Rect(0f, 0f, screen.x, screen.y);
                        string what = $"{screen.x} x {screen.y}, scale {scale}, aspect {aspect:0.00}";
                        Assert.IsFalse(panel.Overlaps(picture), what);
                        Assert.IsTrue(view.Contains(panel.min) && view.Contains(panel.max - Vector2.one * 0.01f), "panel inside the Game view: " + what);
                        Assert.IsTrue(picture.xMin >= 0f && picture.yMin >= 0f && picture.xMax <= screen.x + 0.01f && picture.yMax <= screen.y + 0.01f, "picture inside the Game view: " + what);
                    }
        }
    }
}
