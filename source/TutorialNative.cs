using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FslVisual
{
    // Reads the game's settled scores and leaves the original tutorial, physics and input handlers running.
    internal sealed class TutorialNative : IDisposable
    {
        private readonly TutorialScript tutorial;
        private readonly ManagerScript manager;
        private readonly Transform canvas;
        internal Transform CanvasRoot { get { return canvas; } }
        private readonly Button play, returnFromEntry, returnFromResults, restart;
        private readonly RawImage[] videos;
        private readonly List<PanelMask> panels = new List<PanelMask>();
        private readonly HashSet<GameObject> masked = new HashSet<GameObject>();
        private readonly DisplayScore display = new DisplayScore();
        private readonly TutorialPractice practice = new TutorialPractice();
        private readonly Dictionary<KeyCode,string> keyNames = new Dictionary<KeyCode,string>();
        private static readonly KeyCode[] RecordKeys = {
            KeyCode.F2, KeyCode.F3, KeyCode.F4, KeyCode.F6, KeyCode.F7, KeyCode.F8, KeyCode.F9, KeyCode.F10, KeyCode.F11
        };
        private static readonly KeyCode[] ControllerRecordKeys = {
            KeyCode.JoystickButton6, KeyCode.JoystickButton8, KeyCode.JoystickButton9
        };
        private readonly SkillDisplay skill = new SkillDisplay();
        private readonly List<Graphic> dialFaces = new List<Graphic>();
        private readonly List<bool> faceStates = new List<bool>();
        private readonly RectTransform angles;
        private Vector2 anglesMin, anglesMax;
        private PanelMask musicMask;
        private bool musicHidden;
        private bool hidden;
        private bool restoreRussian;

        // The player-facing arrows, combo window, stamina above the skater and touch joystick are independent.
        private static readonly string[] ReplacedPanels = {
            "Menu/TechTutorial", "Menu/Image", "EndScreen", "ScoreUi", "Tutorial", "Timer", "selected Jump", "jumps Performed",
            "Information", "Speed", "COMPONENTS", "Components Timer", "AttentionUi", "Next Musical Jump in",
            "Actions/Spin/TimerCircle", "Actions/Spin/SpinPoints", "Actions/Spin/Title"
        };

        internal static TutorialNative TryBind(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded || scene.name != "Skating") return null;
            foreach (var script in UnityEngine.Object.FindObjectsByType<TutorialScript>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var m = script.managerScript;
                if (script.gameObject.scene.handle != scene.handle || !m || !m.statsScript || !m.statsScript.Tutorial || !m.skater ||
                    !m.techTutorial || !script.EndTutorialUi || !m.totalTechText) continue;
                var source = m.totalTechText.GetComponentInParent<Canvas>(true);
                if (!source) continue;
                var result = new TutorialNative(script, source.rootCanvas.transform);
                // Preserve the native navigation on an unrecognized version of the game.
                if (result.play && result.returnFromEntry && result.restart && result.returnFromResults)
                    return result;
                result.Dispose();
            }
            return null;
        }

        private TutorialNative(TutorialScript script, Transform canvasRoot)
        {
            tutorial = script; manager = script.managerScript; canvas = canvasRoot;
            play = ButtonAt(manager.techTutorial.transform, "Play");
            returnFromEntry = ButtonAt(manager.techTutorial.transform, "Menu");
            restart = ButtonAt(script.EndTutorialUi.transform, "Restart");
            returnFromResults = ButtonAt(script.EndTutorialUi.transform, "Menu");
            var tutorialRoot = canvas.Find("Tutorial");
            videos = tutorialRoot ? tutorialRoot.GetComponentsInChildren<RawImage>(true) : new RawImage[0];
            angles = canvas.Find("Angles") as RectTransform;
            // The scene names this one object "Step/Choreo 2", including its slash.
            var sequence = manager.skater.stepSequence;
            var stepDial = sequence && sequence.stepSequenceUi ? sequence.stepSequenceUi.transform : null;
            if (stepDial)
            {
                foreach (string name in new[]{"TimerCircle", "Timer", "Points", "Circle Text", "Below Text"})
                    AddPanel(stepDial.Find(name));
            }
            foreach (var node in new[]{stepDial, canvas.Find("Actions/Spin")})
            {
                var face = node ? node.GetComponent<Graphic>() : null;
                if (face) dialFaces.Add(face);
            }
        }

        private static Button ButtonAt(Transform parent, string name)
        {
            var child = parent ? parent.Find(name) : null;
            return child ? child.GetComponent<Button>() : null;
        }

        internal bool Read(TutorialFrame f)
        {
            if (!tutorial || !manager || !canvas || !manager.statsScript || !manager.statsScript.Tutorial || !manager.skater)
                return false;
            var s = manager.skater;
            var c = manager.componentsScript;
            f.Opening = manager.techTutorial.activeInHierarchy;
            f.Finish = tutorial.EndTutorialUi.activeInHierarchy;
            f.Suppressed = (manager.pause && manager.pause.activeInHierarchy && !f.Finish && !f.Opening) ||
                (manager.menu && manager.menu.activeInHierarchy && !f.Opening && !f.Finish);
            f.Stage = tutorial.tutorialLevel;
            f.RussianSelected = tutorial.Ru;
            f.Mobile = manager.statsScript.Mobile;
            f.Controller = !f.Mobile && manager.controllerConnected;
            f.Jumps = s.TotalJumps; f.Spins = s.TotalSpins; f.Steps = s.TotalStepChoreo;
            f.Combos = manager.totalCombination; f.Triples = manager.total3Combination;
            f.JumpKinds[0] = manager.totalAxel; f.JumpKinds[1] = manager.totalToeLoop;
            f.JumpKinds[2] = manager.totalLoop; f.JumpKinds[3] = manager.totalSalchow;
            f.JumpKinds[4] = manager.totalFlip; f.JumpKinds[5] = manager.totalLutz;
            f.Pickups = c ? Mathf.RoundToInt(c.ComponentsNumberCollected) : 0;
            f.Spawned = c ? c.numberOfPrefabsToSpawn : 0;
            f.MusicPoints = c ? c.musicalPoints : 0;
            f.BeatTimer = c ? c.musicPointsTimer : 0;
            f.BeatHint = f.Stage == 9 && c && c.attentionUi && c.attentionUi.activeInHierarchy && c.attentionText
                ? (c.attentionText.text ?? "").Trim() : "";
            f.SelectedGroup = s.jumpNr;
            f.SelectedStep = s.stepChoreoNr; f.SelectedSpin = s.spinNr; f.Grounded = s.isGrounded;
            f.SpinChoice = SpinChoice(s);
            f.Reversed = s.isRotationReversed;
            f.SequenceActive = s.stepSequence && s.stepSequence.Active;
            f.ChoreoActive = f.SequenceActive && s.stepSequence.choreoSequence;
            f.StepPoints = s.stepSequence ? s.stepSequence.totalPoints : 0;
            f.SequenceTiles = s.stepSequence ? s.stepSequence.StepsCollected : 0;
            f.Speed01 = s.speed != null && s.speed.Length > 0 && s.speed[0] ? s.speed[0].fillAmount :
                Mathf.Clamp01(s.currentVelocity / 14f);
            f.Elapsed = manager.gameTime;
            f.Tech = manager.totalTechScore;
            skill.Read(s, f);
            display.Read(s, f);
            practice.Read(s,f);
            BindKeys(f);
            BindVideo(f);
            return true;
        }

        private string spinSource, spinChoice;
        private string SpinChoice(Skater s)
        {
            string raw = s.currentSpin ? s.currentSpin.text : "";
            if (raw == spinSource) return spinChoice;
            spinSource = raw;
            var processor = s.currentSpin ? s.currentSpin.textPreprocessor : null;
            spinChoice = Regex.Replace(processor != null ? processor.PreprocessText(raw) : raw,"<[^>]+>","").Trim();
            switch (spinChoice)
            {
                case "Camel Spin":spinChoice="燕式旋转";break;
                case "Sit Spin":spinChoice="蹲踞旋转";break;
                case "Layback Spin":spinChoice="躬身旋转";break;
                case "Choreo Spin":spinChoice="编排旋转";break;
                case "Combo Spin":spinChoice="联合旋转";break;
            }
            return spinChoice;
        }

        private void BindKeys(TutorialFrame f)
        {
            var k = tutorial.customControls ? tutorial.customControls : manager.skater.customControls;
            f.DetailKey = RecordKey(k);
            f.PadDetailKey = f.Controller ? RecordKey(k,true) : KeyCode.None;
            if (f.Mobile || f.Controller)
            {
                f.PressMove = "摇杆";
                f.PressJump = f.Mobile ? "跳跃键" : "A";
                f.PressTurn = f.Mobile ? "转体键" : "Y";
                f.PressStep = f.Mobile ? "编排键" : "X";
                f.PressSpin = f.Mobile ? "旋转键" : "RB";
                f.PressCycle = f.Mobile ? "切换键" : "B";
                f.PressBoost = f.Mobile ? "冲刺键" : "LB";
                return;
            }
            f.PressMove = "WASD";
            f.PressJump = KeyName(k, k ? k.jumpKey : KeyCode.Return);
            f.PressTurn = KeyName(k, k ? k.rotateKey : KeyCode.Q);
            f.PressStep = KeyName(k, k ? k.danceKey : KeyCode.E);
            f.PressSpin = KeyName(k, k ? k.spinKey : KeyCode.RightControl);
            f.PressCycle = KeyName(k, k ? k.tabKey : KeyCode.Tab);
            f.PressBoost = KeyName(k, k ? k.sprintKey : KeyCode.Space);
        }

        private static KeyCode AnyController(KeyCode key)
        {
            // Unity reserves 20 consecutive button codes for each of its eight joystick slots.
            if (key<KeyCode.Joystick1Button0 || key>KeyCode.Joystick8Button19) return key;
            int button=((int)key-(int)KeyCode.Joystick1Button0)%20;
            return (KeyCode)((int)KeyCode.JoystickButton0+button);
        }

        internal static KeyCode RecordKey(customControls k,bool controller=false)
        {
            foreach (var key in controller?ControllerRecordKeys:RecordKeys)
                if (!k || (key!=AnyController(k.jumpKey) && key!=AnyController(k.rotateKey) &&
                    key!=AnyController(k.sprintKey) && key!=AnyController(k.spinKey) &&
                    key!=AnyController(k.danceKey) && key!=AnyController(k.tabKey) &&
                    key!=AnyController(k.handsKey))) return key;
            return KeyCode.None;
        }

        internal static string RecordPrefix(KeyCode keyboard,KeyCode gamepad,bool touch)
        {
            if (touch) return "";
            switch(gamepad)
            {
                case KeyCode.JoystickButton6:return "View  ";
                case KeyCode.JoystickButton8:return "按左摇杆  ";
                case KeyCode.JoystickButton9:return "按右摇杆  ";
                default:return keyboard!=KeyCode.None ? keyboard+"  " : "";
            }
        }

        private string KeyName(customControls mapping, KeyCode code)
        {
            switch (code)
            {
                case KeyCode.Return: return "Enter";
                case KeyCode.KeypadEnter: return "小键盘 Enter";
                case KeyCode.Space: return "空格";
                case KeyCode.LeftControl: return "左 Ctrl";
                case KeyCode.RightControl: return "右 Ctrl";
                case KeyCode.LeftShift: return "左 Shift";
                case KeyCode.RightShift: return "右 Shift";
            }
            string name;
            if (!keyNames.TryGetValue(code,out name))
            {
                name = mapping ? mapping.GetKeyDisplayName(code) : code.ToString();
                keyNames[code] = name;
            }
            return name;
        }

        private void BindVideo(TutorialFrame f)
        {
            f.DemoAvailable = false; f.DemoTexture = null;
            if (f.Opening || f.Finish || f.Suppressed) return;
            foreach (var image in videos)
            {
                if (!image || !image.isActiveAndEnabled || !image.texture || !image.transform.parent) continue;
                string parent = image.transform.parent.name;
                // The second image in the six-jump lesson is the illustrative landing dial.
                // The first one is the native skating film, rendered into the shared 1000px target.
                if (f.Stage == 1 && parent.StartsWith("Tutorial 2",StringComparison.Ordinal) && image.name == "RawImage" ||
                    f.Stage == 2 && parent.StartsWith("Tutorial 3",StringComparison.Ordinal) && image.name == "RawImage (1)" ||
                    f.Stage == 6 && parent.StartsWith("Tutorial 7",StringComparison.Ordinal))
                {
                    f.DemoAvailable = true; f.DemoTexture = image.texture; return;
                }
            }
        }

        private void AddPanel(Transform node)
        {
            if (node && masked.Add(node.gameObject)) panels.Add(new PanelMask(node.gameObject));
        }

        internal void Present(bool demoOpen)
        {
            if (!hidden)
            {
                foreach (string name in ReplacedPanels)
                    AddPanel(canvas.Find(name));
                foreach (var p in panels) p.Hide();
                faceStates.Clear();
                foreach (var face in dialFaces)
                {
                    faceStates.Add(face && face.enabled);
                    if (face) face.enabled = false;
                }
                if (angles)
                {
                    anglesMin = angles.anchorMin; anglesMax = angles.anchorMax;
                    var shift = new Vector2(.18f, 0);
                    angles.anchorMin = anglesMin + shift; angles.anchorMax = anglesMax + shift;
                }
                hidden = true;
            }
            if (manager.musicText)
            {
                bool placeholder = Placeholder(manager.musicText.text);
                if (placeholder != musicHidden)
                {
                    if (musicMask == null) musicMask = new PanelMask(manager.musicText.gameObject);
                    if (placeholder) musicMask.Hide(); else musicMask.Reveal();
                    musicHidden = placeholder;
                }
            }
        }

        // The author has distinct RU and EN tutorial objects for the same stage.
        // Swap just the active counterparts; leave lesson progress and input intact.
        internal void StockEnglish(bool enabled)
        {
            if (!tutorial || (enabled ? !tutorial.Ru : !restoreRussian)) return;
            SwitchCards(tutorial.tutorialKeyboardUiRU,tutorial.tutorialKeyboardUi,enabled);
            SwitchCards(tutorial.tutorialJoysticUiRU,tutorial.tutorialJoysticUi,enabled);
            SwitchCards(tutorial.MobileUiRU,tutorial.MobileUi,enabled);
            tutorial.Ru=!enabled;
            restoreRussian=enabled;
        }

        static void SwitchCards(GameObject[] russian,GameObject[] english,bool toEnglish)
        {
            if(russian==null || english==null)return;
            for(int i=0;i<Math.Min(russian.Length,english.Length);i++)
            {
                var source=toEnglish?russian[i]:english[i];
                var target=toEnglish?english[i]:russian[i];
                if(!source || !target || source==target || !source.activeSelf)continue;
                source.SetActive(false);target.SetActive(true);
            }
        }

        internal void Reveal()
        {
            if (!hidden) return;
            if (musicHidden) { musicMask.Reveal(); musicHidden = false; }
            if (angles) { angles.anchorMin = anglesMin; angles.anchorMax = anglesMax; }
            for (int i = 0; i < dialFaces.Count; i++)
                if (dialFaces[i]) dialFaces[i].enabled = faceStates[i];
            foreach (var p in panels) p.Reveal();
            hidden = false;
        }

        private static void Invoke(Button button)
        {
            if (button && button.isActiveAndEnabled && button.interactable)
                button.onClick.Invoke();
        }
        internal void Start() { Invoke(play); }
        internal void Menu() { Invoke(manager.techTutorial.activeInHierarchy ? returnFromEntry : returnFromResults); }
        internal void Restart() { Invoke(restart); }
        internal void English() { Invoke(tutorial.EnBtn); }
        internal void Russian() { Invoke(tutorial.RuBtn); }
        public void Dispose()
        {
            StockEnglish(false);
            practice.Dispose();
            Reveal();
            if (musicMask != null) musicMask.Dispose();
            foreach (var p in panels) p.Dispose();
            panels.Clear(); masked.Clear();
        }

        private static bool Placeholder(string text)
        {
            if (String.IsNullOrEmpty(text)) return true;
            bool tag = false;
            foreach (var c in text)
            {
                if (c == '<') tag = true;
                else if (c == '>') tag = false;
                else if (!tag && c != '-' && c != '—' && !Char.IsWhiteSpace(c)) return false;
            }
            return true;
        }

        internal sealed class SkillDisplay
        {
            private int kind, secs, level, points, speed;
            private string spinTitle, title, readout;
            private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
            internal void Read(Skater s, TutorialFrame f)
            {
                var q = s.stepSequence;
                bool sequence = q && q.Active && q.stepSequenceUi && q.stepSequenceUi.activeInHierarchy;
                bool spinning = (s.spin || s.spin2 || s.spin3) && s.SpinUi && s.SpinUi.activeInHierarchy;
                f.SkillActive = sequence || spinning;
                if (!f.SkillActive) { f.SkillTime01 = 0; f.SkillTitle = f.SkillReadout = ""; return; }
                int type = sequence ? (q.choreoSequence ? 2 : 1) : 3;
                int seconds, grade, count, tenths;
                string nativeTitle = "";
                if (sequence)
                {
                    seconds = Mathf.Max(0,Mathf.CeilToInt(q.Timer));
                    grade = q.StepLevel; count = q.totalPoints; tenths = Mathf.RoundToInt(q.averageSpeed*10f);
                    f.SkillTime01 = q.stepSequenceImage ? q.stepSequenceImage.fillAmount : Mathf.Clamp01(q.Timer/20f);
                }
                else
                {
                    seconds = Mathf.Max(0,Mathf.FloorToInt(s.spinTime));
                    string value = s.SpinText ? s.SpinText.text : "";
                    int start = String.IsNullOrEmpty(value) ? -1 : value.IndexOf(':');
                    grade = 0;
                    if (start >= 0)
                    {
                        int n = start+1;
                        while (n < value.Length && Char.IsWhiteSpace(value[n])) n++;
                        while (n < value.Length && value[n] >= '0' && value[n] <= '9')
                            grade = grade*10 + value[n++]-'0';
                    }
                    count = s.circleCount; tenths = 0;
                    nativeTitle = s.SpinTitleText ? s.SpinTitleText.text : "";
                    f.SkillTime01 = s.SpinImage ? s.SpinImage.fillAmount : 0;
                }
                if (type != kind || secs != seconds || level != grade || points != count || speed != tenths || nativeTitle != spinTitle)
                {
                    kind = type; secs = seconds; level = grade; points = count; speed = tenths; spinTitle = nativeTitle;
                    if (type == 3)
                    {
                        var processor = s.SpinTitleText ? s.SpinTitleText.textPreprocessor : null;
                        string name = processor != null ? processor.PreprocessText(nativeTitle) : nativeTitle;
                        if (String.IsNullOrWhiteSpace(name)) name = "旋转";
                        title = name + " · 已转 " + seconds + " 秒";
                        readout = "等级 " + grade + "　圈数 " + count;
                    }
                    else
                    {
                        title = (type==2 ? "编排接续步" : "接续步") + " · 剩余 " + seconds + " 秒";
                        string mean = (tenths/10f).ToString("0.#",Invariant);
                        readout = type==2 ? "平均速度 " + mean : "等级 " + grade + "　步点 " + count + "　均速 " + mean;
                    }
                }
                f.SkillTitle = title; f.SkillReadout = readout;
            }
        }

        internal sealed class PanelMask
        {
            private readonly CanvasGroup group;
            private readonly bool owns;
            private float alpha;
            private bool raycasts, interactable;
            internal PanelMask(GameObject go)
            {
                group = go.GetComponent<CanvasGroup>();
                if (!group) { group = go.AddComponent<CanvasGroup>(); owns = true; }
            }
            internal void Hide()
            {
                if (!group) return;
                alpha = group.alpha; raycasts = group.blocksRaycasts; interactable = group.interactable;
                group.alpha = 0; group.blocksRaycasts = false; group.interactable = false;
            }
            internal void Reveal()
            {
                if (!group) return;
                group.alpha = alpha; group.blocksRaycasts = raycasts; group.interactable = interactable;
            }
            internal void Dispose() { if (owns && group) UnityEngine.Object.Destroy(group); }
        }

        internal sealed class DisplayScore
        {
            private static readonly Regex RichTags = new Regex("<[^>]+>", RegexOptions.CultureInvariant);
            private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
            private string lastName, lastBase, lastGoe, lastSum, name, basis, goe, sum;
            private ITextPreprocessor previousProcessor;
            private bool settled;
            private bool sampled;
            private int judgedJumps, judgedSpins, judgedSequences, lastComboLeg, revision;

            internal void Read(Skater s, TutorialFrame f)
            {
                if (!s.score || !s.score2 || !s.score3 || !s.score4) { f.HasAction = false; return; }
                string title = s.score.text, rawBase = s.score2.text, rawGoe = s.score3.text, rawSum = s.score4.text;
                var processor = s.score.textPreprocessor;
                int jumps = 0;
                for (int i = 0; i < f.JumpKinds.Length; i++) jumps += f.JumpKinds[i];
                var sequence = s.stepSequence;
                int sequences = sequence && !sequence.Active && sequence.rr ? sequence.totalStepSequences : judgedSequences;
                if (s.jumpCombo == 0) lastComboLeg = 0;
                if (s.jumpCombo > 0 && lastComboLeg == s.jumpCombo && jumps > judgedJumps) judgedJumps = jumps;
                // In short-program rules only the first jump of some combinations increments its kind counter.
                // The native panel explicitly lists each scored leg as "1T + 1Lo" (and adds a third if scored).
                bool combination = s.jumpCombo > 1 && s.jumpCombo > lastComboLeg && ComboLength(title) == s.jumpCombo;
                bool award = sampled && ((jumps > judgedJumps && (s.jumpCombo == 0 || lastComboLeg != s.jumpCombo)) ||
                    combination || s.TotalSpins > judgedSpins || sequences > judgedSequences);
                if (!sampled)
                {
                    judgedJumps = jumps; judgedSpins = s.TotalSpins; judgedSequences = sequences; sampled = true;
                }
                // A jump can preselect its name during takeoff. Commit one coherent native
                // result on the ice; the manager adds it to the technical score independently
                // once the window for extending that jump into a combination expires.
                if (s.isGrounded && (award || title != lastName || rawBase != lastBase || rawGoe != lastGoe || rawSum != lastSum || processor != previousProcessor))
                {
                    previousProcessor = processor;
                    lastName = title; lastBase = rawBase; lastGoe = rawGoe; lastSum = rawSum;
                    string element = Plain(processor != null ? processor.PreprocessText(title) : title);
                    string bv, execution, total;
                    if (element.Length > 0 && element != "-" && element != "—" &&
                        Score(rawBase, out bv) && Score(rawGoe, out execution) && Score(rawSum, out total))
                    {
                        name = ElementName(element); basis = bv; goe = execution; sum = total;
                        settled = true;
                        if (award)
                        {
                            revision++;
                            lastComboLeg = s.jumpCombo;
                        }
                        judgedJumps = jumps; judgedSpins = s.TotalSpins; judgedSequences = sequences;
                    }
                }
                f.HasAction = settled;
                f.ActionRevision = revision;
                f.ActionName = name; f.Base = basis; f.Goe = goe; f.ActionTotal = sum;
            }
            private static int ComboLength(string title)
            {
                if (String.IsNullOrEmpty(title)) return 0;
                int second = title.IndexOf(" + ", StringComparison.Ordinal);
                if (second < 0) return 1;
                int third = title.IndexOf(" + ", second + 3, StringComparison.Ordinal);
                // The native suffix " + SEQ" denotes a sequence, not an additional jump.
                return third < 0 || third + 3 >= title.Length || !Char.IsDigit(title[third+3]) ? 2 : 3;
            }
            private static string ElementName(string element)
            {
                // Only exact native single-jump captions have this shape. Preserve calls such
                // as edge errors, repetitions, combinations and zero-rotation attempts verbatim.
                if (element.Length < 3 || element[0] < '1' || element[0] > '9' ||
                    !Char.IsWhiteSpace(element[1])) return element;
                string jump = element.Substring(2).Trim(), code;
                switch (jump)
                {
                    case "阿克塞尔跳": code = "A"; break;
                    case "后外点冰跳": code = "T"; break;
                    case "后外结环跳": code = "Lo"; break;
                    case "后内结环跳": code = "S"; break;
                    case "后内点冰跳": code = "F"; break;
                    case "勾手跳": code = "Lz"; break;
                    default: return element;
                }
                return jump + "  " + element[0] + code;
            }
            private static string Plain(string rich)
            {
                if (String.IsNullOrEmpty(rich)) return "";
                return (rich.IndexOf('<') < 0 ? rich : RichTags.Replace(rich, "")).Trim();
            }
            private static bool Score(string rich, out string formatted)
            {
                var value = Plain(rich);
                float number;
                bool valid = float.TryParse(value, NumberStyles.Float, Invariant, out number) ||
                    float.TryParse(value, NumberStyles.Float, CultureInfo.CurrentCulture, out number);
                formatted = valid ? number.ToString("0.00", Invariant).Replace('-', '−') : null;
                return valid;
            }
        }
    }
}
