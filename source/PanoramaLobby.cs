using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

namespace FslVisual
{
    // Presentation and interaction live in their own canvas; all gameplay transitions
    // go through the original, enabled Unity buttons and their normal handlers.
    public sealed partial class PanoramaLobby : MonoBehaviour
    {
        enum Page { Home, Groups, Programs, More, Prix, Cups, Options, Events, Rules, RuleDetail, Platform, Native }
        Page page;
        bool running, regional, focused;
        int sceneHandle=-1;
        float scanAt, blend;
        string root;
        Canvas source;
        sealed class HiddenTree
        {
            internal CanvasGroup group;
            internal bool added,blocks,hidden;
            internal float alpha;
        }
        readonly List<HiddenTree> hiddenTrees=new List<HiddenTree>();
        GameObject ui, nativeBack, chrome, interactions, homeNumbers, drawerNumbers, extras;
        RectTransform composition;
        RawImage homePlate,drawerPlate;
        Texture2D homeArt,entryArt,regionArt,skateGlyph;
        Texture2D homeZh,entryZh,regionZh,homeEn,entryEn,regionEn;
        RawImage railArt,railPatch;
        TMP_FontAsset face;
        Transform model;
        Camera view;
        Vector3 modelPosition,modelScale;
        bool posed;
        readonly Dictionary<string,Button> targets = new Dictionary<string,Button>();
        readonly List<GameObject> mainModals=new List<GameObject>();
        TMP_InputField playerName;
        TMP_Text xp,keys,tournament;
        TMP_Text currentName,currentXp,currentKeys,homeGroup,groupNumber,weekDate;
        GameObject confirmCover,auxPanel;
        TMP_Text firstState,secondState,confirmText;
        StatsScript lobbyStats;
        Button accept,backAction,primaryAction;

