using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

namespace FslVisual
{
    public sealed partial class PanoramaLobby
    {
        static readonly Color Ink=new Color32(14,39,54,248),Paper=new Color32(236,244,243,255),Aqua=new Color32(179,233,216,255);
        RectTransform Box(Transform parent,string name,float x,float y,float w,float h)
        {
            var go=new GameObject(name,typeof(RectTransform));
            var rect=(RectTransform)go.transform;rect.SetParent(parent,false);
            rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);
            rect.sizeDelta=new Vector2(w,h);rect.anchoredPosition=new Vector2(x,-y);
            return rect;
        }
        GameObject Full(Transform parent,string name){return Box(parent,name,0,0,1920,1080).gameObject;}
        Image Fill(Transform parent,string name,float x,float y,float w,float h,Color color)
        {
            var im=Box(parent,name,x,y,w,h).gameObject.AddComponent<Image>();
            im.color=color;im.raycastTarget=false;return im;
        }
        TMP_Text Copy(Transform parent,string name,string text,float x,float y,float w,float h,int fontSize,TextAnchor alignment,Color color)
        {
            var label=Box(parent,name,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
            label.font=face;label.fontSize=fontSize;label.alignment=alignment==TextAnchor.MiddleRight?TextAlignmentOptions.MidlineRight:alignment==TextAnchor.MiddleCenter?TextAlignmentOptions.Midline:TextAlignmentOptions.MidlineLeft;
            label.raycastTarget=false;label.richText=false;
            label.textWrappingMode=TextWrappingModes.NoWrap;label.overflowMode=TextOverflowModes.Ellipsis;
            label.enableAutoSizing=true;label.fontSizeMin=Mathf.Max(12,fontSize-8);label.fontSizeMax=fontSize;
            label.color=color;if(name!="Profile name" && name!="Language choice")ModLanguage.Bind(label);label.text=text;return label;
        }
        RawImage Plate(Transform parent,string name,Texture2D texture)
        {
            var image=Full(parent,name).AddComponent<RawImage>();image.texture=texture;image.raycastTarget=false;return image;
        }
        Button Hit(Transform parent,string name,float x,float y,float w,float h,Action action)
        {
            var rect=Box(parent,name,x,y,w,h);
            // Configure the overlay before Selectable.OnEnable seeds its first renderer color.
            rect.gameObject.SetActive(false);
            var im=rect.gameObject.AddComponent<Image>();
            var b=rect.gameObject.AddComponent<Button>();b.targetGraphic=im;
            var colors=b.colors;
            colors.normalColor=new Color(1,1,1,0);colors.highlightedColor=new Color(.67f,.95f,.91f,.12f);
            colors.selectedColor=new Color(.75f,1,.94f,.08f);colors.pressedColor=new Color(.66f,.94f,.84f,.28f);colors.disabledColor=new Color(1,1,1,0);
            colors.fadeDuration=.07f;b.colors=colors;
            if(action!=null)b.onClick.AddListener(delegate{action();});
            im.canvasRenderer.SetColor(colors.normalColor);
            rect.gameObject.SetActive(true);
            return b;
        }
        void Build()
        {
            ui=new GameObject("FSL Panorama Lobby",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster));
            var container=(RectTransform)ui.transform;container.SetParent(source.transform,false);
            container.anchorMin=Vector2.zero;container.anchorMax=Vector2.one;container.pivot=new Vector2(.5f,.5f);
            container.anchoredPosition=Vector2.zero;container.sizeDelta=Vector2.zero;
            var canvas=ui.GetComponent<Canvas>();canvas.overrideSorting=true;canvas.sortingOrder=500;
            composition=Box(ui.transform,"Composition",0,0,1920,1080);
            composition.anchorMin=composition.anchorMax=composition.pivot=new Vector2(.5f,.5f);
            chrome=Full(composition,"Chrome");
            homePlate=Plate(chrome.transform,"Home plate",homeArt);drawerPlate=Plate(chrome.transform,"Event plate",entryArt);
            drawerPlate.color=new Color(1,1,1,0);drawerPlate.gameObject.SetActive(false);
            homeNumbers=Full(chrome.transform,"Home data");drawerNumbers=Full(chrome.transform,"Event data");
            currentName=Copy(chrome.transform,"Profile name","",1667,57,185,45,32,TextAnchor.MiddleRight,Paper);
            currentXp=Copy(chrome.transform,"Experience","",1670,96,93,30,19,TextAnchor.MiddleRight,Paper);
            currentKeys=Copy(chrome.transform,"Keys","",1822,96,30,30,19,TextAnchor.MiddleRight,Paper);
            homeGroup=Copy(homeNumbers.transform,"Current division","",342,703,210,41,23,TextAnchor.MiddleLeft,Paper);
            weekDate=Copy(homeNumbers.transform,"Tournament date","",399,924,175,31,18,TextAnchor.MiddleLeft,Paper);
            groupNumber=Copy(drawerNumbers.transform,"Selected division","",244,918,220,43,23,TextAnchor.MiddleLeft,Paper);
            firstState=DivisionState(drawerNumbers.transform,209);
            secondState=DivisionState(drawerNumbers.transform,602);
            Fill(drawerNumbers.transform,"Other competitions background",184,696,795,159,new Color32(20,45,59,255));
            Copy(drawerNumbers.transform,"Other competitions label","其他赛事",194,699,130,32,18,TextAnchor.MiddleLeft,new Color32(180,204,208,255));
            Copy(drawerNumbers.transform,"Grand Prix link","大奖赛赛季  ›",194,738,195,45,23,TextAnchor.MiddleLeft,Paper);
            Copy(drawerNumbers.transform,"Cup link","锦标赛与杯赛  ›",415,738,230,45,23,TextAnchor.MiddleLeft,Paper);
            TutorialLink(drawerNumbers.transform,194,807);
            TutorialLink(homeNumbers.transform,185,591);
            confirmCover=Fill(drawerNumbers.transform,"Unavailable action",731,907,233,65,new Color32(147,183,178,255)).gameObject;
            confirmText=Copy(confirmCover.transform,"Action text","",0,0,233,65,26,TextAnchor.MiddleCenter,Ink);
            interactions=Full(chrome.transform,"Controls");extras=Full(chrome.transform,"Auxiliary");
            BuildNativeRail();
            BuildSectionIndicator();
            nativeBack.SetActive(false);chrome.SetActive(false);
        }
        TMP_Text DivisionState(Transform parent,float x)
        {
            return Copy(parent,"Division status", "",x,443,298,34,19,TextAnchor.MiddleLeft,Aqua);
        }
        void TutorialLink(Transform parent,float x,float y)
        {
            Fill(parent,"Lesson shortcut",x,y,219,56,new Color32(27,57,70,251));
            Fill(parent,"Lesson accent",x,y+13,3,30,Aqua);
            Copy(parent,"Lesson shortcut label","冰上教学   ›",x+19,y,190,56,24,TextAnchor.MiddleLeft,Paper);
        }
        static void Clear(Transform root)
        {
            for(int i=root.childCount-1;i>=0;i--){var go=root.GetChild(i).gameObject;go.SetActive(false);UnityEngine.Object.Destroy(go);}
        }
        void FocusDefault()
        {
            if(EventSystem.current && primaryAction && primaryAction.isActiveAndEnabled && primaryAction.interactable)
                EventSystem.current.SetSelectedGameObject(primaryAction.gameObject);
        }
        void WireNavigation()
        {
            // Native controls are still active so their availability and labels continue
            // to update. Limit focus navigation to the controls on the visible mod page.
            var visible=new List<Button>();
            foreach(Button b in chrome.GetComponentsInChildren<Button>(false))
                if(b.IsActive() && b.IsInteractable())visible.Add(b);
            foreach(var b in visible)
            {
                var n=b.navigation;n.mode=Navigation.Mode.Explicit;
                n.selectOnLeft=NextButton(b,visible,Vector2.left);n.selectOnRight=NextButton(b,visible,Vector2.right);
                n.selectOnUp=NextButton(b,visible,Vector2.up);n.selectOnDown=NextButton(b,visible,Vector2.down);b.navigation=n;
            }
        }
        static Button NextButton(Button from,List<Button> buttons,Vector2 direction)
        {
            var rect=(RectTransform)from.transform;
            var center=rect.TransformPoint(rect.rect.center);
            Button best=null;float shortest=1e12f;
            foreach(var candidate in buttons)
            {
                if(candidate==from)continue;
                var other=(RectTransform)candidate.transform;
                Vector2 delta=other.TransformPoint(other.rect.center)-center;
                float along=Vector2.Dot(delta,direction);if(along<=1)continue;
                float off=Mathf.Abs(delta.x*direction.y-delta.y*direction.x);
                if(off>along*1.5f)continue;
                float cost=along+off*2.8f;
                if(cost<shortest){shortest=cost;best=candidate;}
            }
            return best;
        }
        void ShowControls()
        {
            Clear(interactions.transform);Clear(extras.transform);primaryAction=null;
            var nav=interactions.transform;
            Hit(nav,"Rail Skate",0,223,106,92,()=>Go(page==Page.Groups?Page.Home:Page.Groups));
            Hit(nav,"Rail Athlete",0,322,106,92,()=>RestoreThenPress(Target("TopMenu/Character")));
            Hit(nav,"Rail Program",0,421,106,92,()=>Go(Page.Programs));
            Hit(nav,"Rail Rink",0,520,106,92,()=>RestoreThenPress(Target("TopMenu/RINK")));
            Hit(nav,"Rail Records",0,619,106,92,()=>RestoreThenPress(Target("TopMenu/Records")));
            Hit(nav,"Rail More",0,924,106,65,()=>Go(Page.More));
            Hit(nav,"Rail Exit",0,989,106,65,()=>RestoreThenPress(Target("Play menu/Quit Game")));
            Hit(nav,"Profile",1677,51,197,85,()=>Go(Page.More));
            if(page==Page.Home || page==Page.Groups || page==Page.More || page==Page.Options)
            {
                Fill(nav,"Language background",1454,52,202,57,new Color32(18,46,58,230));
                Copy(nav,"Language choice",ModLanguage.SupportsChinese?ModLanguage.Pick("English  ›","中文  ›"):"Chinese font needed",1462,52,186,57,24,TextAnchor.MiddleCenter,Paper);
                var toggle=Hit(nav,"Interface language",1454,52,202,57,()=>ModLanguage.SetEnglish(!ModLanguage.English));
                toggle.interactable=ModLanguage.SupportsChinese;
            }
            if(page==Page.Home)
            {
                primaryAction=Hit(nav,"Open Events",179,677,640,201,()=>Go(Page.Groups));
                var lesson=Hit(nav,"Ice Tutorial",185,591,219,56,()=>RestoreThenPress(Target("Play menu/Tutorial")));lesson.interactable=CanUse(Target("Play menu/Tutorial"));
                var week=Hit(nav,"Weekly Championship",187,915,662,50,()=>RestoreThenPress(Target("weekly")));
                week.interactable=CanUse(Target("weekly"));
            }
            else if(page==Page.Groups)
            {
                backAction=Hit(nav,"Back to Lobby",852,220,112,58,()=>Go(Page.Home));
                Hit(nav,"Multiplayer",326,308,105,56,()=>RestoreThenPress(Target("Play menu/Multiplayer")));
                var begin=Hit(nav,"Beginner Division",194,437,377,248,()=>Choose(false));
                var region=Hit(nav,"Regional Division",587,437,377,248,()=>Choose(true));
                Hit(nav,"Grand Prix",194,738,195,45,()=>Go(Page.Prix));Hit(nav,"Championships",415,738,230,45,()=>Go(Page.Cups));
                var lesson=Hit(nav,"Ice Tutorial",194,807,219,56,()=>RestoreThenPress(Target("Play menu/Tutorial")));lesson.interactable=CanUse(Target("Play menu/Tutorial"));
                accept=Hit(nav,"Confirm and Skate",731,907,233,65,Confirm);
                primaryAction=regional?region:begin;
            }
            else BuildAuxiliary();
            RefreshValues();WireNavigation();FocusDefault();
        }
        void Choose(bool local)
        {
            regional=local;RefreshValues();WireNavigation();
            Debug.Log("[FSL Panorama] Selected "+(local?"Regional":"Beginner")+" / available "+CanUse(Division(local)));
        }
        readonly List<Button> auxButtons=new List<Button>();
        void BuildAuxiliary()
        {
            auxButtons.Clear();
            string title=page==Page.More?"更多选项":page==Page.Programs?"节目与编排":page==Page.Prix?"大奖赛赛季":page==Page.Cups?"锦标赛与杯赛":page==Page.Events?"全部赛事":page==Page.Rules?"赛事说明":page==Page.RuleDetail?rulesTitle:page==Page.Platform?"其他选项":"游戏选项";
            auxPanel=Fill(extras.transform,"Selection panel",150,170,850,831,Ink).gameObject;
            Fill(auxPanel.transform,"Edge",0,0,850,3,Aqua);
            Copy(auxPanel.transform,"Title",title,42,35,525,74,48,TextAnchor.MiddleLeft,Paper);
            Copy(auxPanel.transform,"Back label","‹  返回",666,50,140,52,23,TextAnchor.MiddleCenter,Paper);
            backAction=Hit(auxPanel.transform,"Back",666,50,140,52,()=>Go(ParentPage()));
            if(page==Page.Programs)
            {
                AddChoice("选曲","TopMenu/Music");AddChoice("拾取编排","TopMenu/Components");
                AddChoice("旋转","TopMenu/Spins");AddChoice("步法编舞","TopMenu/Step/Choreo");
                AddChoice("姿势","TopMenu/Poses");AddChoice("教练","TopMenu/coaches");
            }
            else if(page==Page.Prix)
            {
                AddChoice("大奖赛第一站","changeSceneGrandPri1");AddChoice("大奖赛第二站","changeSceneGrandPri2");
                AddChoice("大奖赛总决赛","changeSceneGrandPri3");Option("全部赛事入口",()=>Go(Page.Events),true);
            }
            else if(page==Page.Cups)
            {
                AddChoice("世界锦标赛","Play menu/GrandPri/World/Play");AddChoice("传奇杯","Play menu/GrandPri/Legends/Play");
                AddChoice("超级杯","Play menu/GrandPri/Super Duper/Play");AddChoice("神秘杯","Play menu/GrandPri/Mystery/Play");
                AddChoice("超级挑战杯","Play menu/GrandPri/Mega/Play");AddChoice("往届杯","Play menu/GrandPri/Blind/Play");
            }
            else if(page==Page.Events)
            {
                Option("单人组别",()=>Go(Page.Groups),true);Option("大奖赛赛季",()=>Go(Page.Prix),true);
                Option("锦标赛与杯赛",()=>Go(Page.Cups),true);AddChoice("多人比赛","Play menu/Multiplayer");
                AddChoice("每周锦标赛","weekly");AddChoice("教程","Play menu/Tutorial");
                Option("赛季说明",ShowSeasonRules,true);
            }
            else if(page==Page.Options)BuildGameOptions();
            else if(page==Page.Platform)BuildPlatform();
            else if(page==Page.Rules)BuildRules();
            else if(page==Page.RuleDetail)BuildRuleDetail();
            else
            {
                AddChoice("教程","Play menu/Tutorial");AddChoice("玩法与规则","how to play?");AddChoice("挑战","Challenge");AddChoice("教练","TopMenu/coaches");
                AddChoice("宝箱","Chest");AddChoice("获奖选手","Contest");AddChoice("存档","CloudSave");AddChoice("制作人员","creditsButton");
                Option("全部游戏选项",()=>Go(Page.Options),true);
            }
            foreach(var button in auxButtons)if(button.interactable){primaryAction=button;break;}
            if(!primaryAction)primaryAction=backAction;
        }
        void AddChoice(string label,string nativeKey)
        {
            var target=Target(nativeKey);
            Option(label,()=>RestoreThenPress(target),CanUse(target));
        }
        void Option(string text,Action action,bool active)
        {
            int i=auxButtons.Count;float x=44+(i%2)*395,y=147+(i/2)*108;
            Fill(auxPanel.transform,"Tile",x,y,362,85,active?new Color32(40,73,83,255):new Color32(32,52,61,255));
            Copy(auxPanel.transform,"Title "+text,text,x+19,y+5,320,59,26,TextAnchor.MiddleLeft,active?Paper:new Color32(168,184,187,255));
            if(!active)Copy(auxPanel.transform,"Condition","当前不可用",x+19,y+55,300,24,16,TextAnchor.MiddleLeft,new Color32(178,195,195,255));
            auxButtons.Add(Hit(auxPanel.transform,text,x,y,362,85,action));auxButtons[i].interactable=active;
        }
    }
}
