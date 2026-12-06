using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace FslVisual
{
    public sealed partial class PanoramaLobby
    {
        void BuildNativeRail()
        {
            nativeBack=Full(composition,"Native page navigation");
            Transform rail=nativeBack.transform;
            var baseRail=Box(rail,"Ice rink rail",0,0,106,1080).gameObject.AddComponent<RawImage>();
            railArt=baseRail;baseRail.texture=homeArt;baseRail.uvRect=new Rect(0,0,106f/1920f,1);baseRail.raycastTarget=false;
            Fill(rail,"Back plate",0,0,106,170,new Color32(14,34,45,255));
            Fill(rail,"Back plate line",21,167,64,2,new Color32(90,122,131,255));
            Copy(rail,"Back arrow","‹",0,13,106,77,64,TextAnchor.MiddleCenter,Aqua);
            Copy(rail,"Back label","返回",0,78,106,44,23,TextAnchor.MiddleCenter,Paper);
            nativeReturn=Hit(rail,"Back to Lobby",0,0,106,167,BackNative);
            Fill(rail,"Section plate",144,29,278,53,new Color32(12,33,46,232));
            Fill(rail,"Section mark",144,29,3,53,Aqua);
            shellTitle=Copy(rail,"Section title","",162,28,245,55,25,TextAnchor.MiddleLeft,Paper);
            Hit(rail,"Rail Skate",0,223,106,92,()=>RailPage(Page.Groups));
            Hit(rail,"Rail Athlete",0,322,106,92,()=>RailNative("TopMenu/Character","CharacterUi"));
            Hit(rail,"Rail Program",0,421,106,92,()=>RailPage(Page.Programs));
            Hit(rail,"Rail Rink",0,520,106,92,()=>RailNative("TopMenu/RINK","RinkUi"));
            Hit(rail,"Rail Records",0,619,106,92,()=>RailNative("TopMenu/Records","RecordsUI"));
            Hit(rail,"Rail More",0,924,106,65,()=>RailPage(Page.More));
            Hit(rail,"Rail Exit",0,989,106,65,()=>{if(LeaveTool())RestoreThenPress(Target("Play menu/Quit Game"));});
        }
        void BuildSectionIndicator()
        {
            // Both native and custom pages share home artwork with the Skate selection baked in.
            // Keep this non-interactive layer above both shells and independent of keyboard focus.
            indicator=Box(composition,"Sidebar location",0,0,106,1080).gameObject;
            inactiveSkate=Box(indicator.transform,"Inactive skate",0,223,105,92).gameObject;
            var background=Box(inactiveSkate.transform,"Rail background",0,0,105,92).gameObject.AddComponent<RawImage>();
            railPatch=background;background.texture=homeArt;background.uvRect=new Rect(0,1-219f/1080f,105f/1920f,5f/1080f);background.raycastTarget=false;
            if(!skateGlyph)
            {
                skateGlyph=new Texture2D(24,26,TextureFormat.RGBA32,false);
                var pixels=new Color32[24*26];
                for(int y=0;y<26;y++)for(int x=0;x<24;x++)
                {
                    float edge=21f-1.55f*Mathf.Abs(y-12.5f);
                    pixels[y*24+x]=new Color32(209,219,223,(byte)(255*Mathf.Clamp01(Mathf.Min(x,edge-x))));
                }
                skateGlyph.SetPixels32(pixels);skateGlyph.wrapMode=TextureWrapMode.Clamp;skateGlyph.Apply(false,true);
            }
            var arrow=Box(inactiveSkate.transform,"Skate arrow",42,18,24,26).gameObject.AddComponent<RawImage>();
            arrow.texture=skateGlyph;arrow.raycastTarget=false;
            Copy(inactiveSkate.transform,"Skate label","上冰",0,51,105,27,18,TextAnchor.MiddleCenter,new Color32(209,219,223,255));
            sectionTint=Fill(indicator.transform,"Active row",0,0,105,92,new Color32(112,215,204,40));
            activeRail=Fill(indicator.transform,"Current section",0,0,5,76,new Color32(159,229,214,255));
            shownSection=RailSection.None;
        }
        void ShowSection(RailSection target)
        {
            if(target==shownSection)return;
            shownSection=target;
            // On the Skate page retain the native-resolution mark already present on both plates.
            bool replace=target!=RailSection.Skate;
            inactiveSkate.SetActive(replace);activeRail.gameObject.SetActive(replace);sectionTint.gameObject.SetActive(replace);
            if(!replace)return;
            float y=(int)target,h=target==RailSection.More?65:92;
            var tint=sectionTint.rectTransform;tint.anchoredPosition=new Vector2(0,-y);tint.sizeDelta=new Vector2(105,h);
            var bar=activeRail.rectTransform;bar.anchoredPosition=new Vector2(0,-y-8);bar.sizeDelta=new Vector2(5,h-16);
        }
        bool LeaveTool()
        {
            if(!activeLayer)return true;
            BackNative();
            return !activeLayer;
        }
        void RailPage(Page requested)
        {
            if(!LeaveTool())return;
            Go(requested);Present();
        }
        void RailNative(string key,string layer)
        {
            // Re-selecting the current rail tab is the second way to return to the lobby.
            if(activeLayer && activeLayer.name==layer){BackNative();return;}
            if(!LeaveTool())return;
            RestoreThenPress(Target(key));
        }
        void BuildGameOptions()
        {
            Option("选手姓名",EditName,playerName && playerName.isActiveAndEnabled);
            AddChoice("女子单人滑","Play menu/LeftTop/Woman");AddChoice("男子单人滑","Play menu/LeftTop/Man");
            AddChoice("跳过赛季","Skip Season");AddChoice("三倍经验","TripleXP");AddChoice("存档管理","Data");
            Option("赛事入口",()=>Go(Page.Events),true);Option("节目与编排",()=>Go(Page.Programs),true);
            if(PlatformAvailable())Option("其他选项",()=>Go(Page.Platform),true);
        }
        static readonly string[,] PlatformChoices={
            {"商店","Shop BTN"},{"完整版","Full Version"},{"Steam","Steam"},{"评价游戏","RateAPp"},
            {"奖励经验","Ad"}};
        void DiscoverLobbyShortcuts()
        {
            string[] hubs={"TopMenu","Play menu"};
            foreach(string hub in hubs)
            {
                var parent=source.transform.Find(hub);if(!parent)continue;
                foreach(var b in parent.GetComponentsInChildren<Button>(true))
                {
                    string path=PathTo(b.transform);
                    switch(path)
                    {
                        case "TopMenu/Character":case "TopMenu/RINK":case "TopMenu/Music":case "TopMenu/Components":
                        case "TopMenu/Spins":case "TopMenu/Step/Choreo":case "TopMenu/Poses":case "TopMenu/coaches":
                        case "TopMenu/Records":case "TopMenu/english":case "TopMenu/russian":
                        case "Play menu/Play":case "Play menu/Multiplayer":case "Play menu/Quit Game":case "Play menu/Tutorial":
                        case "Play menu/LeftTop/Man":case "Play menu/LeftTop/Woman":case "Play menu/? (1)":
                        case "Play menu/Local/Play":case "Play menu/begginers/Play":case "Play menu/GrandPri/Play":
                        case "Play menu/GrandPri/World/Play":case "Play menu/GrandPri/Legends/Play":case "Play menu/GrandPri/Super Duper/Play":
                        case "Play menu/GrandPri/Mystery/Play":case "Play menu/GrandPri/Mega/Play":case "Play menu/GrandPri/Blind/Play":continue;
                    }
                    if(!extensionButtons.Contains(b))extensionButtons.Add(b);
                }
            }
        }
        bool PlatformAvailable()
        {
            DiscoverLobbyShortcuts();
            foreach(var b in extensionButtons)if(CanUse(b))return true;
            for(int i=0;i<PlatformChoices.GetLength(0);i++)if(CanUse(Target(PlatformChoices[i,1])))return true;
            return false;
        }
        void BuildPlatform()
        {
            for(int i=0;i<PlatformChoices.GetLength(0);i++)
                if(CanUse(Target(PlatformChoices[i,1])))AddChoice(PlatformChoices[i,0],PlatformChoices[i,1]);
            foreach(var b in extensionButtons)if(CanUse(b))
            {
                var label=b.GetComponentInChildren<TMP_Text>();
                var key=label?(label.textPreprocessor!=null?label.textPreprocessor.PreprocessText(label.text):label.text):b.name;
                var target=b;
                Option(key,()=>RestoreThenPress(target),true);
            }
        }
        void ShowSeasonRules(){Go(Page.Rules);}
        void BuildRules()
        {
            var explanations=source.transform.Find("Play menu/Explanations");
            if(!explanations)return;
            string[] paths={"Begginers","Local","GP1","GP2","GPFInal","Worlds","Legends ","Super","Mystery","Mega","Blind","GrandPrixSeason"};
            string[] labels={"入门组","地区组","大奖赛第一站","大奖赛第二站","大奖赛总决赛","世界锦标赛","传奇杯","超级杯","神秘杯","超级挑战杯","往届杯","赛季积分"};
            for(int i=0;i<paths.Length;i++)
            {
                var entry=explanations.Find(paths[i]);if(!entry)continue;
                int index=i;
                Option(labels[i],()=>{
                    var text=entry.Find("Text (TMP) (1)");
                    var native=text?text.GetComponent<TMP_Text>():null;
                    if(!native)return;
                    SkatingInterface.PrepareVisible(entry);
                    string value=native.textPreprocessor!=null?native.textPreprocessor.PreprocessText(native.text):native.text;
                    var points=entry.Find("grandPri Points Text");
                    if(points){var score=points.GetComponent<TMP_Text>();if(score)value+=" "+score.text;}
                    rulesTitle=labels[index];rulesBody=value;Go(Page.RuleDetail);
                },true);
            }
        }
        string rulesTitle,rulesBody;
        void BuildRuleDetail()
        {
            var t=Copy(auxPanel.transform,"Competition conditions",rulesBody??"",45,140,760,570,29,TextAnchor.MiddleLeft,Paper);
            t.textWrappingMode=TextWrappingModes.Normal;t.alignment=TextAlignmentOptions.TopLeft;
        }
    }
}

