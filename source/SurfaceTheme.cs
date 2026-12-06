using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using UObject=UnityEngine.Object;

namespace FslVisual
{
    internal static partial class SkatingInterface
    {
        static readonly Color Deep=new Color32(16,36,48,250), Inset=new Color32(27,52,65,250);
        static readonly Color Tile=new Color32(46,71,82,255), Muted=new Color32(180,204,207,255);
        static readonly Dictionary<Selectable,ControlState> Controls=new Dictionary<Selectable,ControlState>();
        static readonly Dictionary<Text,LegacyState> Legacy=new Dictionary<Text,LegacyState>();
        static readonly List<Text> ActiveLegacy=new List<Text>();
        static readonly HashSet<Graphic> Seen=new HashSet<Graphic>();
        static readonly List<Graphic> Fresh=new List<Graphic>();
        static readonly List<Canvas> NativeCanvases=new List<Canvas>();
        static readonly HashSet<Transform> Prepared=new HashSet<Transform>();
        static readonly HashSet<UnityEngine.EventSystems.BaseRaycaster> KnownCasters=new HashSet<UnityEngine.EventSystems.BaseRaycaster>();
        static readonly List<FslWardrobeTint> WardrobeTints=new List<FslWardrobeTint>();
        static bool binding, nativeIce, stockChinese;
        // Top-level gameplay sections from the Skating canvas. Pause, pre-skate, results and lobby have their own UI.
        static readonly HashSet<string> IceSections=new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "ScoreUi","Timer","Speed","Energy","selected Jump","jumps Performed","Information","Tutorial",
            "COMPONENTS","Components Timer","Next Musical Jump in","AttentionUi","Actions","Angles","MobileControlls",
            "SpInfoObject","Distance","Euler","combo Chart","Combo","musicText","rotation","Arrows","mystyrious","multiTimer"
        };

        static bool IceSection(Transform root)
        {
            return root && root.gameObject.scene.name=="Skating" && IceSections.Contains(root.name.Trim());
        }
        internal static bool InIceSection(Component c) { return c && IceSection(SectionOf(c.transform)); }
        static void RestoreIce<K,V>(Dictionary<K,V> states,Action<K,V> restore) where K:Component
        {
            foreach(var key in new List<K>(states.Keys))if(InIceSection(key))
            {
                restore(key,states[key]);states.Remove(key);
            }
        }

        internal static void SetNativeIcePresentation(bool value)
        {
            bool chinese=value && !HudDisplayMode.English;
            if(value==nativeIce && chinese==stockChinese)return;
            nativeIce=value;stockChinese=chinese;
            // On re-entry allow visible native UI to be bound again in this same pre-render pass.
            Seen.RemoveWhere(g=>InIceSection(g));Prepared.RemoveWhere(t=>InIceSection(t));Sections.RemoveWhere(IceSection);
            for(int i=ExtraLabels.Count-1;i>=0;i--)
            {
                var go=ExtraLabels[i];if(!go || !InIceSection(go.transform.parent))continue;
                go.SetActive(false);UObject.Destroy(go);ExtraLabels.RemoveAt(i);
            }
            SurfaceIcons.RestoreIce();
            RestoreIce(Controls,(control,state)=>state.Restore(control));
            RestoreIce(Legacy,(label,state)=>state.Restore(label));
            ActiveLegacy.RemoveAll(t=>!t || InIceSection(t));
            RestoreIce(Panels,(image,state)=>state.Restore(image));
            RestoreIce(Labels,(label,state)=>state.Restore(label));
            RestoreIce(Layouts,(rect,state)=>state.Restore(rect));
        }
        static int population;
        static float cleanupAt;
        static Font legacyFont;

