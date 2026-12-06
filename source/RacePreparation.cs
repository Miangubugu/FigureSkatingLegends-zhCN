using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FslVisual
{
    // The game owns event selection, program choice, declarations and the score sheet.
    public sealed class RacePreparation : MonoBehaviour
    {
        enum Page { Main, Practice, Setup, Rules, Jumps, Outfits, Coaches }
        static readonly Color Ink=new Color32(14,36,48,255), White=new Color32(239,248,247,255),
            Mint=new Color32(173,234,214,255), Soft=new Color32(193,214,217,255);
        static readonly string[] HudRoots={"ScoreUi","Timer","COMPONENTS","Components Timer","Energy","AttentionUi","Actions","Speed","selected Jump","jumps Performed","Information","Next Musical Jump in","musicText","Angles","MobileControlls","Arrows","Combo","combo Chart","multiTimer","rotation","mystyrious","SpInfoObject","Distance","Menu/Image"};
        readonly Dictionary<Transform,Mask> masks=new Dictionary<Transform,Mask>();
        readonly Dictionary<string,Button> native=new Dictionary<string,Button>();
        readonly List<Button> buttons=new List<Button>();
        ManagerScript manager;
        Transform canvas,menu,jumps,outfits,coaches,outfitEntries,coachEntries;
        GameObject shell;
        RectTransform stage,content;
        TMP_Text fasterLabel,rulesLabel,rewardTitle,rewardLabel,chances,emptyPreset;
        string lastRules,lastReward;
        ITextPreprocessor lastRulesProcessor,lastRewardProcessor;
        static readonly Regex RichTags=new Regex("<[^>]+>");
        TMP_FontAsset font;
        Texture2D shade;
        Image menuPoster;
        bool posterWasEnabled;
        Transform briefingArt;
        Page page;
        bool running=true,rendering,shortFinished,faster,rendered;
        int sceneHandle=-1,canvasChildren=-1;
        float nextFind;
        public bool Active { get; private set; }

        void OnEnable(){Canvas.preWillRenderCanvases+=Refresh;}
        void OnDisable(){Canvas.preWillRenderCanvases-=Refresh;Clear();}
        void OnDestroy(){if(shade)Destroy(shade);}
        public void SetEnabled(bool enabledUI){running=enabledUI;if(!running)Clear();}
        void LateUpdate()
        {
            Refresh();
            if(Active && page!=Page.Main && (Input.GetKeyDown(KeyCode.Escape)||Input.GetKeyDown(KeyCode.JoystickButton1)))Back();
        }
        void Refresh()
        {
            if(!running || rendering)return;
            rendering=true;
            try{RefreshScene();}
            catch(Exception error){Debug.LogError("[FSL Race] Preparation fallback: "+error);Clear();running=false;}
            finally{rendering=false;}
        }
        void RefreshScene()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.handle!=sceneHandle){Clear();sceneHandle=scene.handle;nextFind=0;}
            if(!scene.isLoaded || scene.name!="Skating")return;
            if(!manager)
            {
                if(Time.unscaledTime<nextFind)return;
                if(!Bind()){nextFind=Time.unscaledTime+.1f;return;}
            }
            bool show=Eligible() && ((menu && menu.gameObject.activeInHierarchy) || (jumps && jumps.gameObject.activeInHierarchy));
            if(!show){Hide();return;}
            if(!Active){Active=true;page=Page.Main;rendered=false;}
            if(page==Page.Jumps && !jumps.gameObject.activeInHierarchy)Change(Page.Setup);
            if(!shell)Build();
            bool fs=manager.statsScript.manGame?manager.statsScript.shortProgramFinished:manager.statsScript.shortProgramFinishedWomen;
            if(!rendered || fs!=shortFinished){shortFinished=fs;Draw();}
            if(page==Page.Setup && fasterLabel && faster!=manager.statsScript.fasterJumps)UpdateFast();
            if(page==Page.Rules){UpdateRules();UpdateRewards();}
            if(emptyPreset)UpdatePresetHint();
            CopyMasks();Fit();
            if(!shell.activeSelf)shell.SetActive(true);
            EnsureFocus();
        }
        bool Eligible()
        {
            return !manager.isMultiplayer && !manager.challenge && DivisionName(manager.statsScript)!=null;
        }
        internal static string DivisionName(StatsScript s)
        {
            return ResultPageReader.EventName(s);
        }
        bool Bind()
        {
            var root=GameObject.Find("Canvas");if(!root || !SkatingInterface.ChineseFont)return false;
            var host=GameObject.Find("ManagerScript");var m=host?host.GetComponent<ManagerScript>():null;
            if(!m || !m.statsScript || !m.menuScreen)return false;
            canvas=root.transform;menu=canvas.Find("Menu/Menu");
            if(!menu)return false;
            string[] keys={"Play","Menu","Training","TrainingMenu/Training SP","TrainingMenu/Training FS","JumpDeclaration","Outfits","Coaching Cards","Faster Jumps"};
            foreach(string key in keys){var t=menu.Find(key);var b=t?t.GetComponent<Button>():null;if(!b)return false;native[key]=b;}
            jumps=canvas.Find("Menu/JumpDeclarationUi");outfits=menu.Find("Load Outfits");coaches=menu.Find("Load Coaching");
            if(!coaches || !outfits || !jumps)return false;
            outfitEntries=outfits.Find("skins/spawn");coachEntries=coaches.Find("Cards/spawn");
            var chance=menu.Find("chancesMystery/chancesText");chances=chance?chance.GetComponent<TMP_Text>():null;
            manager=m;font=SkatingInterface.ChineseFont;return true;
        }
        sealed class Mask
        {
            readonly CanvasGroup group;
            readonly float alpha;
            readonly bool blocks;
            internal Mask(Transform t)
            {
                group=t.GetComponent<CanvasGroup>();
                if(!group)group=t.gameObject.AddComponent<CanvasGroup>();
                alpha=group.alpha;blocks=group.blocksRaycasts;
                group.alpha=0;group.blocksRaycasts=false;
            }
            internal void Restore()
            {
                if(!group)return;
                // The competition HUD can take over this same group in the render pass that follows.
                group.alpha=alpha;group.blocksRaycasts=blocks;
            }
        }
        void MaskTree(Transform t)
        {
            if(t && !masks.ContainsKey(t))masks.Add(t,new Mask(t));
        }
        void CopyMasks()
        {
            if(masks.Count==0)
            {
                foreach(string path in HudRoots)MaskTree(canvas.Find(path));
                foreach(Transform t in menu)if(t!=outfits && t!=coaches)MaskTree(t);
                menuPoster=menu.parent.GetComponent<Image>();
                if(menuPoster){posterWasEnabled=menuPoster.enabled;menuPoster.enabled=false;}
            }
            // The native briefing draws its photo both on the Menu itself and in a mod-added child.
            if(!briefingArt){briefingArt=menu.parent.Find("FSL Blade briefing");MaskTree(briefingArt);}
            if(canvasChildren==canvas.childCount)return;
            canvasChildren=canvas.childCount;
            for(int i=0;i<canvasChildren;i++)
            {
                var t=canvas.GetChild(i);
                if(t.name=="FSL HUD background")MaskTree(t);
            }
        }
        void Hide()
        {
            if(!Active)return;
            Active=false;canvasChildren=-1;
            if(shell)shell.SetActive(false);
            if(menuPoster)menuPoster.enabled=posterWasEnabled;
            menuPoster=null;briefingArt=null;
            foreach(var m in masks.Values)m.Restore();masks.Clear();
        }
        void Clear()
        {
            Hide();
            if(shell){shell.SetActive(false);Destroy(shell);}
            shell=null;stage=null;content=null;manager=null;menu=null;canvas=null;jumps=null;coaches=null;outfits=null;
            native.Clear();buttons.Clear();rendered=false;nextFind=0;
        }
        RectTransform Box(Transform parent,string name,float x,float y,float w,float h)
        {
            var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;r.SetParent(parent,false);
            r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);return r;
        }
        void Build()
        {
            shell=new GameObject("FSL Race Preparation",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster));
            var r=(RectTransform)shell.transform;r.SetParent(canvas,false);r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.sizeDelta=Vector2.zero;r.anchoredPosition=Vector2.zero;
            var c=shell.GetComponent<Canvas>();c.overrideSorting=true;c.sortingOrder=563;
            stage=Box(r,"Stage",0,0,1920,1080);stage.anchorMin=stage.anchorMax=stage.pivot=new Vector2(.5f,.5f);
            Fit();
        }
        void Fit()
        {
            if(!stage)return;
            var bounds=((RectTransform)stage.parent).rect;float k=Mathf.Min(bounds.width/1920f,bounds.height/1080f);
            if(k>0 && !Mathf.Approximately(stage.localScale.x,k))stage.localScale=new Vector3(k,k,1);
        }
        void Scrim(float w)
        {
            if(!shade)
            {
                shade=new Texture2D(128,1,TextureFormat.RGBA32,false);shade.wrapMode=TextureWrapMode.Clamp;shade.filterMode=FilterMode.Bilinear;
                var pixels=new Color32[128];for(int i=0;i<pixels.Length;i++){float t=Mathf.InverseLerp(38,127,i);pixels[i]=new Color32(12,30,44,(byte)(244*(1-Mathf.SmoothStep(0,1,t))));}
                shade.SetPixels32(pixels);shade.Apply(false,true);
            }
            var image=Box(content,"Side light",0,0,w,1080).gameObject.AddComponent<RawImage>();image.texture=shade;image.raycastTarget=false;
        }
        TMP_Text Label(Transform parent,string name,string value,float x,float y,float w,float h,int size,Color color,bool bold=false)
        {
            var t=Box(parent,name,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
            t.font=font;t.fontSize=size;t.color=color;t.raycastTarget=false;t.richText=false;t.textWrappingMode=TextWrappingModes.NoWrap;t.alignment=TextAlignmentOptions.MidlineLeft;t.overflowMode=TextOverflowModes.Ellipsis;
            if(ModLanguage.English){t.enableAutoSizing=true;t.fontSizeMin=Mathf.Max(15,size*.68f);t.fontSizeMax=size;}
            if(bold)t.fontStyle=FontStyles.Bold;ModLanguage.Bind(t);t.text=value;return t;
        }
        TMP_Text ButtonLine(string id,string title,float x,float y,float w,float h,Action action,bool primary=false,bool small=false)
        {
            var r=Box(content,id,x,y,w,h);r.gameObject.SetActive(false);
            var image=r.gameObject.AddComponent<Image>();image.color=primary?Mint:new Color32(32,61,73,248);
            var b=r.gameObject.AddComponent<Button>();b.targetGraphic=image;
            var n=b.navigation;n.mode=Navigation.Mode.Explicit;b.navigation=n;
            var cb=b.colors;cb.highlightedColor=new Color32(179,225,217,255);cb.selectedColor=new Color32(219,245,240,255);cb.pressedColor=new Color32(146,210,199,255);b.colors=cb;
            var label=Label(r,"Label",title,small?16:24,0,w-55,h,small?22:primary?34:28,primary?Ink:White,primary);
            Label(r,"Arrow","›",w-36,0,32,h,small?24:36,primary?Ink:Mint);
            b.onClick.AddListener(delegate{action();});r.gameObject.SetActive(true);buttons.Add(b);return label;
        }
        void Draw()
        {
            rendered=true;
            if(content){content.gameObject.SetActive(false);Destroy(content.gameObject);}
            buttons.Clear();fasterLabel=null;rulesLabel=null;lastRules=null;lastReward=null;
            rewardTitle=null;rewardLabel=null;emptyPreset=null;content=Box(stage,"Controls",0,0,1920,1080);
            bool editor=page==Page.Jumps || page==Page.Outfits || page==Page.Coaches;
            if(!editor)Scrim(1175);
            string division=DivisionName(manager.statsScript);
            if(page==Page.Main)
            {
                Label(content,"Race division",division+"     /     赛前准备",92,165,640,55,28,Mint);
                Label(content,"Race program",shortFinished?"自由滑":"短节目",86,235,830,125,91,White,true);
                Label(content,"Program duration",shortFinished?"节目时限   4 分 10 秒":"节目时限   2 分 40 秒",95,377,580,51,28,Soft);
                ButtonLine("Race Play",shortFinished?"继续自由滑":"开始短节目",94,502,500,100,()=>Press("Play"),true);
                ButtonLine("Race Practice","练习节目",94,637,500,72,()=>{Press("Training");Change(Page.Practice);});
                ButtonLine("Race Setup","赛前设置",94,725,500,72,()=>Change(Page.Setup));
                ButtonLine("Race Menu",ModLanguage.Pick("返回大厅","Lobby"),94,938,210,58,()=>Press("Menu"),false,true);
            }
            else if(page==Page.Practice || page==Page.Setup)
            {
                Label(content,"Race division",division+"     /     赛前准备",92,143,620,54,26,Mint);
                Label(content,"Page title",page==Page.Practice?"练习节目":"赛前设置",88,209,670,97,68,White,true);
                if(page==Page.Practice)
                {
                    ButtonLine("Practice Short","练习短节目",94,401,510,89,()=>Press("TrainingMenu/Training SP"),true);
                    ButtonLine("Practice Free","练习自由滑",94,513,510,83,()=>Press("TrainingMenu/Training FS"));
                }
                else
                {
                    ButtonLine("Race Jumps","跳跃计划（申报）",94,335,590,65,()=>OpenEditor("JumpDeclaration",Page.Jumps));
                    Label(content,"Jump plan hint","提前选好本场打算完成的跳跃。",104,404,580,37,21,Soft);
                    ButtonLine("Race Outfits","比赛服装",94,458,590,65,()=>OpenEditor("Outfits",Page.Outfits));
                    ButtonLine("Race Coaches","教练卡",94,542,590,65,()=>OpenEditor("Coaching Cards",Page.Coaches));
                    Label(content,"Coach hint","载入已保存的教练卡组合。",104,612,580,37,21,Soft);
                    fasterLabel=ButtonLine("Race Faster","快速跳跃",94,667,590,65,()=>{Press("Faster Jumps");UpdateFast();});UpdateFast();
                    ButtonLine("Race Rules","查看比赛要求",94,751,590,65,()=>Change(Page.Rules));
                }
                ButtonLine("Race Back","返回赛前",94,938,191,58,Back,false,true);
            }
            else if(page==Page.Rules)
            {
                Label(content,"Race division",division+"     /     赛前设置",92,143,660,54,26,Mint);
                Label(content,"Page title",shortFinished?"自由滑要求":"短节目要求",88,209,780,97,68,White,true);
                rulesLabel=Label(content,"Program requirements","",94,335,842,378,31,White);
                rulesLabel.textWrappingMode=TextWrappingModes.Normal;rulesLabel.alignment=TextAlignmentOptions.TopLeft;
                rulesLabel.enableAutoSizing=true;rulesLabel.fontSizeMin=24;rulesLabel.fontSizeMax=31;
                rulesLabel.lineSpacing=6;UpdateRules();
                rewardTitle=Label(content,"Key reward heading","获得钥匙的概率",94,733,675,48,25,Mint,true);
                rewardLabel=Label(content,"Key reward chances","",94,786,760,110,29,White);
                rewardLabel.alignment=TextAlignmentOptions.TopLeft;rewardLabel.textWrappingMode=TextWrappingModes.Normal;
                UpdateRewards();
                ButtonLine("Race Back","返回设置",94,938,191,58,Back,false,true);
            }
            else
            {
                ButtonLine("Race Back","返回设置",42,45,196,60,Back,false,true);
                if(page==Page.Outfits || page==Page.Coaches)
                {
                    string message=page==Page.Outfits?"尚无比赛服装预设。可在大厅的「选手」页面保存服装。":
                        "尚无教练卡组合。可在大厅的「节目 → 教练」页面保存组合。";
                    emptyPreset=Label(content,"Empty preset guidance",message,54,148,1135,55,27,Soft);
                    UpdatePresetHint();
                }
            }
            for(int i=0;i<buttons.Count;i++){var n=buttons[i].navigation;n.selectOnUp=buttons[(i+buttons.Count-1)%buttons.Count];n.selectOnDown=buttons[(i+1)%buttons.Count];buttons[i].navigation=n;}
            if(editor)
            {
                var panel=page==Page.Jumps?jumps:page==Page.Outfits?outfits:coaches;
                var first=panel.GetComponentInChildren<Button>();
                if(first)
                {
                    var n=buttons[0].navigation;n.selectOnDown=n.selectOnRight=first;buttons[0].navigation=n;
                    if(EventSystem.current)EventSystem.current.SetSelectedGameObject(first.gameObject);
                }
            }
        }
        void Change(Page p){page=p;rendered=false;if(stage)Draw();}
        void OpenEditor(string key,Page target){Press(key);Change(target);}
        void UpdatePresetHint()
        {
            Transform list=page==Page.Outfits?outfitEntries:coachEntries;
            bool empty=list && list.gameObject.activeInHierarchy;
            if(empty)for(int i=0;i<list.childCount;i++)
                if(list.GetChild(i).gameObject.activeSelf){empty=false;break;}
            if(emptyPreset.gameObject.activeSelf!=empty)emptyPreset.gameObject.SetActive(empty);
        }
        void UpdateFast(){faster=manager.statsScript.fasterJumps;if(fasterLabel)fasterLabel.text=faster?"快速跳跃     开启":"快速跳跃     关闭";}
        void UpdateRules()
        {
            if(!rulesLabel || !manager.Records)return;
            string raw=manager.Records.text??"";
            var processor=manager.Records.textPreprocessor;
            if(raw==lastRules && processor==lastRulesProcessor)return;
            lastRules=raw;lastRulesProcessor=processor;
            string value=processor==null?raw:processor.PreprocessText(raw);
            value=RichTags.Replace(value??"","").Replace("\\n","\n").Trim();
            string heading=ModLanguage.Pick(shortFinished?"自由滑要求":"短节目要求",shortFinished?"Free Skating Requirements:":"Short Program Requirements:");
            if(value.StartsWith(heading,StringComparison.OrdinalIgnoreCase))value=value.Substring(heading.Length).Trim();
            value=Regex.Replace(value,@"\r?\n[ \t]*(?:\r?\n)+","\n").Replace("Time Limit:\n","Time limit: ").Replace("Sequances","Sequences");
            rulesLabel.text=value.Length>0?value:"正在读取本场节目要求…";
        }
        void UpdateRewards()
        {
            if(!rewardLabel)return;
            string raw=chances && chances.isActiveAndEnabled?chances.text??"":"";
            var processor=chances?chances.textPreprocessor:null;
            if(raw==lastReward && processor==lastRewardProcessor)return;
            lastReward=raw;lastRewardProcessor=processor;
            string nativeValue=processor==null?raw:processor.PreprocessText(raw);
            string plain=RichTags.Replace(nativeValue??"","").Replace("\\n","\n");
            var positions=new List<string>();
            foreach(string row in plain.Split('\n'))
                if(row.Contains("%") || row.Contains("％"))positions.Add(row.Trim());
            bool visible=positions.Count>0;
            rewardTitle.gameObject.SetActive(visible);rewardLabel.gameObject.SetActive(visible);
            if(visible)rewardLabel.text=String.Join("     ",positions.ToArray());
        }
        void Back()
        {
            if(page==Page.Practice)
            {
                var switcher=native["Training"];switcher.transform.parent.Find("TrainingMenu").gameObject.SetActive(false);switcher.gameObject.SetActive(true);
            }
            if(page==Page.Jumps && jumps.gameObject.activeInHierarchy)
            {
                var t=jumps.Find("Confirm");if(t){var b=t.GetComponent<Button>();if(b)b.onClick.Invoke();}
            }
            if(page==Page.Outfits && outfits.gameObject.activeSelf)Press("Outfits");
            if(page==Page.Coaches && coaches.gameObject.activeSelf)coaches.gameObject.SetActive(false);
            Change(page==Page.Practice || page==Page.Setup?Page.Main:Page.Setup);
        }
        void EnsureFocus()
        {
            if(!EventSystem.current || buttons.Count==0 || ScoreNotice.Active)return;
            var current=EventSystem.current.currentSelectedGameObject;
            if(current && current.activeInHierarchy && (current.transform.IsChildOf(content) ||
                page==Page.Jumps && current.transform.IsChildOf(jumps) || page==Page.Outfits && current.transform.IsChildOf(outfits) ||
                page==Page.Coaches && current.transform.IsChildOf(coaches)))return;
            EventSystem.current.SetSelectedGameObject(buttons[0].gameObject);
        }
        void Press(string key)
        {
            var b=native[key];if(!b || !b.isActiveAndEnabled || !b.IsInteractable())return;
            b.onClick.Invoke();
            // Keep the briefing masked until the original onClick has finished changing the game state.
            if(this && (key=="Play" || key=="TrainingMenu/Training SP" || key=="TrainingMenu/Training FS" || key=="Menu"))Refresh();
        }
    }
}