        public void Initialize(string pluginRoot)
        {
            root=pluginRoot;
            face=SkatingInterface.ChineseFont;
            if(!face) throw new InvalidOperationException("Chinese UI font unavailable");
            homeZh=LoadPlate("lobby-home.png");entryZh=LoadPlate("lobby-drawer.png");regionZh=LoadPlate("lobby-drawer-regional.png");
            ApplyLanguage();
            ModLanguage.Changed+=ApplyLanguage;
            running=true;Canvas.preWillRenderCanvases+=BeforeRender;
        }
        void ApplyLanguage()
        {
            if(ModLanguage.English && !homeEn)
            {
                homeEn=LoadPlate("lobby-home-en.png");entryEn=LoadPlate("lobby-drawer-en.png");regionEn=LoadPlate("lobby-drawer-regional-en.png");
            }
            homeArt=ModLanguage.English?homeEn:homeZh;
            entryArt=ModLanguage.English?entryEn:entryZh;
            regionArt=ModLanguage.English?regionEn:regionZh;
            if(homePlate)homePlate.texture=homeArt;
            if(drawerPlate)drawerPlate.texture=regional?regionArt:entryArt;
            if(railArt)railArt.texture=homeArt;
            if(railPatch)railPatch.texture=homeArt;
            focused=false;scanAt=0;
        }
        Texture2D LoadPlate(string file)
        {
            string path=Path.Combine(root,"panorama_assets",file);
            if(!File.Exists(path))path=Path.Combine(root,file);
            var image=new Texture2D(2,2,TextureFormat.RGBA32,false);
            if(!ImageConversion.LoadImage(image,File.ReadAllBytes(path),true)){Destroy(image);throw new InvalidDataException(file);}
            image.name="FSL "+file;image.wrapMode=TextureWrapMode.Clamp;image.filterMode=FilterMode.Bilinear;
            return image;
        }
        public void SetEnabled(bool value){running=value && face && homeArt && entryArt && regionArt;if(!running)ResetScene();}
        void OnDestroy(){ModLanguage.Changed-=ApplyLanguage;Canvas.preWillRenderCanvases-=BeforeRender;ResetScene();foreach(var texture in new[]{homeZh,entryZh,regionZh,homeEn,entryEn,regionEn})if(texture)Destroy(texture);if(skateGlyph)Destroy(skateGlyph);}
        void ResetScene()
        {
            ReleaseShell();
            if(ui){ui.SetActive(false);Destroy(ui);}
            ui=null;source=null;model=null;view=null;sceneHandle=-1;
            targets.Clear();mainModals.Clear();scanAt=0;
        }
        void LateUpdate()
        {
            if(!running)return;
            try{Tick();}catch(Exception ex){Debug.LogError("[FSL Panorama] Menu fallback: "+ex);running=false;ResetScene();}
        }
        void Tick()
        {
            Scene scene=SceneManager.GetActiveScene();
            if(!scene.isLoaded || scene.buildIndex!=0){if(ui || source)ResetScene();return;}
            if(scene.handle!=sceneHandle || !source || !ui)
            {
                ResetScene();
                var play=GameObject.Find("Canvas/Play menu");
                if(!play)return;
                source=play.transform.parent.GetComponent<Canvas>();
                if(!source)return;
                sceneHandle=scene.handle;
                FindTargets();Build();
                page=Page.Home;regional=false;focused=false;blend=0;BindShell();
                Debug.Log("[FSL Panorama] Native menu bound. Buttons: "+targets.Count);
            }
            Present();
            if(!ui || loadingNow)return;
            if(page==Page.Native){NativeKeys();return;}
            bool drawer=page==Page.Groups;
            blend=Mathf.MoveTowards(blend,drawer?1:0,Time.unscaledDeltaTime*4.8f);
            homePlate.color=new Color(1,1,1,1-blend);drawerPlate.color=new Color(1,1,1,blend);
            homePlate.gameObject.SetActive(blend<1);drawerPlate.gameObject.SetActive(blend>0);
            homeNumbers.SetActive(!drawer);drawerNumbers.SetActive(drawer);
            if(!focused){ShowControls();focused=true;}
            if(Time.unscaledTime>=scanAt){scanAt=Time.unscaledTime+.25f;RefreshValues();}
            if(!EventSystem.current)return;
            GameObject selected=EventSystem.current.currentSelectedGameObject;
            if(!selected || !selected.activeInHierarchy || !selected.transform.IsChildOf(ui.transform))
                FocusDefault();
            if((Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.JoystickButton1)) && page!=Page.Home)
                Go(ParentPage());
        }
        void Pose(bool place)
        {
            if(place && model && view && !posed)
            {
                modelPosition=model.position;modelScale=model.localScale;
                float depth=Vector3.Dot(modelPosition-view.transform.position,view.transform.forward);
                if(depth<=0)return;
                float height=view.orthographic?2*view.orthographicSize:2f*depth*Mathf.Tan(view.fieldOfView*.00872664626f);
                model.position=modelPosition-view.transform.right*(.12f*height*view.aspect)+(view.transform.rotation*Vector3.up)*(.047f*height);
                model.localScale=modelScale*1.14f;posed=true;
            }
            else if(!place && posed){if(model){model.position=modelPosition;model.localScale=modelScale;}posed=false;}
        }
        void Go(Page target)
        {
            if(page==target && target!=Page.Native)return;
            page=target;focused=false;scanAt=0;
            Debug.Log("[FSL Panorama] "+target.ToString());
        }
        Page ParentPage()
        {
            if(page==Page.RuleDetail)return Page.Rules;
            if(page==Page.Rules)return Page.Events;
            if(page==Page.Platform)return Page.Options;
            if(page==Page.Prix || page==Page.Cups || page==Page.Events)return Page.Groups;
            return page==Page.Options?Page.More:Page.Home;
        }
        void RestoreThenPress(Button target)
        {
            if(!CanUse(target))return;
            Debug.Log("[FSL Panorama] Native action "+target.name+" / "+target.transform.parent.name);
            Press(target);
            if(source && ui)Present();
        }
        static void Press(Button target)
        {
            target.OnPointerClick(new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left});
        }
        void FindTargets()
        {
            if(PlayerPrefs.GetString("selected_language","en")!="en")
            {
                var language=UnityEngine.Object.FindFirstObjectByType<LanguageChanger>();
                if(language)language.SetLanguage("en");
            }
            GameObject preview=GameObject.Find("model"),camera=GameObject.Find("Main Camera");
            model=preview?preview.transform:null;view=camera?camera.GetComponent<Camera>():null;
            foreach(Button b in source.GetComponentsInChildren<Button>(true))
            {
                string path=PathTo(b.transform);
                targets[path]=b;
                // This build's Tournament objects share a name. The first is an inactive
                // legacy season shortcut. The live weekly championship runs openMultiplayer.
                if(path=="Tournament" && b.gameObject.activeSelf)targets["weekly"]=b;
                if(path=="Play menu/GrandPri/Play")targets["changeSceneGrandPri"+b.transform.GetSiblingIndex()]=b;
                if(path=="Credits" && !targets.ContainsKey("creditsButton"))targets["creditsButton"]=b;
            }
            targets["single"]=Target("Play menu/Play");
            var store=UnityEngine.Object.FindFirstObjectByType<shop>();
            lobbyStats=store?store.statsScript:null;
            playerName=source.transform.Find("name")?.GetComponent<TMP_InputField>();
            xp=ReadText("Play menu/LeftTop/Money");keys=ReadText("Chest/Image (1)/keyText");
            var eventButton=Target("weekly");if(eventButton)tournament=eventButton.GetComponentInChildren<TMP_Text>();
            string[] modalNames={"loading","LoadingScreen","NewUpadte","CharacterUi","RinkUi","Music Menu","SpinsUi","PosesUi","StepChoreo","Components Ui","RecordsUI","CoachesUI","Challenges Ui ","Are you sure?","MegaCup","BlindCup","TradeUI","ChestUI","Cloud","MultiplayerUI","How To Play? UI","XP RECOVEREDUI","ResetXpUi","Rate ME","Rate ME Steam","DeleteMedals","DeleteMedalConfirm","SuperCupUi","MysteryCup","TutorialBookUi","backup","ContestUI","TripleXP"};
            foreach(Transform t in source.transform)
            {
                if((Array.IndexOf(modalNames,t.name)>=0 || t.name=="Credits") && !t.GetComponent<Button>())mainModals.Add(t.gameObject);
            }
        }
        string PathTo(Transform current)
        {
            string p=current.name;
            while(current.parent && current.parent!=source.transform){current=current.parent;p=current.name+"/"+p;}
            return p;
        }
        TMP_Text ReadText(string path){var t=source.transform.Find(path);return t?t.GetComponent<TMP_Text>():null;}
        Button Target(string key){Button b;return targets.TryGetValue(key,out b)?b:null;}
        static bool CanUse(Button b){return b && b.isActiveAndEnabled && b.IsInteractable();}
        Button Division(bool region){return Target(region?"Play menu/Local/Play":"Play menu/begginers/Play");}
        static readonly Regex Number=new Regex(@"[\d]+(?:[ ,.]\d{3})*");
        static readonly Regex DateLabel=new Regex(@"(?:\d{4}年)?(\d{1,2}月\d{1,2}日)\s*(星期.)?");
        static string Numeric(TMP_Text text)
        {
            if(!text)return "0";
            var match=Number.Match(Regex.Replace(text.text??"","<[^>]+>",""));
            return match.Success?match.Value:"0";
        }
        static readonly CultureInfo Chinese=CultureInfo.GetCultureInfo("zh-CN");
        static readonly Regex ChineseCalendar = new Regex(@"星期[一二三四五六日天],?\s*(\d{1,2})\s*([一二三四五六七八九十]+月)\s*(\d{4})");
        static readonly string[] Months = {"","一月","二月","三月","四月","五月","六月","七月","八月","九月","十月","十一月","十二月"};
        string EventDate()
        {
            if(!tournament)return "";
            string val=tournament.text??"";
            string shown=tournament.textPreprocessor!=null?tournament.textPreprocessor.PreprocessText(val):val;
            var m=DateLabel.Match(shown);
            if(!ModLanguage.English && m.Success)return m.Groups[1].Value+"  "+m.Groups[2].Value;
            DateTime date;
            val=Regex.Replace(Regex.Replace(val,"<[^>]+>",""),"TOURNAMENT","",RegexOptions.IgnoreCase).Trim();
            var chineseDate=ChineseCalendar.Match(val);
            if(chineseDate.Success)
            {
                int year,day,month=Array.IndexOf(Months,chineseDate.Groups[2].Value);
                if(month>0 && int.TryParse(chineseDate.Groups[3].Value,out year) && year>=1 && year<=9999 &&
                   int.TryParse(chineseDate.Groups[1].Value,out day) && day>=1 && day<=DateTime.DaysInMonth(year,month))
                {
                    date=new DateTime(year,month,day);
                    return ModLanguage.English?date.ToString("ddd, MMM d",CultureInfo.InvariantCulture):date.ToString("M月d日  dddd",Chinese);
                }
            }
            if(DateTime.TryParse(val,CultureInfo.InvariantCulture,DateTimeStyles.AllowWhiteSpaces,out date) ||
               DateTime.TryParse(val,Chinese,DateTimeStyles.AllowWhiteSpaces,out date))
                return ModLanguage.English?date.ToString("ddd, MMM d",CultureInfo.InvariantCulture):date.ToString("M月d日  dddd",Chinese);
            return val.Length<=24?val:"";
        }
        void RefreshValues()
        {
            string name=playerName?playerName.text:"Player";
            currentName.text=String.IsNullOrWhiteSpace(name)?"Player":name;
            currentXp.text=Numeric(xp);currentKeys.text=Numeric(keys);weekDate.text=EventDate();
            string group=regional?"地区组":"入门组";homeGroup.text=group;groupNumber.text=group;
            drawerPlate.texture=regional?regionArt:entryArt;
            if(page!=Page.Groups)return;
            bool open=CanUse(Division(regional)),begin=CanUse(Division(false)),local=CanUse(Division(true));
            bool lessonDue=lobbyStats && !lobbyStats.TutorialFinished;
            bool free=lobbyStats && (lobbyStats.manGame?lobbyStats.shortProgramFinished:lobbyStats.shortProgramFinishedWomen);
            bool tutorial=!open && !regional && lessonDue && CanUse(Target("Play menu/Tutorial"));
            string available=free?"待赛 · 自由滑":"可参赛 · 短节目";
            firstState.text=begin?available:lessonDue?"先完成冰上教学":"请先完成当前赛事";
            secondState.text=local?available:free?"请先完成当前赛事":"入门组夺冠解锁";
            confirmCover.GetComponent<Image>().color=open||tutorial?Aqua:new Color32(146,165,166,255);
            confirmText.text=open?"进入赛前准备":tutorial?"开始冰上教学":"当前组别未开放";
            accept.interactable=open||tutorial;
        }
        void Confirm()
        {
            Button b=Division(regional);
            if(CanUse(b))RestoreThenPress(b);
            else if(!regional && lobbyStats && !lobbyStats.TutorialFinished && CanUse(Target("Play menu/Tutorial")))RestoreThenPress(Target("Play menu/Tutorial"));
        }
    }
}