        static bool Own(Transform t)
        {
            return t.name.StartsWith("FSL ",StringComparison.Ordinal);
        }
        static Transform SectionOf(Transform t)
        {
            Transform candidate=t, fallback=null;
            for(Transform p=t;p;p=p.parent)
            {
                if(Own(p)) return null;
                if(p.GetComponent<Canvas>())
                {
                    if(!p.parent || p.name=="Canvas")return candidate;
                    fallback=candidate;
                }
                candidate=p;
            }
            return fallback;
        }
        static void IndexCanvases(Scene scene)
        {
            NativeCanvases.Clear();KnownCasters.Clear();
            foreach(Canvas candidate in UObject.FindObjectsByType<Canvas>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            {
                if(candidate.gameObject.scene.handle!=scene.handle && candidate.gameObject.scene.name!="DontDestroyOnLoad") continue;
                bool owner=false;
                for(Transform t=candidate.transform;t;t=t.parent) if(Own(t)){owner=true;break;}
                if(!owner)NativeCanvases.Add(candidate);
            }

        }
        static void RefreshSurfaces(bool force)
        {
            Scene scene=SceneManager.GetActiveScene();
            if(!scene.isLoaded)return;
            if(scene.handle!=sceneHandle)
            {
                // References to previous scenes include inactive templates. Reset only detached objects.
                PurgeDestroyed();
                sceneHandle=scene.handle; IndexCanvases(scene);
            }
            else if(force) IndexCanvases(scene);
            BeforeRender();
        }
        internal static void BeforeRender()
        {
            if(!font || binding)return;
            Scene scene=SceneManager.GetActiveScene();
            if(!scene.isLoaded)return;
            if(scene.handle!=sceneHandle){RefreshSurfaces(true);return;}
            // Runtime file picker and workshop roots can move into DontDestroyOnLoad.
            // Their active event raycasters supply the new canvas on its first frame.
            var casters=UnityEngine.EventSystems.RaycasterManager.GetRaycasters();
            for(int i=0;i<casters.Count;i++)
            {
                var rc=casters[i];if(!rc || !KnownCasters.Add(rc) || !(rc is GraphicRaycaster))continue;
                Canvas canvas=rc.GetComponent<Canvas>();
                if(canvas && SectionOf(canvas.transform) && !NativeCanvases.Contains(canvas))NativeCanvases.Add(canvas);
            }
            binding=true;
            try
            {
                if(Time.unscaledTime>=cleanupAt && Seen.Count>population+96)
                {
                    PurgeDestroyed();population=Seen.Count;cleanupAt=Time.unscaledTime+30;
                }
                if(wardrobe!=null)wardrobe.Update();
                Fresh.Clear();
                for(int i=0;i<NativeCanvases.Count;i++)
                {
                    Canvas canvas=NativeCanvases[i];
                    if(!canvas || !canvas.isActiveAndEnabled)continue;
                    var graphics=GraphicRegistry.GetGraphicsForCanvas(canvas);
                    for(int j=0;j<graphics.Count;j++)
                    {
                        Graphic g=graphics[j];
                        if(g && Seen.Add(g))Fresh.Add(g);
                    }
                }
                for(int i=0;i<Fresh.Count;i++)
                {
                    Graphic g=Fresh[i];if(!g)continue;
                    Transform section=SectionOf(g.transform);
                    if(!section)continue;
                    if(nativeIce && IceSection(section))
                    {
                        if(stockChinese)TranslateOriginalIce(g,section);
                    }
                    else ProcessGraphic(g,section);
                }
                for(int i=ActiveLegacy.Count-1;i>=0;i--)
                {
                    Text t=ActiveLegacy[i];
                    if(!t){ActiveLegacy.RemoveAt(i);continue;}
                    if(t.isActiveAndEnabled)Legacy[t].Update(t);
                }
            }
            finally{binding=false;Fresh.Clear();}
        }
        internal static void PrepareVisible(Transform tree)
        {
            if(!tree || !font || !Prepared.Add(tree))return;
            Transform section=SectionOf(tree);
            if(!section || nativeIce && IceSection(section))return;
            foreach(Selectable s in tree.GetComponentsInChildren<Selectable>(true)) if(SectionOf(s.transform))DressControl(s);
            foreach(Graphic g in tree.GetComponentsInChildren<Graphic>(true))
                if(Seen.Add(g) && SectionOf(g.transform))ProcessGraphic(g,section);
        }
        internal static void PrepareNotice(LapinerTools.uMyGUI.uMyGUI_PopupText popup)
        {
            if(!popup || !font)return;
            foreach(Text t in popup.GetComponentsInChildren<Text>(true))
            {
                LegacyState state;
                if(!Legacy.TryGetValue(t,out state))
                {
                    state=new LegacyState(t,popup.name);
                    Legacy.Add(t,state);ActiveLegacy.Add(t);
                }
                state.Update(t);
            }
        }
        static void ProcessGraphic(Graphic graphic,Transform section)
        {
            string sectionName=section.name.Trim();
            if(Sections.Add(section))DecorateSection(section,sectionName);
            Selectable s=graphic.GetComponentInParent<Selectable>(true);
            if(s)DressControl(s);
            TMP_Text tmp=graphic as TMP_Text;
            if(tmp){if(!Labels.ContainsKey(tmp))Prepare(tmp,section);return;}
            Text text=graphic as Text;
            if(text)
            {
                if(Legacy.ContainsKey(text))return;
                var state=new LegacyState(text,sectionName);Legacy.Add(text,state);ActiveLegacy.Add(text);state.Update(text);
                return;
            }
            Image image=graphic as Image;
            if(image)DressImage(image,section,s);
        }
        sealed class LegacyState
        {
            readonly Font oldFont;
            readonly Color oldColor;
            readonly bool protectedValue, popup, iceLocale;
            readonly TextMeshProUGUI popupFallback;
            string source,result;
            bool lastEnglish;
            internal LegacyState(Text t,string section,bool original=false)
            {
                iceLocale=InIceSection(t);
                oldFont=t.font;oldColor=t.color;
                InputField input=t.GetComponentInParent<InputField>(true);
                bool itemData=false;
                for(Transform node=t.transform;node;node=node.parent)
                {
                    string n=node.name;
                    if(Contains(n,"FileBrowserItem") || Contains(n,"WorkshopItemListEntry") || Contains(n,"LeaderboardListEntry"))
                    { itemData=true;break; }
                    if(node.GetComponent<Canvas>())break;
                }
                protectedValue=itemData || (input && input.textComponent==t) || Contains(t.name,"filename") || Contains(t.name,"chat") || Contains(t.name,"songname");
                if(legacyFont)t.font=legacyFont;
                if(!original && SectionOnDark(section)){var tone=Paper;tone.a=oldColor.a;t.color=tone;}
                popup=t.GetComponentInParent<LapinerTools.uMyGUI.uMyGUI_PopupText>(true);
                if(popup && (!t.font || !t.font.dynamic || !t.font.HasCharacter('冰')))
                {
                    // Preserve the native Text as the message source and the button's click target.
                    var go=new GameObject("FSL notification text",typeof(RectTransform));
                    var rect=(RectTransform)go.transform;rect.SetParent(t.transform,false);
                    rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
                    popupFallback=go.AddComponent<TextMeshProUGUI>();popupFallback.font=font;
                    popupFallback.color=t.color;popupFallback.raycastTarget=false;
                    popupFallback.fontSize=t.fontSize;popupFallback.enableAutoSizing=t.resizeTextForBestFit;
                    if(t.resizeTextForBestFit){popupFallback.fontSizeMin=t.resizeTextMinSize;popupFallback.fontSizeMax=t.resizeTextMaxSize;}
                    popupFallback.alignment=PopupAlignments[(int)t.alignment];
                    popupFallback.fontStyle=(FontStyles)(int)t.fontStyle;
                    popupFallback.richText=t.supportRichText;
                    popupFallback.textWrappingMode=t.horizontalOverflow==HorizontalWrapMode.Wrap?TextWrappingModes.Normal:TextWrappingModes.NoWrap;
                    var hidden=t.color;hidden.a=0;t.color=hidden;
                }
            }
            static readonly TextAlignmentOptions[] PopupAlignments={TextAlignmentOptions.TopLeft,TextAlignmentOptions.Top,TextAlignmentOptions.TopRight,
                TextAlignmentOptions.Left,TextAlignmentOptions.Center,TextAlignmentOptions.Right,TextAlignmentOptions.BottomLeft,TextAlignmentOptions.Bottom,TextAlignmentOptions.BottomRight};
            internal void Update(Text t)
            {
                if(protectedValue)return;
                string displayed=popupFallback?source:result;
                bool english=iceLocale?HudDisplayMode.English:ModLanguage.English;
                if(t.text==displayed && lastEnglish==english)return;
                if(t.text!=displayed || source==null)source=t.text;
                lastEnglish=english;
                result=source;
                if(lastEnglish)
                {
                    if(popupFallback)popupFallback.text=source;
                    else if(t.text!=source)t.text=source;
                    return;
                }
                if(popup && !string.IsNullOrEmpty(source))
                {
                    if(source=="New Record")result="新纪录";
                    else if(source=="Steam Error")result="Steam 错误";
                    else if(string.Equals(source,"OK",StringComparison.OrdinalIgnoreCase))result="确定";
                    else if(source.StartsWith("Score: ",StringComparison.Ordinal) && source.Contains("\nGlobal Rank: "))
                        result="分数："+source.Substring(7).Replace("\nGlobal Rank: ","\n全球排名：");
                }
                else if(!string.IsNullOrEmpty(source) && HasLatin(source))
                {
                    string translated;
                    if(Words.TryGetValue(Key(source),out translated)) result=translated;
                    else if(source.StartsWith("sort by:",StringComparison.OrdinalIgnoreCase))
                    {
                        string option=source.Substring(8).Trim();
                        result="排序方式\n"+(Words.TryGetValue(Key(option),out translated)?translated:option);
                    }
                    else if(source.StartsWith("PAGE ",StringComparison.OrdinalIgnoreCase) && source.Length>5 && char.IsDigit(source[5]))
                        result="页码 "+source.Substring(5);
                }
                if(popupFallback)popupFallback.text=result;
                else if(result!=source)t.text=result;
            }
            internal void Restore(Text t)
            {
                if(!t)return;
                if(popupFallback){popupFallback.enabled=false;UObject.Destroy(popupFallback.gameObject);}
                t.font=oldFont;t.color=oldColor;if(t.text==result && source!=null)t.text=source;
            }
        }
        static void Purge<TKey,TValue>(Dictionary<TKey,TValue> list) where TKey:UObject
        {
            foreach(TKey key in new List<TKey>(list.Keys))if(!key)list.Remove(key);
        }
        static void PurgeDestroyed()
        {
            SurfaceIcons.Purge();KnownCasters.RemoveWhere(c=>!c);WardrobeTints.RemoveAll(c=>!c);
            Seen.RemoveWhere(g=>!g);Prepared.RemoveWhere(t=>!t);Sections.RemoveWhere(t=>!t);
            Purge(Controls);Purge(Legacy);Purge(Labels);Purge(Panels);Purge(Layouts);
            ActiveLegacy.RemoveAll(t=>!t);NewSurfaces.RemoveAll(i=>!i);ExtraLabels.RemoveAll(g=>!g);
        }
        static void RestoreSurfaces()
        {
            if(wardrobe!=null){wardrobe.Restore();wardrobe=null;}
            SurfaceIcons.Restore();KnownCasters.Clear();
            foreach(var effect in WardrobeTints)if(effect){effect.enabled=false;UObject.Destroy(effect);}
            WardrobeTints.Clear();
            foreach(var pair in Controls)pair.Value.Restore(pair.Key);
            foreach(var pair in Legacy)pair.Value.Restore(pair.Key);
            Controls.Clear();Legacy.Clear();ActiveLegacy.Clear();NativeCanvases.Clear();Seen.Clear();Prepared.Clear();population=0;cleanupAt=0;
        }
        static void WardrobeCard(Button b)
        {
            DressControl(b);
            var im=b.targetGraphic as Image;if(!im)return;
            var colors=b.colors;colors.normalColor=Color.white;colors.highlightedColor=new Color32(236,255,246,255);
            colors.selectedColor=new Color32(218,252,243,255);colors.pressedColor=new Color32(184,221,217,255);
            colors.disabledColor=new Color32(196,211,218,210);ApplyInitialPalette(b,colors);
            var effect=im.GetComponent<FslWardrobeTint>();
            if(!effect){effect=im.gameObject.AddComponent<FslWardrobeTint>();WardrobeTints.Add(effect);}
        }
        static bool ThemedControl(Selectable s)
        {
            DressControl(s);ControlState state;return Controls.TryGetValue(s,out state) && state.Dark;
        }
        // The first color belongs to this frame. Only later pointer/focus changes should tween.
        static void ApplyInitialPalette(Selectable control,ColorBlock colors)
        {
            ColorBlock initial=colors;
            initial.fadeDuration=0;
            control.transition=Selectable.Transition.ColorTint;
            control.colors=initial;
            control.colors=colors;
        }
        sealed class ControlState
        {
            internal bool Dark;readonly ColorBlock colors;
            readonly Selectable.Transition transition;
            internal ControlState(Selectable s){colors=s.colors;transition=s.transition;}
            internal void Restore(Selectable s){if(s){s.colors=colors;s.transition=transition;}}
        }
        static string SpriteName(Image im){return im.sprite?im.sprite.name:"";}
        static bool PlateSprite(string art)
        {
            return art=="button" || art=="UISprite" || art=="recta" || art=="ui bar" || art=="ui bar2" ||
                   art=="Background" || art=="InputFieldBackground" || art=="gradient" || art=="";
        }
        static bool SectionOnDark(string section)
        {
            return section!="Actions" && section!="MobileControlls" && section!="loading" && section!="LoadingScreen" &&
                   section!="Angles" && section!="Distance" && section!="Euler" && section!="euler";
        }
        static bool Primary(string n)
        {
            return n=="play" || n=="start" || n=="confirm" || n=="resume" || n=="save" || n=="continue" || n=="next";
        }
        static bool StrongTint(Color c)
        {
            return Mathf.Max(c.r,Mathf.Max(c.g,c.b))-Mathf.Min(c.r,Mathf.Min(c.g,c.b))>.25f;
        }
        static void SetSurface(Image image,Color tint,bool preserveTint)
        {
            if(!image || Panels.ContainsKey(image) || image.type==Image.Type.Filled)return;
            var original=image.color;
            Panels.Add(image,new PanelState(image));
            image.overrideSprite=plate;image.type=Image.Type.Sliced;
            if(!preserveTint){tint.a=original.a;image.color=tint;}
        }
        static void DressControl(Selectable s)
        {
            if(!s || Controls.ContainsKey(s))return;
            var state=new ControlState(s);Controls.Add(s,state);
            Image im=s.targetGraphic as Image;
            if(!im || im.type==Image.Type.Filled)return;
            var art=SpriteName(im);
            bool simple=PlateSprite(art);
            bool plateControl=s is Button || s is TMP_InputField || s is InputField || s is Dropdown || s is TMP_Dropdown;
            bool preserve=!simple || s is Slider || s is Scrollbar || s is Toggle;
            var colors=s.colors;
            if(plateControl && simple)
            {
                string n=s.name.Trim().ToLowerInvariant();
                bool primary=Primary(n);
                SetSurface(im,Color.white,StrongTint(im.color));
                state.Dark=true;
                colors.normalColor=primary?new Color32(41,99,99,255):Tile;
                colors.highlightedColor=new Color32(65,110,117,255);
                colors.selectedColor=new Color32(55,109,113,255);
                colors.pressedColor=new Color32(30,70,78,255);
                colors.disabledColor=new Color32(41,54,61,189);
            }
            else if(preserve)
            {
                // The original control's texture carries meaning (joystick direction,
                // ice venue, clothing pattern, swatch, avatar or imported cover).
                // Keep its neutral state intact and give rollover a subtle ice tint.
                colors.highlightedColor=new Color32(216,248,240,255);
                colors.selectedColor=new Color32(192,234,225,255);
                colors.pressedColor=new Color32(148,200,193,255);
            }
            colors.fadeDuration=.075f;colors.colorMultiplier=1;
            if(s.transition==Selectable.Transition.SpriteSwap || s.transition==Selectable.Transition.Animation)
            {
                if(!state.Dark)return;
            }
            ApplyInitialPalette(s,colors);
        }
        static void DressImage(Image im,Transform section,Selectable nearest)
        {
            if(Panels.ContainsKey(im) || im.type==Image.Type.Filled)return;
            string art=SpriteName(im),n=im.name,group=section.name.Trim();
            if(nearest && nearest.targetGraphic==im)return;
            bool direct=im.transform.parent==section;
            if(group=="Menu" && (im.transform==section || (direct && n=="Image")))return;
            if(group=="Actions" || group=="MobileControlls" || group=="loading" || group=="LoadingScreen")return;
            if(group=="CharacterUi" && direct && n=="Image" || group=="Music Menu" && direct && n=="Image" ||
               group=="StepChoreo" && direct && n=="Image" || group=="PosesUi" && direct && n=="Image" ||
               group=="Components Ui" && direct && n=="Image" || group=="CompetitonScreen" && direct && n=="Panel (1)")
            {
                // These full-bleed flat illustrations are watermarks behind the panel.
                RememberColor(im,new Color(.65f,.85f,.84f,.09f));return;
            }
            if(SurfaceIcons.Apply(im,art))return;
            if(!im.sprite && !(n=="BG" || n=="BG big" || n=="Contents" || n=="Background" || n=="Separator" || n.EndsWith("Window") || n.EndsWith("BG")))return;
            if(!PlateSprite(art))return;
            if(nearest is Slider || nearest is Scrollbar)
            {
                if(n=="Background")SetSurface(im,Tile,false);
                else if(n=="Fill" && !StrongTint(im.color))SetSurface(im,Accent,false);
                return;
            }
            if(nearest && nearest.transform!=im.transform)return;
            if(art=="button" || Contains(n,"color") || Contains(n,"fill") || n=="Viewport" || im.GetComponent<Mask>())return;
            SetSurface(im,im.transform==section?Deep:Inset,false);
        }
        static void RememberColor(Image im,Color value)
        {
            if(Panels.ContainsKey(im))return;Panels.Add(im,new PanelState(im));im.color=value;
        }
    }
}
