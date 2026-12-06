using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace FslVisual
{
    // The game still owns pause, timing, audio, restart, resume and storage.
    internal sealed class IceHudSettings
    {
        enum Page { Hud, Audio, Graphics, Controls, Practice, Keys, Confirm }
        static readonly Color32 Text=new Color32(240,247,247,255), Soft=new Color32(190,215,221,255),
            Rule=new Color32(160,207,215,78), Tint=new Color32(113,184,196,28),
            Mint=new Color32(157,239,227,255), Teal=new Color32(31,109,118,224),
            Clear=new Color32(52,116,128,0);
        readonly List<Button> buttons=new List<Button>();
        readonly PauseIceBackdrop iceBackdrop=new PauseIceBackdrop();
        ManagerScript manager;
        PauseGameOptions game;
        PauseAudio audio;
        PauseKeyEditor keys;
        RectTransform root, canvas, stage, content;
        readonly List<TMP_Text> bindingValues=new List<TMP_Text>();
        TMP_Text bindingHint;
        bool waitingForKey;
        float openedAt;
        CanvasGroup native;
        bool masked, nativeBlocks, nativeInteractable, addedGroup, dirty, active, wasEnglish;
        float nativeAlpha, nextSearch;
        Page page;
        int handle=-1, lastFrame=-1;
        TMP_Text audioTag, masterStatus;
        string focusName;
        static string L(string zh,string en){return ModLanguage.Pick(zh,en);}

        internal void Refresh()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.handle!=handle){Dispose();handle=scene.handle;nextSearch=0;}
            if(!scene.isLoaded || scene.name!="Skating")return;
            if(!manager && Time.unscaledTime>=nextSearch)
            {
                manager=Object.FindFirstObjectByType<ManagerScript>(); nextSearch=Time.unscaledTime+.3f;
            }
            if(!manager || !manager.pause || !manager.pause.activeInHierarchy){if(active)Close();return;}
            if(!SkatingInterface.ChineseFont)return;
            if(!root)Build();
            var nativePage=game.NativePage;
            if(!active){page=Page.Hud;dirty=true;focusName="Pause Resume";openedAt=Time.unscaledTime;}
            active=true;
            bool confirm=nativePage && nativePage.name=="Are You Sure?";
            if(confirm && page!=Page.Confirm){page=Page.Confirm;dirty=true;focusName="Pause Cancel";}
            else if(nativePage && !confirm && page!=Page.Keys){page=Page.Keys;dirty=true;focusName="Pause Keys Back";}
            else if(!nativePage && page==Page.Keys){page=Page.Controls;dirty=true;focusName="Pause Keys";}
            else if(!confirm && page==Page.Confirm){page=Page.Hud;dirty=true;focusName="Pause Resume";}
            MaskNative();
            if(!root.gameObject.activeSelf){root.gameObject.SetActive(true);dirty=true;}
            var size=canvas.rect.size;
            float scale=Mathf.Min(size.x/780f,size.y/720f);
            if(scale>0 && !Mathf.Approximately(stage.localScale.x,scale))stage.localScale=Vector3.one*scale;
            stage.anchoredPosition=new Vector2(-18f*scale*(1f-Mathf.SmoothStep(0,1,(Time.unscaledTime-openedAt)/.16f)),0);
            if(lastFrame==Time.frameCount && !dirty)return;
            lastFrame=Time.frameCount;
            if(page==Page.Keys && keys.Waiting!=waitingForKey)dirty=true;
            if(dirty || wasEnglish!=ModLanguage.English){Draw();wasEnglish=ModLanguage.English;dirty=false;}
            if(audioTag)audioTag.text=audio.MasterMuted?L("已静音","Muted"):L("声音已开启","Sound on");
            if(masterStatus)masterStatus.text=audio.MasterStatus;
            if(page==Page.Keys)UpdateBindings();
        }
        void Build()
        {
            canvas=(RectTransform)manager.pause.GetComponentInParent<Canvas>(true).rootCanvas.transform;
            game=new PauseGameOptions(manager); audio=new PauseAudio(manager);
            keys=new PauseKeyEditor(manager.customControlsUI);
            native=manager.pause.GetComponent<CanvasGroup>();addedGroup=!native;
            if(!native)native=manager.pause.AddComponent<CanvasGroup>();
            root=(RectTransform)new GameObject("FSL Pause",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster)).transform;
            root.gameObject.SetActive(false);root.SetParent(canvas,false);
            root.anchorMin=Vector2.zero;root.anchorMax=Vector2.one;root.offsetMin=root.offsetMax=Vector2.zero;
            var layer=root.GetComponent<Canvas>();layer.overrideSorting=true;layer.sortingOrder=29000;
            Fill(root,new Color32(13,31,39,8),true);
            stage=Box(root,"Pause sheet",0,0,560,720);
            stage.anchorMin=stage.anchorMax=stage.pivot=new Vector2(0,.5f);
            PauseArt.Sheet(stage);
            content=Box(stage,"Settings",0,0,560,720);
        }
        void MaskNative()
        {
            iceBackdrop.Hide(canvas);
            if(masked)return;
            nativeAlpha=native.alpha;nativeBlocks=native.blocksRaycasts;nativeInteractable=native.interactable;
            native.alpha=0;native.blocksRaycasts=false;native.interactable=false;masked=true;
        }
        void RestoreNative()
        {
            iceBackdrop.Restore();
            if(native && masked){native.alpha=nativeAlpha;native.blocksRaycasts=nativeBlocks;native.interactable=nativeInteractable;}
            masked=false;
        }
        void Close()
        {
            RestoreNative();if(root)root.gameObject.SetActive(false);
            active=false;
        }
        internal void Dispose()
        {
            Close();
            if(root)Object.Destroy(root.gameObject);
            bindingValues.Clear();bindingHint=null;keys=null;
            if(addedGroup && native)Object.Destroy(native);
            native=null;root=null;manager=null;addedGroup=false;buttons.Clear();
        }
        static RectTransform Box(Transform parent,string name,float x,float y,float w,float h)
        {
            var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            r.SetParent(parent,false);r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);
            r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);return r;
        }
        static Image Fill(RectTransform r,Color color,bool hit=false)
        {
            var im=r.gameObject.AddComponent<Image>();im.color=color;im.raycastTarget=hit;return im;
        }
        void Line(string name,float x,float y,float w,float h,Color color){Fill(Box(content,name,x,y,w,h),color);}
        static TMP_Text Label(RectTransform parent,string name,string value,float x,float y,float w,float h,float size,Color color,bool bold=false)
        {
            var t=Box(parent,name,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
            t.font=SkatingInterface.ChineseFont;t.fontSize=size;t.fontSizeMin=size-4;t.fontSizeMax=size;
            t.enableAutoSizing=true;t.alignment=TextAlignmentOptions.MidlineLeft;t.textWrappingMode=TextWrappingModes.NoWrap;
            t.color=color;t.fontStyle=bold?FontStyles.Bold:FontStyles.Normal;t.raycastTarget=false;t.text=value;return t;
        }
        Button Hotspot(RectTransform rect,Color color,Action action,bool enabled)
        {
            var ink=Fill(rect,Color.white,true);PauseArt.Pill(ink);
            var button=rect.gameObject.AddComponent<Button>();button.targetGraphic=ink;button.interactable=enabled;
            var colors=button.colors;
            colors.fadeDuration=0;
            colors.normalColor=color;
            colors.highlightedColor=Color.Lerp(color,Teal,.50f);
            colors.pressedColor=Color.Lerp(color,Mint,.40f);
            colors.selectedColor=Color.Lerp(color,Teal,.30f);
            colors.disabledColor=new Color(.36f,.51f,.55f,.12f);
            button.colors=colors;
            ink.canvasRenderer.SetColor(enabled?color:colors.disabledColor);
            button.onClick.AddListener(delegate{focusName=rect.name;action();dirty=true;});
            buttons.Add(button);return button;
        }
        void Choice(string id,string caption,float x,float y,float w,float h,Action action,bool selected=false,bool primary=false,bool enabled=true)
        {
            var r=Box(content,id,x,y,w,h);
            Hotspot(r,primary?Teal:selected?new Color32(82,157,164,67):Tint,action,enabled);
            if(selected)Fill(Box(r,"Selected",w*.25f,h-2,w*.5f,2),Mint);
            var label=Label(r,"Label",caption,7,0,w-14,h,primary?21:16,selected?Mint:enabled?Text:Soft,primary||selected);
            label.alignment=TextAlignmentOptions.Center;
        }
        void Tab(Page target,string id,string title,string icon,int index,int count)
        {
            float width=482f/count;
            bool selected=page==target;
            var r=Box(content,id,34+index*width,142,width-3,41);
            Hotspot(r,Clear,delegate{page=target;},true);
            PauseArt.Icon(Box(r,"Icon",1,9,21,21),icon,selected?Mint:Soft);
            Label(r,"Label",title,28,0,width-30,39,16,selected?Mint:Soft,selected);
            if(selected)Fill(Box(r,"Selected",0,39,width-16,2),Mint);
        }
        void Section(string caption,int y){Label(content,"Section",caption,36,y,465,24,15,Soft,true);}
        void Divider(string name,int y){Line(name,36,y,468,1,Rule);}
        string SkatingContext()
        {
            var stats=manager.statsScript;
            if(stats && stats.Tutorial)return L("冰上教学","On-ice tutorial");
            if(manager.trainingProgram)return L("冰上训练","Practice session");
            var meet=ResultPageReader.EventName(stats);
            if(meet!=null)return ModLanguage.Text(meet)+(manager.shortProgram?L("  /  短节目","  /  Short program"):manager.freeProgram?L("  /  自由滑","  /  Free skate"):"");
            return L("冰上赛场","On the ice");
        }
        void Draw()
        {
            for(int i=content.childCount-1;i>=0;i--){var old=content.GetChild(i).gameObject;old.SetActive(false);Object.Destroy(old);}
            buttons.Clear();bindingValues.Clear();bindingHint=null;masterStatus=null;audioTag=null;
            Line("Context line",36,39,22,2,Mint);
            Label(content,"Session",SkatingContext(),66,24,413,31,17,Mint,true);
            Label(content,"Pause title",L("已暂停","Paused"),33,51,442,72,46,Text,true);
            if(page==Page.Confirm){ConfirmPage();Focus();return;}
            if(page==Page.Keys){KeysPage();Focus();return;}
            bool practice=game.Available("energy")||game.Available("restore-energy")||game.Available("clear-components");
            int count=practice?5:4;
            Tab(Page.Hud,"Pause HUD",L("局内显示","HUD"),"hud",0,count);
            Tab(Page.Audio,"Pause Audio",L("声音","Audio"),"audio",1,count);
            Tab(Page.Graphics,"Pause Graphics",L("画面","Graphics"),"graphics",2,count);
            Tab(Page.Controls,"Pause Controls",L("操作","Controls"),"controls",3,count);
            if(practice)Tab(Page.Practice,"Pause Practice",L("训练","Practice"),"practice",4,count);
            if(page!=Page.Audio){
                audioTag=Label(content,"Audio indicator","",360,25,143,28,14,Soft);
                audioTag.alignment=TextAlignmentOptions.MidlineRight;
            }
            var sheet=content;
            content=Box(sheet,"Page options",0,-65,560,720);
            switch(page)
            {
                case Page.Hud:HudPage();break;
                case Page.Audio:AudioPage();break;
                case Page.Graphics:GraphicsPage();break;
                case Page.Controls:ControlsPage();break;
                case Page.Practice:PracticePage();break;
            }
            content=sheet;
            Divider("Action divider",620);
            Choice("Pause Resume",L("继续滑行   ›","Resume skating   ›"),36,641,215,52,delegate{game.Perform("resume");},false,true);
            if(game.Available("restart"))FooterLink("Pause Restart",L("重新开始","Restart"),266,101,delegate{game.Perform("restart");});
            if(game.Available("menu"))FooterLink("Pause Menu",L("返回大厅","Return to lobby"),372,131,delegate{game.Perform("menu");});
            Focus();
        }
        void FooterLink(string id,string caption,int x,int w,Action action)
        {
            var r=Box(content,id,x,642,w,48);Hotspot(r,Clear,action,true);
            Label(r,"Label",caption,2,0,w-4,48,15,Soft).alignment=TextAlignmentOptions.Center;
        }
        void Focus()
        {
            var system=EventSystem.current;if(!system)return;
            var found=buttons.Find(b=>b.name==focusName && b.interactable);
            if(!found && buttons.Count>0)found=buttons[0];
            if(found)system.SetSelectedGameObject(found.gameObject);
        }
        void Radio(string id,string title,string detail,int y,bool selected,Action action)
        {
            var r=Box(content,id,36,y,465,43);
            Hotspot(r,Clear,action,true);
            if(selected)Fill(Box(r,"Selected",1,12,3,19),Mint);
            Label(r,"Label",title,16,0,428,43,21,selected?Mint:Text,selected);
            if(selected)Label(content,"Layout description",detail,37,544,466,32,16,Soft);
        }
        void HudPage()
        {
            Section(L("局内语言","HUD language"),283);
            Choice("HUD Chinese","简体中文",36,312,143,36,delegate{HudDisplayMode.SetEnglish(false);},!HudDisplayMode.English,false,ModLanguage.SupportsChinese);
            Choice("HUD English","English",185,312,143,36,delegate{HudDisplayMode.SetEnglish(true);},HudDisplayMode.English);
            Section(L("显示样式","Display style"),363);
            bool original=HudDisplayMode.Original;
            Radio("HUD Compact",L("优化 · 简洁","Optimized · Compact"),L("保留当前动作、技术分与音乐时机。","Current element, technical score and music cues."),390,!original&&HudDisplayMode.Current==IceDisplay.Compact,
                delegate{HudDisplayMode.Set(IceDisplay.Compact);HudDisplayMode.SetOriginal(false);});
            Radio("HUD Prominent",L("优化 · 突出","Optimized · Emphasized"),L("放大落冰时机提示，展开本场技术统计。","Larger landing cues and a full technical breakdown."),439,!original&&HudDisplayMode.Current==IceDisplay.Prominent,
                delegate{HudDisplayMode.Set(IceDisplay.Prominent);HudDisplayMode.SetOriginal(false);});
            Radio("HUD Original",L("作者原版","Original layout"),L("沿用原作的计分位置、字号和操作提示。","Original score positions, type sizes and controls."),488,original,delegate{HudDisplayMode.SetOriginal(true);});
            var k=manager.skater?TutorialNative.RecordKey(manager.skater.customControls):KeyCode.F2;
            if(k!=KeyCode.None)Label(content,"Shortcuts",k+L("  原版 / 优化      Shift+","  Original / optimized     Shift+")+k+L("  简洁 / 突出","  Compact / emphasized"),37,577,478,26,14,Soft);
        }
        void AudioPage()
        {
            Section(L("全部声音","Master sound"),289);
            masterStatus=Label(content,"Master sound status",audio.MasterStatus,36,313,238,43,29,audio.MasterMuted?new Color32(255,211,152,255):Mint,true);
            Choice("Pause Mute",audio.MasterAction,322,307,181,44,delegate{audio.SetMasterMuted(!audio.MasterMuted);},false,false,audio.MasterAvailable);
            Divider("Sound divider",375);
            Section(L("音乐音量","Music volume"),392);
            Label(content,"Music volume",audio.MusicPercent+"%",36,416,150,42,26,Text,true);
            Choice("Pause Quieter","−",374,408,59,44,delegate{audio.ChangeMusic(false);},false,false,audio.CanDecreaseMusic);
            Choice("Pause Louder","+",444,408,59,44,delegate{audio.ChangeMusic(true);},false,false,audio.CanIncreaseMusic);
            Line("Volume track",38,472,463,3,Rule);
            Line("Volume level",38,472,463*Mathf.Clamp01(audio.MusicPercent/100f),3,Mint);
            Section(L("等级提示音","Level sound effects"),501);
            Label(content,"Effect status",audio.EffectsStatus,36,525,235,43,24,Text,true);
            Choice("Pause Effects",audio.EffectsAction,322,519,181,44,delegate{audio.SetEffectsEnabled(!audio.EffectsEnabled);},false,false,audio.EffectsAvailable);
        }
        void Preset(string id,string ui,string caption,int x,int y,int w)
        {
            Choice(ui,caption,x,y,w,38,delegate{game.Perform(id);},game.Selected(id),false,game.Available(id));
        }
        void Toggle(string id,string ui,string title,int x,int y,int w)
        {
            bool on=game.Selected(id);
            string label=title+L(on?"   开":"   关",on?"   On":"   Off");
            var r=Box(content,ui,x,y,w,47);
            Hotspot(r,Clear,delegate{game.Perform(id);},game.Available(id));
            var dot=Fill(Box(r,on?"Selected":"Off",9,20,7,7),on?Mint:new Color32(129,156,167,255));PauseArt.Pill(dot);
            Label(r,"Label",label,28,0,w-35,47,16,on?Text:Soft,on);
        }
        void GraphicsPage()
        {
            Section(L("画质","Quality"),285);
            Preset("low","Pause Low",L("低","Low"),36,317,126);
            Preset("medium","Pause Medium",L("中","Medium"),169,317,126);
            Preset("high","Pause High",L("高","High"),302,317,126);
            Divider("Graphics divider",376);
            Section(L("冰场效果","Rink effects"),388);
            Toggle("fog","Pause Fog",L("雾效","Fog"),36,423,227);
            Toggle("particles","Pause Particles",L("粒子效果","Particles"),275,423,227);
            Toggle("audience","Pause Audience",L("观众","Audience"),36,478,227);
            Toggle("posters","Pause Posters",L("看台海报","Posters"),275,478,227);
            Toggle("toys","Pause Toys",L("场边玩偶","Rink toys"),36,533,227);
        }
        void ControlsPage()
        {
            Section(L("旋转方向","Rotation direction"),285);
            Preset("left","Pause Left",L("向左","Left"),36,317,144);
            Preset("right","Pause Right",L("向右","Right"),188,317,144);
            Divider("Controls divider",376);
            Section(L("操作辅助","On-ice aids"),388);
            Toggle("arrow","Pause Arrow",L("指向箭头","Direction arrow"),36,423,227);
            Toggle("chart","Pause Chart",L("转体图表","Rotation chart"),275,423,227);
            Toggle("instructions","Pause Instructions",L("操作提示","Instructions"),36,478,227);
            Choice("Pause Keys",L("修改键盘按键   ›","Edit key bindings   ›"),36,552,228,42,delegate{game.Perform("keys");},false,false,game.Available("keys"));
        }
        void PracticePage()
        {
            if(game.Available("energy"))Toggle("energy","Pause Energy",L("训练体力","Training stamina"),36,308,285);
            if(game.Available("restore-energy"))Preset("restore-energy","Restore Energy",L("恢复体力","Restore stamina"),36,380,214);
            if(game.Available("clear-components"))Preset("clear-components","Clear Components",L("清除拾取物","Clear pickups"),36,436,214);
        }
        void KeysPage()
        {
            waitingForKey=keys.Waiting;
            Label(content,"Page title",L("键盘按键","Key bindings"),35,128,465,47,30,Text,true);
            bindingHint=Label(content,"Binding instruction","",37,176,467,40,17,Mint);
            for(int i=0;i<keys.Rows.Length;i++)
            {
                var row=keys.Rows[i];
                int y=223+i*51;
                Label(content,"Action",row.Caption(ModLanguage.English),36,y,184,39,18,Text);
                bindingValues.Add(Label(content,"Binding value","",224,y,146,39,18,Mint));
                Choice("Pause Keys Change "+i,L("修改","Change"),389,y+2,114,35,delegate{keys.Begin(row);},false,false,!waitingForKey && row.Available);
                Divider("Binding divider",y+45);
            }
            Choice("Pause Keys Back",L("‹  返回操作设置","‹  Back to controls"),36,641,215,52,delegate{game.CloseNativePage();},false,true,!waitingForKey);
            Choice("Pause Keys Reset",L("恢复默认按键","Restore defaults"),317,647,186,41,delegate{keys.Reset();},false,false,!waitingForKey && keys.CanReset);
            UpdateBindings();
        }
        void UpdateBindings()
        {
            if(bindingHint)bindingHint.text=keys.Hint(ModLanguage.English);
            for(int i=0;i<bindingValues.Count;i++)bindingValues[i].text=keys.Rows[i].Current(ModLanguage.English);
        }
        void ConfirmPage()
        {
            Label(content,"Confirm heading",L("返回大厅？","Return to the lobby?"),35,236,469,58,33,Text,true);
            Label(content,"Confirm detail",L("当前冰上环节将结束。","Your current session on the ice will end."),37,305,464,52,19,Soft);
            Divider("Confirm divider",385);
            Choice("Pause Cancel",L("留下","Stay"),36,410,211,52,delegate{game.Perform("cancel");},false,true);
            Choice("Pause Confirm",L("返回大厅","Return to lobby"),262,410,230,52,delegate{game.Perform("confirm");});
        }
    }
}
