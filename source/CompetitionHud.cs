using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace FslVisual
{
    // Project the normal program's own counters into an edge HUD. All judging and input stay in the player.
    internal sealed class CompetitionHud : IDisposable
    {
        static readonly string[] Replaced = {"ScoreUi","Timer","selected Jump","jumps Performed","Information","Speed","COMPONENTS","Components Timer","Next Musical Jump in","AttentionUi"};
        static readonly CultureInfo Numbers = CultureInfo.InvariantCulture;
        static readonly Regex Tags = new Regex("<[^>]+>");
        static readonly Color Paper=new Color32(241,248,246,255), Mint=IceLettering.Mint;
        static readonly Vector2 TL=new Vector2(0,1), TR=Vector2.one, BL=Vector2.zero, BR=new Vector2(1,0), BC=new Vector2(.5f,0);
        readonly Dictionary<Graphic,bool> masked=new Dictionary<Graphic,bool>();
        readonly HashSet<Transform> maskRoots=new HashSet<Transform>();
        int sceneHandle=-1, lastDrawFrame=-1, lastRevision;
        float nextSearch, actionUntil;
        bool visible, failed,compact;
        IceDisplay? appliedMode;
        MusicWindow musicWindow;
        ManagerScript manager;
        RectTransform canvas, root, frame, details, fill, speedCaption, speedRail;
        Material ink;
        TutorialFrame data;
        TutorialNative.DisplayScore scores;
        TutorialNative.SkillDisplay skills;
        TMP_Text division,time,tech,action,heading,choice,group,detailLabel,stats,technical,extras,skill,rules,musicDetails,entry,resources;
        Transform noQuads,noTripleAxel;
        TMP_FontAsset font;

        internal void Refresh()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.handle!=sceneHandle){Dispose();sceneHandle=scene.handle;}
            if(failed || !scene.isLoaded || scene.name!="Skating")return;
            try
            {
                if(!manager)
                {
                    if(Time.unscaledTime<nextSearch)return;
                    nextSearch=Time.unscaledTime+.15f;
                    var m=Object.FindFirstObjectByType<ManagerScript>();
                    if(!m || !m.statsScript || !m.skater || !m.totalTechText || m.statsScript.Tutorial || m.isMultiplayer)return;
                    var c=m.totalTechText.GetComponentInParent<Canvas>(true);
                    if(!c || !SkatingInterface.ChineseFont)return;
                    manager=m;canvas=(RectTransform)c.rootCanvas.transform;font=SkatingInterface.ChineseFont;
                }
                bool single=(manager.shortProgram || manager.freeProgram) && !manager.trainingProgram && !manager.challenge &&
                    !manager.statsScript.Tutorial && !manager.statsScript.Multiplayer && !manager.isMultiplayer;
                if(!single || Active(manager.menu)){Hide();return;}
                bool regular=ResultPageReader.EventName(manager.statsScript)!=null;
                bool transition=manager.ProgramEnded || manager.paused || Active(manager.pause) || Active(manager.endScreen) ||
                    Active(manager.scoresPlease) || Active(manager.podiumUi);
                if(transition)
                {
                    if(regular)
                    {
                        // Keep playing graphics suppressed between the final pose, scores and podium.
                        // The results controller owns the result panels independently of these ice graphics.
                        if(masked.Count==0)MaskNative(true);
                        if(visible){root.gameObject.SetActive(false);visible=false;}
                    }
                    else Hide();
                    return;
                }
                // For regular free skates this is the introduction, active until gameTime reaches 2.
                if(!regular && Active(manager.scoreAfterSPOBJ)){Hide();return;}
                if(HudDisplayMode.NativeIce){Hide();return;}
                if(!root){compact=regular;Build();}
                if(!visible){root.gameObject.SetActive(true);visible=true;MaskNative(regular);nextTextUpdate=0;}
                // Native callbacks can change the phase after LateUpdate. Recheck visibility at render,
                // but handle input and sample scores only once in this frame.
                if(lastDrawFrame!=Time.frameCount){lastDrawFrame=Time.frameCount;Draw();}
            }
            catch(Exception e){Dispose();failed=true;sceneHandle=scene.handle;Debug.LogError("[FSL competition HUD] "+e);}
        }
        static bool Active(GameObject g){return g && g.activeInHierarchy;}
        static RectTransform Place(Transform p,string name,Vector2 anchor,float x,float y,float w,float h)
        {
            var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            r.SetParent(p,false);r.anchorMin=r.anchorMax=r.pivot=anchor;r.anchoredPosition=new Vector2(x,y);
            r.sizeDelta=new Vector2(w,h);return r;
        }
        TMP_Text Label(Transform p,string name,Vector2 a,float x,float y,float w,float h,int size,TextAlignmentOptions align,bool bold=false)
        {
            var t=Place(p,name,a,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
            t.font=font;t.fontSharedMaterial=ink;t.color=Paper;t.fontSize=size;t.fontStyle=bold?FontStyles.Bold:FontStyles.Normal;
            t.alignment=align;t.richText=false;t.raycastTarget=false;t.textWrappingMode=TextWrappingModes.NoWrap;
            if(name!="Free skate introduction" && name!="Music opportunity")ModLanguage.BindIce(t);
            t.overflowMode=TextOverflowModes.Ellipsis;return t;
        }
        static Image Bar(RectTransform r,Color color)
        {var i=r.gameObject.AddComponent<Image>();i.raycastTarget=false;i.color=color;return i;}
        void Build()
        {
            root=Place(canvas,"FSL Competition HUD",TL,0,0,0,0);
            root.anchorMin=Vector2.zero;root.anchorMax=Vector2.one;root.offsetMin=root.offsetMax=Vector2.zero;
            var layer=root.gameObject.AddComponent<Canvas>();layer.overrideSorting=true;layer.sortingOrder=530;
            root.gameObject.AddComponent<GraphicRaycaster>();
            frame=Place(root,"Frame",new Vector2(.5f,.5f),0,0,1920,1080);
            ink=IceLettering.Create(font);
            var left=TextAlignmentOptions.MidlineLeft;var right=TextAlignmentOptions.MidlineRight;
            Bar(Place(frame,"Event mark",TL,62,-56,27,4),Mint);
            division=Label(frame,"Program",TL,102,-35,475,46,23,left,true);
            time=Label(frame,"Elapsed",TL,62,-65,325,92,55,left,true);
            time.overflowMode=TextOverflowModes.Overflow;
            Label(frame,"Elapsed caption",TL,64,-147,320,31,20,left).text="比赛用时";
            rules=Label(frame,"Current rule",new Vector2(.5f,1),0,-39,590,53,21,TextAlignmentOptions.Center);
            noQuads=canvas.Find("Timer/noQuads");noTripleAxel=canvas.Find("Timer/no3A");
            Label(frame,"Tech caption",TR,-62,-36,465,39,22,right).text="技术累计";
            tech=Label(frame,"Technical total",TR,-62,-65,470,92,55,right,true);tech.color=Mint;
            tech.overflowMode=TextOverflowModes.Overflow;
            action=Label(frame,"Settled action",TR,-62,-148,640,37,23,right);action.color=Mint;
            heading=Label(frame,"Selection caption",BL,62,124,620,31,20,left);heading.color=IceLettering.Cyan;
            choice=Label(frame,"Current jump",BL,62,79,680,50,33,left,true);choice.color=IceLettering.Cyan;
            group=Label(frame,"Selection input",BL,62,43,690,31,20,left);
            speedRail=Place(frame,"Speed rail",BC,0,52,250,4);Bar(speedRail,new Color(.79f,.85f,.86f,.91f));
            fill=Place(speedRail,"Speed fill",BL,0,0,0,4);Bar(fill,Mint);
            var speedText=Label(frame,"Speed caption",BC,0,63,250,46,22,TextAlignmentOptions.Center);
            speedText.overflowMode=TextOverflowModes.Overflow;
            speedText.color=IceLettering.Cyan;speedText.text="速度";speedCaption=speedText.rectTransform;
            skill=Label(frame,"Skill cue",BR,-62,114,638,68,22,right);
            skill.textWrappingMode=TextWrappingModes.Normal;
            var toggle=Place(frame,"Details toggle",BR,-52,32,316,80);
            var hit=Bar(toggle,Color.clear);hit.raycastTarget=true;
            var b=toggle.gameObject.AddComponent<Button>();toggle.gameObject.tag="ignore";b.targetGraphic=hit;
            var nav=b.navigation;nav.mode=Navigation.Mode.None;b.navigation=nav;
            b.onClick.AddListener(delegate{HudDisplayMode.Cycle();if(EventSystem.current && EventSystem.current.currentSelectedGameObject==toggle.gameObject)EventSystem.current.SetSelectedGameObject(null);});
            detailLabel=Label(toggle,"Caption",BR,-10,0,300,78,20,right);
            details=Place(frame,"Details",TR,-62,-205,645,225);
            stats=Label(details,"Records",TR,0,0,625,48,22,right);stats.color=IceLettering.Cyan;
            technical=Label(details,"Judge marks",TR,0,-50,625,48,22,right);technical.color=Mint;
            extras=Label(details,"Selections",TR,0,-102,625,86,21,right);
            musicDetails=Label(details,"Music opportunity",TR,0,-190,625,78,21,right);
            if(compact)
            {
                foreach(RectTransform child in frame)
                {
                    if(child==details){child.anchoredPosition=new Vector2(-48,-145);continue;}
                    if(child==toggle){child.anchoredPosition=new Vector2(-33,16);continue;}
                    child.anchoredPosition*=.76f;child.localScale=Vector3.one*.76f;
                }
                entry=Label(frame,"Free skate introduction",TL,285,-52,860,40,21,left);
                resources=Label(details,"Resources",TR,0,-272,625,57,21,right);
            }
            musicWindow=new MusicWindow(frame,font,ink);
            data=new TutorialFrame();scores=new TutorialNative.DisplayScore();skills=new TutorialNative.SkillDisplay();
        }

        void ApplyMode(IceDisplay mode)
        {
            if(appliedMode==mode)return;
            appliedMode=mode;
            details.gameObject.SetActive(mode!=IceDisplay.Compact);
            bool prominent=mode==IceDisplay.Prominent;
            speedRail.localScale=speedCaption.localScale=Vector3.one*(prominent?1.05f:compact?.85f:1f);
            speedRail.anchoredPosition=new Vector2(0,prominent?52:compact?39:52);
            speedCaption.anchoredPosition=new Vector2(0,prominent?63:compact?48:63);
            // The core readouts stay anchored at the edges; the music rail sits above the lower third.
            float scale=compact && !prominent ? .76f : 1f;
            foreach(var label in new[]{division,time,tech,action,heading,choice,group})
                label.rectTransform.localScale=Vector3.one*scale;
            if(compact)
            {
                time.rectTransform.anchoredPosition=new Vector2(62,-65)*scale;
                tech.rectTransform.anchoredPosition=new Vector2(-62,-65)*scale;
                action.rectTransform.anchoredPosition=new Vector2(-62,-148)*scale;
                heading.rectTransform.anchoredPosition=new Vector2(62,124)*scale;
                choice.rectTransform.anchoredPosition=new Vector2(62,79)*scale;
                group.rectTransform.anchoredPosition=new Vector2(62,43)*scale;
                foreach(string name in new[]{"Tech caption","Elapsed caption"})
                {
                    var t=frame.Find(name) as RectTransform;
                    t.localScale=Vector3.one*scale;
                    t.anchoredPosition=(name=="Tech caption"?new Vector2(-62,-36):new Vector2(64,-147))*scale;
                }
            }
            details.localScale=Vector3.one*(prominent?1.13f:1f);
            details.anchoredPosition=compact && !prominent?new Vector2(-48,-145):new Vector2(-62,-205);
            detailLabel.fontStyle=prominent?FontStyles.Bold:FontStyles.Normal;
            nextTextUpdate=0;
        }
        void Suppress(Transform target)
        {
            if(!target || !maskRoots.Add(target))return;
            foreach(var g in target.GetComponentsInChildren<Graphic>(true))SuppressGraphic(g);
        }
        void SuppressGraphic(Graphic g){if(g && !masked.ContainsKey(g)){masked[g]=g.enabled;g.enabled=false;}}
        void MaskNative(bool regular)
        {
            foreach(string name in Replaced)Suppress(canvas.Find(name));
            if(regular)
            {
                if(manager.scoreAfterSPOBJ)Suppress(manager.scoreAfterSPOBJ.transform);
                Suppress(canvas.Find("Energy"));Suppress(canvas.Find("Distance"));
            }
            if(manager.musicText)Suppress(manager.musicText.transform);
            var s=manager.skater;var q=s.stepSequence;
            if(q && q.stepSequenceUi)
            {
                var dial=q.stepSequenceUi.transform;
                SuppressGraphic(dial.GetComponent<Graphic>());
                foreach(var n in new[]{"Points","Timer","TimerCircle","Circle Text","Below Text"})Suppress(dial.Find(n));
            }
            if(s.SpinUi)
            {
                var dial=s.SpinUi.transform;SuppressGraphic(dial.GetComponent<Graphic>());
                foreach(var n in new[]{"SpinPoints","TimerCircle","Title"})Suppress(dial.Find(n));
            }
        }
        static void Write(TMP_Text t,string v){if(t.text!=v)t.text=v;}
        static string Clean(TMP_Text source)
        {
            if(!source || string.IsNullOrEmpty(source.text))return "";
            var s=source.textPreprocessor!=null?source.textPreprocessor.PreprocessText(source.text):source.text;
            return s.IndexOf('<')>=0?Tags.Replace(s,"").Trim():s.Trim();
        }
        float nextTextUpdate;
        void Draw()
        {
            var size=root.rect.size;float scale=Mathf.Min(size.x/1920f,size.y/1080f);
            if(scale<=0)return;
            frame.localScale=Vector3.one*scale;frame.sizeDelta=size/scale;
            var s=manager.skater;var c=manager.componentsScript;var config=s.customControls;
            var key=TutorialNative.RecordKey(config);
            bool mobile=manager.statsScript.Mobile;
            var padKey=!mobile && manager.controllerConnected?TutorialNative.RecordKey(config,true):KeyCode.None;
            var mode=HudDisplayMode.Current;
            ApplyMode(mode);
            bool expanded=mode!=IceDisplay.Compact;
            data.JumpKinds[0]=manager.totalAxel;data.JumpKinds[1]=manager.totalToeLoop;data.JumpKinds[2]=manager.totalLoop;
            data.JumpKinds[3]=manager.totalSalchow;data.JumpKinds[4]=manager.totalFlip;data.JumpKinds[5]=manager.totalLutz;
            scores.Read(s,data);skills.Read(s,data);
            if(lastRevision!=data.ActionRevision){lastRevision=data.ActionRevision;actionUntil=Time.unscaledTime+4;}
            float speed=s.speed!=null && s.speed.Length>0 && s.speed[0]?s.speed[0].fillAmount:Mathf.Clamp01(s.currentVelocity/14f);
            fill.sizeDelta=new Vector2(250*Mathf.Clamp01(speed),4);
            if(Time.unscaledTime<nextTextUpdate)return;
            nextTextUpdate=Time.unscaledTime+.055f;
            string meet=ResultPageReader.EventName(manager.statsScript)??"单人比赛";
            Write(division,meet+"　/　"+(manager.freeProgram?"自由滑":"短节目"));
            int second=Mathf.Max(0,Mathf.FloorToInt(manager.gameTime));
            Write(time,(second/60).ToString("00")+":"+(second%60).ToString("00"));
            Write(tech,manager.totalTechScore.ToString("0.00",Numbers));
            Write(action,data.HasAction && (expanded || Time.unscaledTime<actionUntil)?data.ActionName+"　·　本次 "+data.ActionTotal:"");
            int g=Mathf.Clamp(s.jumpNr,1,3);
            bool declared=manager.jumpDeclaration && s.comboTime<=0 && !string.IsNullOrEmpty(manager.NextJump);
            string posture=s.isRotationReversed?"倒滑":"前滑";
            Write(heading,(declared?"申报的下一跳":"当前跳跃")+"　/　"+posture);
            string selected=Clean(s.currentJump);
            if(declared)selected=DeclaredName(manager.NextJump,selected);
            if(string.IsNullOrEmpty(selected) || selected=="跳跃" || selected=="Jump")
                selected=s.isRotationReversed?(g==1?"后外点冰 · 后外结环":g==2?"后内结环 · 后内点冰":"勾手跳"):"阿克塞尔跳";
            Write(choice,selected);
            string tab=mobile?"切换键":manager.controllerConnected?"B":config?config.GetKeyDisplayName(config.tabKey):"Tab";
            Write(group,compact && !expanded?"":declared?"按赛前跳跃计划自动选择":s.isRotationReversed?"第 "+g+" 组　　 "+tab+" 切换":"冰上转身后可选倒滑跳跃组");
            if(entry)
            {
                bool showEntry=manager.freeProgram && Active(manager.scoreAfterSPOBJ);
                string line="";
                if(showEntry)
                {
                    float previous=manager.statsScript.manGame?manager.shortProgramScore:manager.shortProgramScoreWomen;
                    line=manager.statsScript.playerName+ModLanguage.IcePick("　·　短节目 ","  ·  Short program ")+previous.ToString("0.00",Numbers);
                    if(manager.competitionScript)line+=ModLanguage.IcePick("　·　追平榜首需 ","  ·  To tie for first ")+manager.competitionScript.for1st.ToString("0.00",Numbers);
                }
                Write(entry,line);
            }
            string rule=Active(s.zayak)?"跳跃重复限制":Active(manager.secondhalf)?"后半程 · 跳跃加分":"";
            if(noQuads && noQuads.gameObject.activeInHierarchy)rule+="　"+Clean(noQuads.GetComponent<TMP_Text>());
            if(noTripleAxel && noTripleAxel.gameObject.activeInHierarchy)rule+="　"+Clean(noTripleAxel.GetComponent<TMP_Text>());
            Write(rules,rule.Trim());
            Write(detailLabel,HudDisplayMode.ShortcutHint(key,padKey,mobile));
            if(expanded)
            {
                Write(stats,"跳跃 "+s.TotalJumps+" / "+manager.maxJumps+"　　旋转 "+s.TotalSpins+" / "+manager.maxSpins+"　　步法 "+s.TotalStepChoreo+" / "+manager.maxStepChoreo);
                Write(technical,(data.HasAction?"基础 "+data.Base+"　执行 "+data.Goe+"　　":"")+"领先技术分 "+Clean(manager.totalLeader));
                string objects=c && c.numberOfPrefabsToSpawn>0?"　　拾取 "+c.ComponentsNumberCollected+" / "+c.numberOfPrefabsToSpawn:"";
                Write(extras,Clean(s.currentStepChoreo)+"　·　"+Clean(s.currentSpin)+"\n联跳 "+manager.totalCombination+objects);
                string song=Clean(manager.musicText);
                if(song.Trim('-','—',' ').Length==0)song="";
                Write(musicDetails,song);
                if(resources)
                {
                    string stamina=s.maxEnergy>0?"体力 "+Mathf.RoundToInt(100*Mathf.Clamp01(s.Energy/s.maxEnergy))+"%":"";
                    string composition=c && c.componentsTimerText?Clean(c.componentsTimerText).Replace("\n"," ").Trim():"";
                    Write(resources,composition==""?stamina:stamina+"　　"+composition);
                }
            }
            string countdown=manager.countdownText && manager.countdownText.gameObject.activeInHierarchy?manager.countdownText.text:null;
            musicWindow.Draw(c?c.musicPointsTimer:0,countdown,c && Active(c.attentionUi)?Clean(c.attentionText):"",false);
            Write(skill,data.SkillActive?data.SkillTitle+(expanded?"　"+data.SkillReadout:""):"");
        }
        static string DeclaredName(string value,string shown)
        {
            switch(value)
            {
                case "Axel":return "阿克塞尔跳";
                case "Toeloop":case "ToeLoop":return "后外点冰跳";
                case "Loop":return "后外结环跳";
                case "Salchow":return "后内结环跳";
                case "Flip":return "后内点冰跳";
                case "Lutz":return "勾手跳";
                default:return shown;
            }
        }
        void Hide()
        {
            if(!visible && masked.Count==0)return;
            if(root)root.gameObject.SetActive(false);
            foreach(var row in masked)if(row.Key)row.Key.enabled=row.Value;
            masked.Clear();maskRoots.Clear();visible=false;
        }
        internal void Dispose()
        {
            Hide();if(root)Object.Destroy(root.gameObject);if(ink)Object.Destroy(ink);
            manager=null;root=null;entry=null;resources=null;ink=null;sceneHandle=-1;lastDrawFrame=-1;failed=false;nextSearch=0;
            lastRevision=0;actionUntil=0;nextTextUpdate=0;appliedMode=null;musicWindow=null;
        }
        void IDisposable.Dispose(){Dispose();}
    }
}
