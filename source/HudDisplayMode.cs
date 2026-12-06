using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FslVisual
{
    internal enum IceDisplay { Compact=0, Prominent=2 }

    internal static class HudDisplayMode
    {
        const string Key = "FslVisual.Ice.DisplayMode";
        const string NativeKey = "FslVisual.Ice.NativeHud";
        const string LanguageKey = "FslVisual.Ice.HudLanguage";
        static IceDisplay? saved;
        static bool? original;
        static int? language;
        static ManagerScript manager;
        static int handle=-1, lastPollFrame=-1;
        static float nextSearch;
        static int lastInputFrame = -1;
        internal static bool NativeIce {get;private set;}

        internal static bool English
        {
            get
            {
                if(!ModLanguage.SupportsChinese)return true;
                if(!language.HasValue)language=PlayerPrefs.GetInt(LanguageKey,-1);
                return language.Value<0?ModLanguage.English:language.Value==1;
            }
        }

        internal static void SetEnglish(bool value)
        {
            if(!value && !ModLanguage.SupportsChinese)return;
            int selection=value?1:0;
            if(!language.HasValue)language=PlayerPrefs.GetInt(LanguageKey,-1);
            if(language.Value==selection)return;
            language=selection;
            PlayerPrefs.SetInt(LanguageKey,selection);PlayerPrefs.Save();
            ModLanguage.RefreshIce();
        }

        internal static bool Original
        {
            get { if(!original.HasValue)original=PlayerPrefs.GetInt(NativeKey,0)==1;return original.Value; }
        }

        internal static void SetOriginal(bool value)
        {
            if(Original==value)return;
            original=value;
            PlayerPrefs.SetInt(NativeKey,value?1:0);PlayerPrefs.Save();
        }

        internal static IceDisplay Current
        {
            get
            {
                if (!saved.HasValue)
                {
                    int existing=PlayerPrefs.GetInt(Key,0);
                    saved=existing==1 || existing==2 ? IceDisplay.Prominent : IceDisplay.Compact;
                    if(existing==1){PlayerPrefs.SetInt(Key,2);PlayerPrefs.Save();}
                }
                return saved.Value;
            }
        }

        internal static void Cycle()
        {
            if (lastInputFrame == Time.frameCount) return;
            lastInputFrame = Time.frameCount;
            Set(Current==IceDisplay.Compact?IceDisplay.Prominent:IceDisplay.Compact);
        }

        internal static void Set(IceDisplay mode)
        {
            if((mode!=IceDisplay.Compact && mode!=IceDisplay.Prominent) || Current==mode)return;
            saved=mode;
            PlayerPrefs.SetInt(Key, (int)saved.Value);
            PlayerPrefs.Save();
        }

        static bool Active(GameObject item){return item && item.activeInHierarchy;}

        // This runs before native/localized canvas styling, even when the optimized roots are hidden.
        internal static bool PrepareForRender()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.handle!=handle){handle=scene.handle;manager=null;nextSearch=0;}
            NativeIce=false;
            if(!scene.isLoaded || scene.name!="Skating")return false;
            if(!manager && Time.unscaledTime>=nextSearch)
            {
                nextSearch=Time.unscaledTime+.15f;
                manager=UnityEngine.Object.FindFirstObjectByType<ManagerScript>();
            }
            var m=manager;
            if(!m || !m.statsScript || !m.skater || m.isMultiplayer || m.statsScript.Multiplayer ||
                m.paused || Active(m.pause) || Active(m.menu) || m.ProgramEnded ||
                Active(m.scoresPlease) || Active(m.endScreen) || Active(m.podiumUi))return false;
            if(m.statsScript.Tutorial)
            {
                if(Active(m.techTutorial) || !m.tutorialScript || Active(m.tutorialScript.EndTutorialUi))return false;
            }
            else if(!(m.shortProgram || m.freeProgram) || m.trainingProgram || m.challenge)return false;
            if(Time.frameCount!=lastPollFrame)
            {
                lastPollFrame=Time.frameCount;
                var mapping=m.skater.customControls;
                var keyboard=TutorialNative.RecordKey(mapping);
                var pad=m.controllerConnected && !m.statsScript.Mobile?TutorialNative.RecordKey(mapping,true):KeyCode.None;
                bool keys=keyboard!=KeyCode.None && Input.GetKeyDown(keyboard);
                if(keys && (Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift)))
                {
                    if(!Original)Cycle();
                }
                else if(keys || (pad!=KeyCode.None && Input.GetKeyDown(pad)))SetOriginal(!Original);
            }
            NativeIce=Original;return NativeIce;
        }

        internal static string ShortcutHint(KeyCode key,KeyCode pad,bool touch)
        {
            if(touch || key==KeyCode.None)return NextLabel;
            string stock=pad==KeyCode.None?key.ToString():key+" / "+TutorialNative.RecordPrefix(KeyCode.None,pad,false).Trim();
            return stock+ModLanguage.IcePick("  作者原版","  Original HUD")+"\nShift+"+key+"  "+NextLabel;
        }

        internal static string NextLabel
        {
            get
            {
                return Current==IceDisplay.Compact ? ModLanguage.IcePick("突出显示","Emphasize HUD") :
                                                     ModLanguage.IcePick("恢复简洁","Compact HUD");
            }
        }
    }

    internal static class IceLettering
    {
        internal static readonly Color Cyan=new Color32(90,222,255,255), Mint=new Color32(86,245,175,255),
            Gold=new Color32(255,194,66,255), Coral=new Color32(255,153,128,255);

        // The SDF outline and tight shadow follow the glyph contours; the surrounding ice stays visible.
        internal static Material Create(TMP_FontAsset font)
        {
            var material=new Material(font.material);
            material.name="FSL outlined ice lettering";
            material.EnableKeyword("OUTLINE_ON");
            material.SetColor("_OutlineColor",new Color32(12,30,51,255));
            material.SetFloat("_OutlineWidth",.24f);
            material.EnableKeyword("UNDERLAY_ON");
            material.SetColor("_UnderlayColor",new Color32(12,30,51,245));
            material.SetFloat("_UnderlayOffsetX",.08f);material.SetFloat("_UnderlayOffsetY",-.18f);
            material.SetFloat("_UnderlayDilate",.18f);material.SetFloat("_UnderlaySoftness",.06f);
            return material;
        }
    }

    // Both ice views use the same timing window that the skater's landing judge reads.
    internal sealed class MusicWindow
    {
        readonly RectTransform panel, track, cursor;
        readonly TMP_Text caption;
        int previousStyle = -1;
        string lastNative, lastNumber, lastSecond, lastCountdownLabel;
        bool lastEnglish;

        static RectTransform Child(Transform parent, string name, float width, float height)
        {
            var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            r.SetParent(parent,false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f,0);
            r.sizeDelta = new Vector2(width,height);
            return r;
        }

        static Image Paint(RectTransform r, Color color)
        {
            var image = r.gameObject.AddComponent<Image>();
            image.color = color; image.raycastTarget = false;
            return image;
        }

        internal MusicWindow(Transform host, TMP_FontAsset font, Material lettering)
        {
            panel = Child(host,"Music window",472,65);
            caption = Child(panel,"Beat cue",442,42).gameObject.AddComponent<TextMeshProUGUI>();
            caption.rectTransform.anchoredPosition = new Vector2(0,17);
            caption.font = font; caption.fontSharedMaterial=lettering; caption.fontSize = 29; caption.enableAutoSizing = true;
            caption.fontSizeMin = 23; caption.fontSizeMax = 29;
            caption.fontStyle = FontStyles.Bold; caption.alignment = TextAlignmentOptions.Midline;
            caption.richText = false; caption.raycastTarget = false;
            caption.textWrappingMode = TextWrappingModes.NoWrap; caption.overflowMode = TextOverflowModes.Ellipsis;
            ModLanguage.BindIce(caption);
            track = Child(panel,"Timing rail",384,4);
            track.anchoredPosition = new Vector2(0,10);
            Paint(track,new Color32(47,78,97,255));
            var target = Child(track,"Best landing zone",76.8f,8);
            target.anchoredPosition = new Vector2(0,-2);
            Paint(target,IceLettering.Mint);
            cursor = Child(track,"Music cursor",5,15);
            Paint(cursor,Color.white);
            SetVisible(false);
        }

        internal void SetVisible(bool visible)
        {
            if (panel.gameObject.activeSelf != visible) panel.gameObject.SetActive(visible);
        }

        internal void Draw(float timer, string nativeCountdown, string waitingHint, bool tutorial)
        {
            // Native text ends with the current song's seconds, including workshop tracks.
            if (lastNative != nativeCountdown)
            {
                lastNative = nativeCountdown;
                lastNumber = "";
                if (!string.IsNullOrWhiteSpace(nativeCountdown))
                {
                    int split = Mathf.Max(nativeCountdown.LastIndexOf('>'),nativeCountdown.LastIndexOf('\n'));
                    string number = nativeCountdown.Substring(split + 1).Trim();
                    float seconds;
                    if (TrySeconds(number,out seconds))
                        lastNumber = seconds.ToString("0.0",CultureInfo.InvariantCulture);
                }
            }
            bool active = timer > .1f;
            bool best = active && timer >= 2f && timer <= 3f;
            bool prominent = HudDisplayMode.Current == IceDisplay.Prominent;
            string message;
            if (active)
                message = timer < 2f ? ModLanguage.IcePick("音乐拍点 · 准备落冰","Music cue · Prepare to land") :
                    best ? ModLanguage.IcePick("现在落冰 · 最佳拍点","Land now · Best timing") :
                    ModLanguage.IcePick("最佳拍点已过","Past the best landing window");
            else if (!string.IsNullOrEmpty(lastNumber) || !string.IsNullOrWhiteSpace(waitingHint))
            {
                string seconds=string.IsNullOrEmpty(lastNumber)?waitingHint:lastNumber;
                if(seconds!=lastSecond || lastEnglish!=HudDisplayMode.English)
                {
                    lastSecond=seconds;lastEnglish=HudDisplayMode.English;
                    float numeric;
                    lastCountdownLabel=TrySeconds(seconds,out numeric)
                        ? ModLanguage.IcePick("下一音乐拍点   ","Next music cue   ")+numeric.ToString("0.0",CultureInfo.InvariantCulture)+ModLanguage.IcePick(" 秒"," s")
                        : seconds;
                }
                message=lastCountdownLabel;
            }
            else
                message = tutorial ? ModLanguage.IcePick("等待下一次音乐拍点","Waiting for the next music cue") : "";
            SetVisible(message.Length > 0);
            if (message.Length == 0) return;

            int style = (prominent ? 4 : 0) + (!active ? 0 : best ? 2 : timer<2f ? 1 : 3);
            if (style != previousStyle)
            {
                previousStyle = style;
                panel.localScale = Vector3.one * (prominent ? 1.32f : 1f);
                panel.anchoredPosition = new Vector2(0,prominent ? 212 : 110);
                panel.sizeDelta = new Vector2(472,active ? 65 : 51);
                caption.rectTransform.anchoredPosition = new Vector2(0,active ? 17 : 5);
                caption.color = !active ? IceLettering.Cyan : best ? IceLettering.Mint :
                    timer<2f ? IceLettering.Gold : IceLettering.Coral;
                track.gameObject.SetActive(active);
            }
            if (caption.text != message) caption.text = message;
            if (active) cursor.anchoredPosition = new Vector2(384f * (Mathf.Clamp01(timer/5f)-.5f),-5);
        }

        static bool TrySeconds(string value,out float seconds)
        {
            return (float.TryParse(value,NumberStyles.Float,CultureInfo.CurrentCulture,out seconds) ||
                    float.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out seconds))
                && !float.IsNaN(seconds) && !float.IsInfinity(seconds);
        }
    }
}
