using System;
using System.Globalization;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace FslVisual
{
    internal sealed class TutorialView
    {
        static readonly Color Ink=new Color32(11,33,42,255),Paper=new Color32(247,251,249,255),
            Soft=new Color32(221,233,234,255),Mint=IceLettering.Mint,Warm=IceLettering.Coral;
        static readonly Vector2 TL=new Vector2(0,1),TR=Vector2.one,BL=Vector2.zero,BR=new Vector2(1,0),BC=new Vector2(.5f,0);
        readonly TMP_FontAsset font;
        readonly CultureInfo ci=CultureInfo.InvariantCulture;
        readonly Sprite round;
        readonly Texture2D corners;
        readonly Material iceText,feedbackInk;
        RectTransform hud,heading,task,score,speedPanel,speedFill,lessonKey,details,detailsButton,lastAction,aux,filmButton,film,screen;
        MusicWindow musicWindow;
        RectTransform introLanguages,startButton,menuButton,restartButton,timeBox,focusMark;
        RectTransform skillPanel,summary,receipt,markerIcon;
        TMP_Text receiptText,markerGlyph;
        int drawnMarker=-1;
        RawImage filmImage;
        TMP_Text section,title,hint,key,verb,tip,goal,progress,kinds,clock,auxText,tech,actName,bv,goe,total,recordButtonText,recordStats,recordExtra,filmLabel;
        TMP_Text openingTitle,openingHint,enText,ruText;
        TMP_Text skillReadout,summaryTech,summaryMusic,summaryPickups,summaryActions,summaryReceipt;
        int shownStage=-1,lessonHash,recordHash,shownSecond=-1,shownTech=-9999999,scoreShape=-1;
        int lastNativeStage=-100;
        bool lessonDirty=true,recordsDirty=true,showFilm,prevOpening,prevFinish;
        bool detailsOpen { get { return !showFilm && HudDisplayMode.Current!=IceDisplay.Compact; } }
        IceDisplay? appliedMode;
        float pickupAckUntil,lastSpeed=-1,elapsedBase,lastElapsed,scoreUntil;
        int lastRevision,summaryHash;
        KeyCode detailKey=KeyCode.F2,padDetailKey=KeyCode.None;
        string previousNextLabel;
        bool previousTouch;
        bool skillAboveMusic;
        GameObject sessionFocus;
        static readonly Regex KeyTokens=new Regex(@"(?<![A-Za-z])(?:W、A、S 或 D|W A S D|WASD|Right Ctrl|右 Ctrl|Enter|Tab|Space|空格|Q|E)(?![A-Za-z])");
        internal GameObject Root {get; private set;}
        internal bool DemoOpen {get {return showFilm;}}

        internal TutorialView(TMP_FontAsset font,Transform native,Action start,Action menu,Action restart,Action english,Action russian)
        {
            this.font=font;
            if(!native || !native.GetComponent<Canvas>())throw new InvalidOperationException("Skating canvas unavailable");
            try
            {
                corners=MakeCorners();
                round=Sprite.Create(corners,new Rect(0,0,64,64),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect,new Vector4(25,25,25,25));
                iceText=IceLettering.Create(font);
                feedbackInk=new Material(font.material);
                feedbackInk.name="FSL Tutorial ink on ice";
                feedbackInk.SetColor("_FaceColor",Ink);
                feedbackInk.EnableKeyword("OUTLINE_ON");
                feedbackInk.SetColor("_OutlineColor",new Color32(245,250,247,255));
                feedbackInk.SetFloat("_FaceDilate",.08f);
                feedbackInk.SetFloat("_OutlineWidth",.16f);
                feedbackInk.EnableKeyword("UNDERLAY_ON");
                feedbackInk.SetColor("_UnderlayColor",new Color32(235,245,242,225));
                feedbackInk.SetFloat("_UnderlayDilate",.09f);feedbackInk.SetFloat("_UnderlaySoftness",.05f);
                feedbackInk.SetFloat("_UnderlayOffsetX",0);feedbackInk.SetFloat("_UnderlayOffsetY",-.14f);
                Root=new GameObject("FSL Ice Tutorial",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster));
                var rt=(RectTransform)Root.transform;rt.SetParent(native,false);
                rt.anchorMin=Vector2.zero;rt.anchorMax=Vector2.one;rt.offsetMin=rt.offsetMax=Vector2.zero;
                var canvas=Root.GetComponent<Canvas>();
                canvas.overrideSorting=true;canvas.sortingOrder=640;
                hud=Rect(Root.transform,"Ice HUD",0,0,1920,1080);
                hud.anchorMin=hud.anchorMax=hud.pivot=new Vector2(.5f,.5f);
                BuildHeader();
                BuildLesson();
                BuildScore();
                BuildLower();
                BuildScreen(start,menu,restart,english,russian);
                Fit();
            }
            catch { Dispose(); throw; }
        }
        static Texture2D MakeCorners()
        {
            const int size=64;
            const float radius=24;
            var map=new Color32[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float dx=Mathf.Max(Mathf.Abs(x+.5f-size*.5f)-(size*.5f-radius),0);
                float dy=Mathf.Max(Mathf.Abs(y+.5f-size*.5f)-(size*.5f-radius),0);
                float cover=Mathf.Clamp01(radius+.5f-Mathf.Sqrt(dx*dx+dy*dy));
                map[y*size+x]=new Color32(255,255,255,(byte)Mathf.RoundToInt(cover*255));
            }
            var tx=new Texture2D(size,size,TextureFormat.RGBA32,false);
            tx.name="FSL Tutorial rounded mask";tx.wrapMode=TextureWrapMode.Clamp;tx.filterMode=FilterMode.Bilinear;
            tx.SetPixels32(map);tx.Apply(false,true);return tx;
        }
        static RectTransform Rect(Transform parent,string name,float x,float y,float w,float h)
        {
            var rect=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            rect.SetParent(parent,false);rect.anchorMin=rect.anchorMax=rect.pivot=TL;
            rect.sizeDelta=new Vector2(w,h);rect.anchoredPosition=new Vector2(x,-y);return rect;
        }
        static void Dock(RectTransform rect,Vector2 anchor,float x,float y)
        {
            rect.anchorMin=rect.anchorMax=rect.pivot=anchor;rect.anchoredPosition=new Vector2(x,y);
        }
        static void Top(RectTransform rect,float x,float y){rect.anchoredPosition=new Vector2(x,-y);}
        static void Height(RectTransform rect,float h){rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,h);}
        static void Visible(Transform t,bool on){if(t && t.gameObject.activeSelf!=on)t.gameObject.SetActive(on);}
        static void Copy(TMP_Text t,string value){value=value??"";if(t.text!=value)t.text=value;}
        Image Paint(RectTransform r,Color color,bool rounded)
        {
            var image=r.gameObject.AddComponent<Image>();image.color=color;image.raycastTarget=false;
            if(rounded){image.sprite=round;image.type=Image.Type.Sliced;}
            return image;
        }
        RectTransform Shape(Transform parent,string name,float x,float y,float w,float h,Color color,bool rounded=false)
        {
            var rect=Rect(parent,name,x,y,w,h);Paint(rect,color,rounded);return rect;
        }
        TMP_Text Text(Transform parent,string name,string value,float x,float y,float w,float h,int size,Color color,TextAlignmentOptions align=TextAlignmentOptions.MidlineLeft,bool bold=false)
        {
            var label=Rect(parent,name,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
            label.font=font;label.fontSize=size;label.fontSizeMin=Mathf.Max(14,size-7);label.fontSizeMax=size;
            label.enableAutoSizing=true;label.textWrappingMode=TextWrappingModes.NoWrap;label.overflowMode=TextOverflowModes.Ellipsis;
            label.richText=false;label.raycastTarget=false;label.alignment=align;label.color=color;
            if(bold)label.fontStyle=FontStyles.Bold;
            if(screen && (parent==screen || parent.IsChildOf(screen)))ModLanguage.Bind(label);else ModLanguage.BindIce(label);label.text=value;return label;
        }
        TMP_Text FloatText(Transform parent,string name,string value,float x,float y,float w,float h,int size,Color color,TextAlignmentOptions align=TextAlignmentOptions.MidlineLeft,bool bold=false)
        {
            var label=Text(parent,name,value,x,y,w,h,size,color,align,bold);
            label.fontSharedMaterial=iceText;
            return label;
        }
        void ToggleDetails()
        {
            HudDisplayMode.Cycle();
            if(showFilm)SetFilm(false);
            recordsDirty=true;scoreShape=-1;
        }
        RectTransform ButtonBox(Transform parent,string name,float x,float y,float w,float h,Action action,bool menu=false)
        {
            var box=Rect(parent,name,x,y,w,h);
            var graphic=Paint(box,menu?new Color(.9f,1f,.96f,.11f):Color.clear,true);graphic.raycastTarget=true;
            var button=box.gameObject.AddComponent<Button>();
            button.targetGraphic=graphic;
            var cb=button.colors;cb.highlightedColor=new Color(.74f,1f,.92f,1);cb.pressedColor=new Color(.52f,.81f,.75f,1);cb.fadeDuration=.08f;button.colors=cb;
            if(!menu)
            {
                // The game's SelectFallbackButton scans Buttons on the ice, including ones with Navigation.None.
                box.gameObject.tag="ignore";
                var nav=button.navigation;nav.mode=Navigation.Mode.None;button.navigation=nav;
            }
            button.onClick.AddListener(delegate
            {
                if(!menu && EventSystem.current && EventSystem.current.currentSelectedGameObject==box.gameObject)EventSystem.current.SetSelectedGameObject(null);
                if(action!=null)action();
            });
            return box;
        }
        void BuildHeader()
        {
            heading=Rect(hud,"Tutorial heading",58,33,258,50);
            FloatText(heading,"Breadcrumb","上冰参赛   /   冰上教学",0,1,248,46,21,Soft);
            timeBox=Rect(hud,"Elapsed panel",0,0,195,50);Dock(timeBox,TR,-58,-33);
            FloatText(timeBox,"Elapsed label","练习用时",0,1,98,46,18,Soft,TextAlignmentOptions.MidlineRight);
            clock=FloatText(timeBox,"Elapsed","00:00",102,1,93,46,24,Paper,TextAlignmentOptions.MidlineRight);
        }
        void BuildLesson()
        {
            task=Rect(hud,"Lesson panel",58,122,528,325);
            task.localScale=new Vector3(.94f,.94f,1);
            Shape(task,"Section mark",26,35,20,3,Mint);
            section=FloatText(task,"Lesson section","",54,18,220,35,21,Mint);
            kinds=FloatText(task,"Kinds completed","",278,18,222,35,19,Soft,TextAlignmentOptions.MidlineRight);
            title=FloatText(task,"Lesson title","",26,57,475,59,43,IceLettering.Cyan,TextAlignmentOptions.MidlineLeft,true);
            title.fontSizeMin=28;
            hint=FloatText(task,"Lesson guidance","",27,115,474,38,22,Soft);
            lessonKey=Rect(task,"Keycap",26,188,94,58);
            key=FloatText(lessonKey,"Primary key","",5,1,84,54,26,IceLettering.Gold,TextAlignmentOptions.Midline,true);
            key.fontSizeMin=15;
            verb=FloatText(task,"Instruction","",136,178,364,45,27,Paper,TextAlignmentOptions.MidlineLeft,true);
            tip=FloatText(task,"Action hint","",136,220,364,42,19,Soft);
            tip.textWrappingMode=TextWrappingModes.Normal;
            goal=FloatText(task,"Goal title","",27,283,268,33,20,Soft);
            progress=FloatText(task,"Goal progress","",295,281,203,38,24,Mint,TextAlignmentOptions.MidlineRight,true);
            receipt=Rect(hud,"On-ice coaching",62,444,560,62);
            markerIcon=Rect(receipt,"Marker icon",0,7,30,30);
            markerGlyph=FloatText(markerIcon,"Marker symbol","",1,0,28,30,20,Mint,TextAlignmentOptions.Midline,true);
            receiptText=FloatText(receipt,"Practice feedback","",42,0,516,47,23,Color.white,TextAlignmentOptions.MidlineLeft,true);
            receiptText.fontSharedMaterial=feedbackInk;
        }
        void BuildScore()
        {
            score=Rect(hud,"Live score",0,0,452,150);Dock(score,TR,-58,-119);
            FloatText(score,"Score label","技术累计",191,54,146,43,23,Soft,TextAlignmentOptions.MidlineRight);
            tech=FloatText(score,"Score total","0.00",347,51,105,48,32,Mint,TextAlignmentOptions.MidlineRight,true);
            lastAction=Rect(score,"Last action",0,0,452,150);
            actName=FloatText(lastAction,"Action name","",0,0,285,51,33,Paper,TextAlignmentOptions.MidlineRight,true);
            FloatText(lastAction,"Last caption","本次",291,5,68,44,21,Soft,TextAlignmentOptions.MidlineRight);
            total=FloatText(lastAction,"Action total","",366,0,86,51,34,Paper,TextAlignmentOptions.MidlineRight,true);
            FloatText(lastAction,"Base caption","基础",65,101,88,36,19,Soft,TextAlignmentOptions.MidlineRight);
            bv=FloatText(lastAction,"Base score","",156,101,74,36,22,Paper,TextAlignmentOptions.MidlineRight);
            FloatText(lastAction,"Goe caption","执行",243,101,91,36,19,Soft,TextAlignmentOptions.MidlineRight);
            goe=FloatText(lastAction,"Execution score","",340,101,112,36,22,Soft,TextAlignmentOptions.MidlineRight);
            detailsButton=ButtonBox(hud,"Training records",0,0,267,73,ToggleDetails);
            Dock(detailsButton,BR,-58,41);detailsButton.GetComponent<Image>().color=Color.clear;
            recordButtonText=FloatText(detailsButton,"Records label","",0,0,266,72,20,Soft,TextAlignmentOptions.MidlineRight);
            details=Rect(score,"Records body",0,154,452,221);
            recordStats=FloatText(details,"Recorded actions","",0,4,452,63,19,Paper,TextAlignmentOptions.MidlineRight);
            recordStats.textWrappingMode=TextWrappingModes.Normal;
            recordExtra=FloatText(details,"Recorded elements","",0,65,452,107,18,Soft,TextAlignmentOptions.MidlineRight);
            recordExtra.textWrappingMode=TextWrappingModes.Normal;
        }
        void BuildLower()
        {
            aux=Rect(hud,"Auxiliary controls",0,0,565,185);Dock(aux,BL,58,44);
            auxText=FloatText(aux,"Auxiliary keys","",0,0,563,185,21,Paper);
            auxText.textWrappingMode=TextWrappingModes.Normal;
            speedPanel=Rect(hud,"Speed panel",0,0,370,45);Dock(speedPanel,BC,0,44);
            FloatText(speedPanel,"Speed label","速度",0,0,60,45,19,Soft);
            Shape(speedPanel,"Speed track edge",70,19,295,7,new Color32(12,32,39,200));
            Shape(speedPanel,"Speed track",71,21,293,3,new Color32(213,229,230,140));
            speedFill=Shape(speedPanel,"Speed fill",71,21,0,3,Mint);
            filmButton=Rect(hud,"Demonstration control",0,0,170,50);Dock(filmButton,BR,-327,42);
            var toggle=ButtonBox(filmButton,"Toggle demonstration",0,0,170,50,delegate{SetFilm(!showFilm);});toggle.GetComponent<Image>().color=Color.clear;
            filmLabel=FloatText(toggle,"Demo label","动作示范",0,0,169,50,19,Soft,TextAlignmentOptions.MidlineRight);
            film=Rect(hud,"Demonstration player",0,0,274,311);Dock(film,BR,-58,104);
            filmImage=Rect(film,"Video",9,9,256,256).gameObject.AddComponent<RawImage>();filmImage.raycastTarget=false;filmImage.color=Color.white;
            FloatText(film,"Demo caption","动作示范",12,269,248,34,18,Soft,TextAlignmentOptions.Midline);
            musicWindow=new MusicWindow(hud,font,iceText);
            skillPanel=Rect(hud,"Current skill line",0,0,680,44);Dock(skillPanel,BC,0,103);
            skillReadout=FloatText(skillPanel,"Skill readout","",0,0,680,44,21,Paper,TextAlignmentOptions.Midline);
            Visible(film,false);Visible(skillPanel,false);
        }
        void BuildScreen(Action start,Action menu,Action restart,Action english,Action russian)
        {
            screen=Rect(hud,"Tutorial session",0,0,630,332);Paint(screen,new Color32(11,33,42,173),true);Dock(screen,new Vector2(0,.5f),110,48);
            FloatText(screen,"Session heading","上冰参赛   /   教学",31,22,565,35,22,Mint);
            openingTitle=FloatText(screen,"Session title","",30,65,570,74,52,Paper,TextAlignmentOptions.MidlineLeft,true);
            openingHint=FloatText(screen,"Session description","",32,145,570,42,24,Soft);
            startButton=SessionButton("Start","开始上冰",start);
            menuButton=SessionButton("Menu","返回大厅",menu);
            restartButton=SessionButton("Restart","再练一次",restart);
            introLanguages=Rect(screen,"Original language options",32,275,553,43);
            Text(introLanguages,"Language label","原版语言",0,0,120,40,18,Soft);
            var en=ButtonBox(introLanguages,"EN",132,0,70,39,english,true);
            enText=Text(en,"English label","EN",0,0,70,39,18,Paper,TextAlignmentOptions.Midline);
            var ru=ButtonBox(introLanguages,"RU",214,0,70,39,russian,true);
            ruText=Text(ru,"Russian label","RU",0,0,70,39,18,Paper,TextAlignmentOptions.Midline);
            summary=Rect(screen,"Session summary",32,197,574,140);
            FloatText(summary,"Tech caption","技术累计",0,0,107,45,22,Soft);
            summaryTech=FloatText(summary,"Summary tech","",112,-2,115,47,32,Mint,TextAlignmentOptions.MidlineLeft,true);
            FloatText(summary,"Music caption","音乐性",238,0,88,45,22,Soft);
            summaryMusic=FloatText(summary,"Summary music","",330,-2,92,47,32,Paper,TextAlignmentOptions.MidlineLeft,true);
            FloatText(summary,"Music target","目标 6",432,1,109,43,20,Soft);
            summaryPickups=FloatText(summary,"Summary pickups","",0,54,536,33,21,Soft);
            summaryActions=FloatText(summary,"Summary actions","",0,91,570,37,21,Soft);
            summaryReceipt=FloatText(summary,"Last music landing","",0,126,570,28,18,Mint);
            focusMark=Shape(screen,"Keyboard focus",0,0,32,3,Mint);
            Visible(screen,false);
        }
        RectTransform SessionButton(string name,string title,Action action)
        {
            var b=ButtonBox(screen,name,32,203,210,58,action,true);
            Text(b,"Label",title,4,0,202,56,25,Paper,TextAlignmentOptions.Midline,true);return b;
        }
        static void ButtonMode(RectTransform b,bool primary,bool finish)
        {
            var graphic=b.GetComponent<Image>();graphic.color=primary?Mint:new Color(.035f,.10f,.14f,.64f);
            b.GetComponentInChildren<TMP_Text>().color=primary?Ink:Paper;
            Top(b,primary?32:256,finish?355:203);
        }
        void Opening(bool open,bool finish,bool russian)
        {
            bool special=open || finish;
            var events=EventSystem.current;
            if(!special && events && events.currentSelectedGameObject && events.currentSelectedGameObject.transform.IsChildOf(screen))
                events.SetSelectedGameObject(null);
            Visible(screen,special);
            Visible(task,!special);Visible(score,!special);Visible(speedPanel,!special);Visible(detailsButton,!special);Visible(heading,!special);
            Visible(aux,false);Visible(filmButton,false);musicWindow.SetVisible(false);Visible(skillPanel,false);Visible(receipt,false);
            if(!special)return;
            SetFilm(false);scoreShape=-1;
            Visible(startButton,open);Visible(menuButton,true);Visible(restartButton,finish);Visible(introLanguages,open);Visible(summary,finish);
            screen.GetComponent<Image>().enabled=open;
            ButtonMode(menuButton,finish,finish);
            ButtonMode(open?startButton:restartButton,open,finish);
            Copy(openingTitle,open?"冰上教学":"冰上教学完成");
            Copy(openingHint,open?"从滑行、跳跃开始，练到跟随音乐落冰。":"返回大厅，即可参加入门组比赛。");
            Height(screen,open?334:440);
            enText.color=russian?Soft:Mint;ruText.color=russian?Mint:Soft;
        }
        void EnsureSessionFocus(bool open)
        {
            var events=EventSystem.current;
            if(!events)return;
            var selected=events.currentSelectedGameObject;
            if(!selected || !selected.activeInHierarchy || !selected.transform.IsChildOf(screen))
            {
                selected=(open?startButton:menuButton).gameObject;
                events.SetSelectedGameObject(selected);
            }
            if(sessionFocus!=selected)
            {
                sessionFocus=selected;
                var rect=selected.transform as RectTransform;
                if(!rect)return;
                focusMark.SetParent(rect,false);
                Dock(focusMark,BC,0,-4);
            }
        }
        void SetFilm(bool visible)
        {
            scoreShape=-1;
            showFilm=visible;Visible(film,visible);Copy(filmLabel,visible?"收起示范":"动作示范");
        }
        Vector2 priorSize;
        void Fit()
        {
            var size=((RectTransform)Root.transform).rect.size;
            if(size==priorSize || size.x<=0 || size.y<=0)return;
            priorSize=size;
            float scale=Mathf.Min(size.x/1920f,size.y/1080f);
            hud.localScale=new Vector3(scale,scale,1);hud.sizeDelta=size/scale;
        }
        static int Hash(int h,int n){return unchecked(h*31+n);}
        static int Word(string s){return s==null?0:s.GetHashCode();}
        static string Key(TutorialFrame f,string token)
        {
            bool other=f.Mobile || f.Controller;
            switch(token)
            {
                case "Q":return !string.IsNullOrEmpty(f.PressTurn)?f.PressTurn:other?"转体":"Q";
                case "E":return !string.IsNullOrEmpty(f.PressStep)?f.PressStep:other?"步法":"E";
                case "Tab":return !string.IsNullOrEmpty(f.PressCycle)?f.PressCycle:other?"选择":"Tab";
                case "Enter":return !string.IsNullOrEmpty(f.PressJump)?f.PressJump:other?"跳跃":"Enter";
                case "Space":case "空格":return !string.IsNullOrEmpty(f.PressBoost)?f.PressBoost:other?"冲刺":"空格";
                case "Right Ctrl":case "右 Ctrl":return !string.IsNullOrEmpty(f.PressSpin)?f.PressSpin:other?"旋转":"右 Ctrl";
                default:return !string.IsNullOrEmpty(f.PressMove)?f.PressMove:other?"摇杆":"WASD";
            }
        }
        static string Bind(TutorialFrame f,string text)
        {
            return string.IsNullOrEmpty(text)?"":KeyTokens.Replace(ModLanguage.IceText(text),match=>ModLanguage.IceText(Key(f,match.Value)));
        }
        static int DataHash(TutorialFrame f,int phase)
        {
            int h=phase;
            h=Hash(h,f.Grounded?1:0);h=Hash(h,f.Reversed?1:0);h=Hash(h,f.SelectedGroup);
            h=Hash(h,f.TargetJump);h=Hash(h,f.SelectedStep);h=Hash(h,Word(f.SpinChoice));
            switch(phase)
            {
                case 1:h=Hash(h,f.Jumps);break;
                case 2:
                    h=Hash(Hash(h,f.Reversed?1:0),f.SelectedGroup);
                    for(int i=0;i<6;i++)h=Hash(h,Mathf.Min(2,TutorialLessons.Count(f,i)));
                    break;
                case 3:h=Hash(h,f.Combos);break;
                case 4:case 5:h=Hash(h,f.SequenceActive?1:0);h=Hash(h,f.ChoreoActive?1:0);
                    h=Hash(h,f.StepInside?1:0);h=Hash(h,f.StepPoints);h=Hash(h,f.SequenceTiles);break;
                case 6:h=Hash(h,f.Spins);break;
                case 8:h=Hash(Hash(h,f.Pickups),f.Spawned);break;
                case 9:case 10:h=Hash(h,Mathf.RoundToInt(f.MusicPoints*100));break;
            }
            h=Hash(h,Word(f.PressMove));h=Hash(h,Word(f.PressJump));h=Hash(h,Word(f.PressTurn));
            h=Hash(h,Word(f.PressCycle));h=Hash(h,Word(f.PressStep));h=Hash(h,Word(f.PressSpin));
            h=Hash(h,Word(f.PressBoost));return Hash(h,(f.Mobile?1:0)+(f.Controller?2:0));
        }
        void Lesson(TutorialFrame f,int phase)
        {
            int hash=DataHash(f,phase);
            if(lessonDirty || hash!=lessonHash || phase!=shownStage)
            {
                lessonDirty=false;lessonHash=hash;shownStage=phase;
                var d=TutorialLessons.Describe(f,phase);
                Copy(section,d.Section);Copy(kinds,d.Kinds);Copy(title,d.Title);Copy(hint,Bind(f,d.Hint));
                Copy(key,Bind(f,d.Key));Copy(verb,Bind(f,d.Verb));Copy(tip,Bind(f,d.Tip));
                Copy(goal,d.Goal);Copy(progress,d.Progress);
                string extra=phase==4?"步点 8 / 18 / 28 / 38 对应 1 至 4 级；过圈速度影响执行分。":
                    phase==5?"蓝圈和绿圈自动触发动作；圈数与过圈速度影响执行分。":
                    phase==8?"蓝色做基础动作　黄色恢复体力\n橙色短时加速　绿色转身":
                    phase==9?"落冰时计音乐性；亮区 +3，两次满分即可达标。":Bind(f,d.Support);
                Copy(auxText,Key(f,"Enter")+"  跳跃　"+TutorialLessons.JumpChoice(f)+"\n"+
                    Key(f,"E")+"  步法　"+TutorialLessons.StepChoice(f)+"\n"+
                    Key(f,"右 Ctrl")+"  旋转　"+TutorialLessons.SpinChoice(f)+"\n"+extra);
                bool hasKey=!string.IsNullOrEmpty(d.Key);
                Visible(lessonKey,hasKey);
                Top(verb.rectTransform,hasKey?136:27,178);Top(tip.rectTransform,hasKey?136:27,220);
                float width=hasKey?365:472;
                verb.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,width);
                tip.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,width);
            }
            Visible(aux,detailsOpen && !string.IsNullOrEmpty(auxText.text));
        }
        void Feedback(TutorialFrame f)
        {
            bool eventNow=!string.IsNullOrEmpty(f.Feedback);
            int kind=eventNow?f.FeedbackKind:f.MarkerKind;
            string text=eventNow?f.Feedback:f.Nearby;
            if(!eventNow && f.StepInside)text="冰刀已进圈 · 现在按 "+Key(f,"Q")+" 转身";
            bool show=!string.IsNullOrEmpty(text);
            Visible(receipt,show);if(!show)return;
            if(text.Contains("转体键"))
            {
                if(HudDisplayMode.English)
                {
                    if(text.StartsWith("这个圈滑过了",StringComparison.Ordinal))
                        text="Missed circle · Press "+ModLanguage.IceText(Key(f,"Q"))+" inside the next one";
                    else text=ModLanguage.IceText(text).Replace("press Turn","press "+ModLanguage.IceText(Key(f,"Q")));
                }
                else text=text.Replace("转体键",Key(f,"Q"));
            }
            Copy(receiptText,text);
            if(kind==drawnMarker)return;
            drawnMarker=kind;
            Visible(markerIcon,kind>0);
            Top(receiptText.rectTransform,kind>0?42:0,0);
            if(kind<=0)return;
            Color color=kind==5?Warm:kind==4?IceLettering.Coral:kind==13?new Color32(255,221,116,255):
                kind==14?new Color32(255,176,106,255):kind==2 || kind==10?new Color32(137,207,255,255):Mint;
            markerGlyph.color=color;
            Copy(markerGlyph,kind==1 || kind==13?"+":kind==4 || kind==5?"×":kind==14?"↑":kind==15?"↶":kind==3?"✦":"●");
        }
        void Records(TutorialFrame f)
        {
            int h=Hash(Hash(Hash(Hash(Hash(f.Jumps,f.Spins),f.Steps),f.Combos),f.Triples),f.Spawned);
            for(int i=0;i<6;i++)h=Hash(h,TutorialLessons.Count(f,i));
            if(!recordsDirty && h==recordHash)return;
            recordHash=h;recordsDirty=false;
            Copy(recordStats,"跳跃 "+f.Jumps+"    旋转 "+f.Spins+"    步法 "+f.Steps+"\n联跳 "+f.Combos+"    三连跳 "+f.Triples);
            string extra="阿克塞尔 A "+TutorialLessons.Count(f,0)+"　　后外点冰 T "+TutorialLessons.Count(f,1)+
                "\n后外结环 Lo "+TutorialLessons.Count(f,2)+"　　后内结环 S "+TutorialLessons.Count(f,3)+
                "\n后内点冰 F "+TutorialLessons.Count(f,4)+"　　勾手 Lz "+TutorialLessons.Count(f,5);
            if(f.Spawned>0)extra+="\n本轮投放 "+f.Spawned+" 个冰面标记";
            Copy(recordExtra,extra);
        }
        void Score(TutorialFrame f)
        {
            int points=Mathf.RoundToInt(f.Tech*100);
            float now=Time.unscaledTime;
            if(f.HasAction && f.ActionRevision!=lastRevision){lastRevision=f.ActionRevision;scoreUntil=now+4f;}
            if(shownTech!=points)
            {
                if(shownTech!=-9999999 && f.HasAction && f.ActionRevision>0)scoreUntil=Mathf.Max(scoreUntil,now+2.5f);
                shownTech=points;Copy(tech,f.Tech.ToString("0.00",ci));
            }
            bool show=detailsOpen || (f.HasAction && now<scoreUntil);
            Visible(score,show);
            if(!show)return;
            if(f.HasAction)
            {
                Copy(actName,f.ActionName);Copy(bv,f.Base);Copy(goe,f.Goe);Copy(total,f.ActionTotal);
                bool negative=!string.IsNullOrEmpty(f.Goe) && (f.Goe.StartsWith("-",StringComparison.Ordinal) || f.Goe.StartsWith("−",StringComparison.Ordinal));
                var color=negative?Warm:Soft;if(goe.color!=color)goe.color=color;
            }
            int shape=(f.HasAction?1:0)+(detailsOpen?2:0);
            if(shape!=scoreShape)
            {
                scoreShape=shape;
                Visible(lastAction,f.HasAction);Visible(details,detailsOpen);
                Top(details,0,f.HasAction?151:107);
            }
            if(detailsOpen)Records(f);
        }
        void Summary(TutorialFrame f)
        {
            int h=Hash(Hash(Hash(Hash(Hash(Hash(Mathf.RoundToInt(f.Tech*100),Mathf.RoundToInt(f.MusicPoints*100)),f.Pickups),f.Jumps),f.Spins),f.Steps),f.Combos);
            if(h==summaryHash && !string.IsNullOrEmpty(summaryTech.text))return;
            summaryHash=h;
            Copy(summaryTech,f.Tech.ToString("0.00",ci));Copy(summaryMusic,f.MusicPoints.ToString("0.##",ci));
            Copy(summaryPickups,"冰面标记    "+Mathf.Clamp(f.Pickups,0,10)+" / 10");
            Copy(summaryActions,"跳跃 "+f.Jumps+"    旋转 "+f.Spins+"    步法 "+f.Steps+"    联跳 "+f.Combos);
            Copy(summaryReceipt,f.LastMusic);
        }
        void Skill(TutorialFrame f)
        {
            bool active=f.SkillActive && !string.IsNullOrEmpty(f.SkillReadout);
            Visible(skillPanel,active);if(!active)return;
            // Preserve the central ice and the separate speed gauge, including when a music cue is visible.
            bool music=f.Stage==9;
            if(music!=skillAboveMusic)
            {
                skillAboveMusic=music;
                if(music)Dock(skillPanel,BR,-58,105);
                else Dock(skillPanel,BC,0,106);
            }
            if(cachedSkillTitle!=f.SkillTitle || cachedSkillReadout!=f.SkillReadout || cachedSkillDetail!=detailsOpen)
            {
                cachedSkillTitle=f.SkillTitle;cachedSkillReadout=f.SkillReadout;cachedSkillDetail=detailsOpen;
                Copy(skillReadout,detailsOpen && !string.IsNullOrEmpty(f.SkillTitle)?f.SkillTitle+"     "+f.SkillReadout:
                    !string.IsNullOrEmpty(f.SkillTitle)?f.SkillTitle:f.SkillReadout);
            }
        }
        string cachedSkillTitle,cachedSkillReadout;
        bool cachedSkillDetail;
        bool? lastIceEnglish;
        internal void Draw(TutorialFrame f)
        {
            if(!Root || f==null)return;
            if(lastIceEnglish!=HudDisplayMode.English)
            {
                lastIceEnglish=HudDisplayMode.English;lessonDirty=true;recordsDirty=true;scoreShape=-1;
                cachedSkillTitle=null;cachedSkillReadout=null;
            }
            Fit();
            if(f.Stage==9 && lastNativeStage==8 && f.Pickups>=10)pickupAckUntil=Time.unscaledTime+2.1f;
            if(f.Opening){lastElapsed=0;elapsedBase=0;}
            else if(lastNativeStage==8 && f.Stage==9 && f.Elapsed+.1f<lastElapsed)elapsedBase+=lastElapsed;
            if(f.Stage<8)pickupAckUntil=0;
            bool sceneChange=lastNativeStage<0 || prevOpening!=f.Opening || prevFinish!=f.Finish;
            if(sceneChange)
            {
                Opening(f.Opening,f.Finish,f.RussianSelected);
                if(!f.Opening && !f.Finish){lessonDirty=true;scoreShape=-1;}
            }
            if(f.Opening)
            {
                var en=f.RussianSelected?Soft:Mint;var ru=f.RussianSelected?Mint:Soft;
                if(enText.color!=en)enText.color=en;if(ruText.color!=ru)ruText.color=ru;
            }
            prevOpening=f.Opening;prevFinish=f.Finish;lastNativeStage=f.Stage;
            Visible(timeBox,!f.Opening && !f.Finish);
            if(f.Opening || f.Finish){if(f.Finish)Summary(f);EnsureSessionFocus(f.Opening);return;}
            var mode=HudDisplayMode.Current;
            if(appliedMode!=mode)
            {
                bool prominent=mode==IceDisplay.Prominent;
                score.localScale=Vector3.one*(prominent?1.19f:1f);
                task.localScale=Vector3.one*(prominent?1f:.94f);
                Top(receipt,62,prominent?463:444);
                appliedMode=mode;
                scoreShape=-1;recordsDirty=true;
            }
            string nextLabel=HudDisplayMode.NextLabel;
            if(previousNextLabel!=nextLabel || detailKey!=f.DetailKey || padDetailKey!=f.PadDetailKey || previousTouch!=f.Mobile)
            {
                previousNextLabel=nextLabel;previousTouch=f.Mobile;detailKey=f.DetailKey;padDetailKey=f.PadDetailKey;
                Copy(recordButtonText,HudDisplayMode.ShortcutHint(detailKey,padDetailKey,f.Mobile));
            }
            lastElapsed=f.Elapsed;
            int second=Mathf.Max(0,Mathf.FloorToInt(elapsedBase+f.Elapsed));
            if(second!=shownSecond)
            {
                shownSecond=second;Copy(clock,(second/60).ToString("00",ci)+":"+(second%60).ToString("00",ci));
            }
            int phase=f.Stage==9 && Time.unscaledTime<pickupAckUntil?8:f.Stage;
            Lesson(f,phase);Score(f);Feedback(f);
            float speed=Mathf.Clamp01(f.Speed01);
            if(Mathf.Abs(lastSpeed-speed)>.002f){lastSpeed=speed;speedFill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,293*speed);}
            bool eligible=f.DemoAvailable || f.DemoTexture;
            Visible(filmButton,eligible);
            if(!eligible && showFilm)SetFilm(false);
            if(showFilm)
            {
                if(filmImage.texture!=f.DemoTexture)filmImage.texture=f.DemoTexture;
                if(filmImage.enabled!=(bool)f.DemoTexture)filmImage.enabled=f.DemoTexture;
            }
            if(f.Stage==9)musicWindow.Draw(f.BeatTimer,null,f.BeatHint,true);
            else musicWindow.SetVisible(false);
            Skill(f);
        }
        internal void Dispose()
        {
            if(Root){Root.SetActive(false);Object.Destroy(Root);}
            if(round)Object.Destroy(round);if(corners)Object.Destroy(corners);if(iceText)Object.Destroy(iceText);
            if(feedbackInk)Object.Destroy(feedbackInk);
            Root=null;
        }
    }
}
