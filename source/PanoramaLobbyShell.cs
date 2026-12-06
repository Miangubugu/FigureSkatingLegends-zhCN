using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

namespace FslVisual
{
    public sealed partial class PanoramaLobby
    {
        // Home controls stay enabled for the game's own logic and button callbacks. Only their
        // graphics, pointer hits and automatic controller navigation are suppressed.
        readonly HashSet<Transform> legacy = new HashSet<Transform>();
        readonly List<KeyValuePair<Selectable,Navigation>> oldNavigation = new List<KeyValuePair<Selectable,Navigation>>();
        readonly List<Transform> layerRoots = new List<Transform>();
        readonly Dictionary<Transform,bool> wasVisible = new Dictionary<Transform,bool>();
        Transform activeLayer;
        bool editingName,loadingNow,presenting;
        Page returnPage;
        float lastFit=-1;
        RectTransform wardrobe;
        Vector2 wardrobePosition;
        TMP_Text shellTitle;
        enum RailSection { None=0, Skate=223, Athlete=322, Programs=421, Rink=520, Records=619, More=924 }
        RailSection shownSection;
        GameObject indicator,inactiveSkate;
        Image activeRail,sectionTint;
        Button nativeReturn;

        static bool LoadingLayer(string n){return n=="loading" || n=="LoadingScreen";}
        static bool LogicalContainer(string n){return n=="MusicImporter" || n=="rewards" || n=="IAP";}
        readonly HashSet<Transform> registeredRoots = new HashSet<Transform>();
        readonly List<Transform> dynamicContainers=new List<Transform>();
        readonly List<Button> extensionButtons=new List<Button>();
        static bool IsKnownLobbyTree(Transform t)
        {
            // Credits occurs twice: a lobby shortcut and its full page.
            switch(t.name)
            {
                case "Play menu":case "TopMenu":case "name":case "cloudSaveLogo":return true;
                case "Credits":return t.GetComponent<Button>();
                case "Contest":case "Chest":case "Skip Season":case "Data":case "TripleXP":
                case "Tournament":case "CloudSave":case "Challenge":case "how to play?":
                case "Shop BTN":case "Ad":case "Full Version":case "Steam":case "RateAPp":return t.GetComponent<Button>();
                default:return false;
            }
        }
        void RegisterRoot(Transform t)
        {
            if(!registeredRoots.Add(t))return;
            if(t==ui.transform || t.name.StartsWith("FSL",StringComparison.Ordinal))return;
            // The native TMP dropdown owns both temporary children, including its full-screen click catcher.
            if(t.name=="Dropdown List" || t.name=="Blocker")return;
            if(IsKnownLobbyTree(t)){HideLobbyTree(t);return;}
            if(LogicalContainer(t.name)){dynamicContainers.Add(t);return;}
            if(!LoadingLayer(t.name) && !mainModals.Contains(t.gameObject))
            {
                var button=t.GetComponent<Button>();
                var rect=t as RectTransform;
                if(button && rect && t.GetComponentsInChildren<Selectable>(true).Length==1)
                {
                    var bounds=((RectTransform)source.transform).rect;
                    // Preserve a full-panel button such as a press-anywhere information page.
                    if(bounds.width>0 && bounds.height>0 &&
                        rect.rect.width<bounds.width*.55f && rect.rect.height<bounds.height*.35f)
                    {
                        HideLobbyTree(t);extensionButtons.Add(button);return;
                    }
                }
                if(t.GetComponentsInChildren<Graphic>(true).Length==0 && t.GetComponentsInChildren<Selectable>(true).Length==0)
                {
                    // Async UI builders can attach the graphics and controls after creating their root.
                    registeredRoots.Remove(t);return;
                }
            }
            layerRoots.Add(t);
        }
        void BindShell()
        {
            wardrobe=source.transform.Find("CharacterUi") as RectTransform;
            if(wardrobe)wardrobePosition=wardrobe.anchoredPosition;
            DiscoverTransientLayers();
            returnPage=Page.Home;
            Pose(true);
        }
        void HideLobbyTree(Transform t)
        {
            if(!legacy.Add(t))return;
            var group=t.GetComponent<CanvasGroup>();
            var state=new HiddenTree{added=!group};
            if(!group)group=t.gameObject.AddComponent<CanvasGroup>();
            state.group=group;state.alpha=group.alpha;state.blocks=group.blocksRaycasts;
            hiddenTrees.Add(state);
            HideTree(state,true);
            foreach(Selectable item in t.GetComponentsInChildren<Selectable>(true))
            {
                var n=item.navigation;
                oldNavigation.Add(new KeyValuePair<Selectable,Navigation>(item,n));
                n.mode=Navigation.Mode.None;item.navigation=n;
            }
        }
        static void HideTree(HiddenTree state,bool hide)
        {
            if(!state.group || state.hidden==hide)return;
            state.group.alpha=hide?0:state.alpha;state.group.blocksRaycasts=!hide && state.blocks;state.hidden=hide;
        }
        void ReleaseShell()
        {
            foreach(var s in hiddenTrees)if(s.group)
            {
                HideTree(s,false);
                // The group stays inert until Unity destroys it at the end of this frame.
                if(s.added)Destroy(s.group);
            }
            foreach(var kv in oldNavigation)if(kv.Key)kv.Key.navigation=kv.Value;
            if(wardrobe)wardrobe.anchoredPosition=wardrobePosition;
            hiddenTrees.Clear();legacy.Clear();oldNavigation.Clear();layerRoots.Clear();wasVisible.Clear();
            registeredRoots.Clear();dynamicContainers.Clear();extensionButtons.Clear();
            wardrobe=null;lastFit=-1;activeLayer=null;editingName=false;loadingNow=false;presenting=false;
            Pose(false);
        }
        void DiscoverTransientLayers()
        {
            // A replacement can have the same child count. Register by identity before every render.
            for(int i=0;i<source.transform.childCount;i++)RegisterRoot(source.transform.GetChild(i));
            foreach(var container in dynamicContainers)if(container)
                for(int i=0;i<container.childCount;i++)
                {
                    var child=container.GetChild(i);if(registeredRoots.Add(child))layerRoots.Add(child);
                }
            for(int i=layerRoots.Count-1;i>=0;i--)if(!layerRoots[i])
            {
                wasVisible.Remove(layerRoots[i]);registeredRoots.Remove(layerRoots[i]);layerRoots.RemoveAt(i);
            }
        }
        void BeforeRender()
        {
            if(!running || !ui || !source)return;
            try{Present();}catch(Exception ex){Debug.LogError("[FSL Panorama] Render handoff: "+ex);running=false;ResetScene();}
        }
        void Present()
        {
            if(presenting)return;
            presenting=true;
            try{PresentCore();}finally{presenting=false;}
        }
        void PresentCore()
        {
            var bounds=((RectTransform)composition.parent).rect;
            float fit=Mathf.Min(bounds.width/1920f,bounds.height/1080f);
            if(fit>0 && fit!=lastFit)
            {
                lastFit=fit;composition.localScale=new Vector3(fit,fit,1);
                if(wardrobe)wardrobe.anchoredPosition=wardrobePosition+new Vector2(-160f*fit,0);
            }
            DiscoverTransientLayers();
            Transform next=null,owner=null;
            loadingNow=false;
            int priority=-1;
            foreach(var t in layerRoots)
            {
                if(!t)continue;
                bool on=t.gameObject.activeInHierarchy;
                bool prior;wasVisible.TryGetValue(t,out prior);
                if(on!=prior)
                {
                    wasVisible[t]=on;
                    if(on && !LoadingLayer(t.name))SkatingInterface.PrepareVisible(t);
                }
                if(!on)continue;
                if(LoadingLayer(t.name)){loadingNow=true;continue;}
                // An import, reward, or confirmation dialog takes focus over the open tool.
                int rank=t.parent!=source.transform || t.name.StartsWith("popup_text_root")?2:
                    IsPrimaryLayer(t.name)?0:1;
                if(rank==0)owner=t;
                if(rank>=priority){next=t;priority=rank;}
            }
            if(editingName && !next && playerName)next=playerName.transform;
            if(next)
            {
                if(page!=Page.Native){returnPage=page;Go(Page.Native);}
                if(activeLayer!=next)
                {
                    activeLayer=next;
                    shellTitle.text=LayerLabel(next.name);
                    Debug.Log("[FSL Panorama] Page "+PathTo(next)+" / legacy masked");
                    SelectNative(next);
                }
            }
            else
            {
                activeLayer=null;
                if(page==Page.Native){Go(returnPage);Debug.Log("[FSL Panorama] Back "+returnPage+" / legacy masked");}
            }
            bool native=page==Page.Native;
            if(chrome.activeSelf== (native || loadingNow))chrome.SetActive(!native && !loadingNow);
            if(nativeBack.activeSelf!=(native && !loadingNow))nativeBack.SetActive(native && !loadingNow);
            if(indicator.activeSelf==loadingNow)indicator.SetActive(!loadingNow);
            if(!loadingNow)
            {
                RailSection section=PageSection(native?returnPage:page);
                if(native && owner)section=LayerSection(owner.name,section);
                if(native && next!=owner)section=LayerSection(next.name,section);
                ShowSection(section);
            }
            // A native close can land after LateUpdate. Rebuild the correct return page in this same render.
            if(!native && !loadingNow && !focused)
            {
                bool drawer=page==Page.Groups;
                if(!drawer && page!=Page.Home)blend=0;
                homeNumbers.SetActive(!drawer);drawerNumbers.SetActive(drawer);
                ShowControls();focused=true;
            }
        }
        static bool IsPrimaryLayer(string n)
        {
            switch(n)
            {
                case "CharacterUi":case "RinkUi":case "Music Menu":case "SpinsUi":case "PosesUi":case "StepChoreo":
                case "Components Ui":case "RecordsUI":case "CoachesUI":case "Challenges Ui ":case "MegaCup":
                case "BlindCup":case "TradeUI":case "ChestUI":case "MultiplayerUI":case "ContestUI":case "SuperCupUi":
                case "MysteryCup":case "Credits":case "TutorialBookUi":return true;
                default:return false;
            }
        }
        static string LayerLabel(string n)
        {
            switch(n)
            {
                case "name":return "选手姓名";case "CharacterUi":return "选手换装";case "RinkUi":return "冰场";
                case "Music Menu":return "选曲";case "SpinsUi":return "旋转";case "PosesUi":return "姿势";
                case "StepChoreo":return "步法编舞";case "Components Ui":return "拾取编排";case "RecordsUI":return "赛季记录";
                case "CoachesUI":return "教练";case "Challenges Ui ":return "挑战";case "Credits":return "制作人员";
                case "MultiplayerUI":return "多人比赛";case "ChestUI":return "宝箱";case "TradeUI":return "兑换";
                case "ContestUI":return "获奖选手";case "TutorialBookUi":case "How To Play? UI":return "玩法与规则";
                case "SuperCupUi":return "超级杯";case "MysteryCup":return "神秘杯";case "BlindCup":return "往届杯";
                case "MegaCup":return "超级挑战杯";case "Cloud":case "backup":return "存档";
                case "TripleXP Steam":case "TripleXP":return "三倍经验";case "ResetXpUi":return "存档管理";
                case "UploadShortMusicUi":case "UploadFreeMusicUi":case "FsTutorial":case "SPTutorial":return "音乐导入";
                default:return "游戏选项";
            }
        }
        static RailSection PageSection(Page p)
        {
            switch(p)
            {
                case Page.Programs:return RailSection.Programs;
                case Page.More:case Page.Options:case Page.Platform:return RailSection.More;
                default:return RailSection.Skate;
            }
        }
        static RailSection LayerSection(string name,RailSection parent)
        {
            switch(name)
            {
                case "CharacterUi":return RailSection.Athlete;
                case "RinkUi":return RailSection.Rink;
                case "RecordsUI":return RailSection.Records;
                case "Music Menu":case "SpinsUi":case "PosesUi":case "StepChoreo":case "Components Ui":
                case "UploadShortMusicUi":case "UploadFreeMusicUi":case "FsTutorial":case "SPTutorial":return RailSection.Programs;
                case "CoachesUI":return parent==RailSection.More?RailSection.More:RailSection.Programs;
                case "SuperCupUi":case "MegaCup":case "MysteryCup":case "BlindCup":case "MultiplayerUI":return RailSection.Skate;
                case "Challenges Ui ":case "Credits":case "ChestUI":case "ContestUI":case "TradeUI":return RailSection.More;
                default:return parent;
            }
        }
        void SelectNative(Transform panel)
        {
            if(!EventSystem.current)return;
            var selected=EventSystem.current.currentSelectedGameObject;
            if(selected && selected.activeInHierarchy && (selected.transform==panel || selected.transform.IsChildOf(panel)))return;
            EventSystem.current.SetSelectedGameObject(null);
            if(editingName && playerName)EventSystem.current.SetSelectedGameObject(playerName.gameObject);
            else if(nativeReturn)EventSystem.current.SetSelectedGameObject(nativeReturn.gameObject);
        }
        void NativeKeys()
        {
            if(!activeLayer || loadingNow || !EventSystem.current)return;
            bool cancel=Input.GetKeyDown(KeyCode.Escape)||Input.GetKeyDown(KeyCode.JoystickButton1);
            if(cancel){BackNative();return;}
            var current=EventSystem.current.currentSelectedGameObject;
            if(current && current.activeInHierarchy && (current.transform==activeLayer ||
                current.transform.IsChildOf(activeLayer) || current.transform.IsChildOf(nativeBack.transform)))return;
            // Unity-owned dropdown lists use a temporary Canvas child.
            if(current && current.activeInHierarchy && !InsideLegacy(current.transform))return;
            SelectNative(activeLayer);
        }
        bool InsideLegacy(Transform t)
        {
            while(t && t.parent!=source.transform)t=t.parent;
            return t && legacy.Contains(t);
        }
        void BackNative()
        {
            if(!activeLayer || loadingNow)return;
            if(editingName && playerName && activeLayer==playerName.transform)
            {
                editingName=false;
                if(EventSystem.current)EventSystem.current.SetSelectedGameObject(null);
                foreach(var s in hiddenTrees)if(s.group && s.group.transform==playerName.transform)HideTree(s,true);
            }
            else
            {
                if(!CancelNativeLayer(activeLayer))return;
            }
            Present();
        }
        void EditName()
        {
            if(!playerName)return;
            editingName=true;
            SkatingInterface.PrepareVisible(playerName.transform);
            foreach(var s in hiddenTrees)if(s.group && s.group.transform==playerName.transform)HideTree(s,false);
            Present();playerName.ActivateInputField();
        }
    }
}

