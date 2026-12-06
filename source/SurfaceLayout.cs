using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace FslVisual
{
    internal static partial class SkatingInterface
    {
        static void Remember(RectTransform rect)
        {
            if(rect && !Layouts.ContainsKey(rect))Layouts.Add(rect,new LayoutState(rect));
        }
        static void Place(Transform target,float x,float y,float w,float h)
        {
            var r=target as RectTransform;if(!r)return;Remember(r);
            r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);r.anchoredPosition=new Vector2(x,y);r.sizeDelta=new Vector2(w,h);
        }
        static void PageLayout(Transform root,string name)
        {
            if(name=="SpinsUi")
            {
                Transform tabs=root.Find("Panel");
                if(!tabs)return;
                string[] names={"Camel Spins","Sit Spins","Layback Spin","Combo Spins","ChoreoSpin"};
                for(int i=0;i<names.Length;i++) Place(tabs.Find(names[i]),(i-2)*79,-6,74,36);
            }
            if(name=="Music Menu")
            {
                var divider=root.Find("Panel");
                // This native panel is the divider between short and free programs.
                if(divider && divider.GetComponent<Image>())RememberColor(divider.GetComponent<Image>(),new Color(.62f,.85f,.79f,.45f));
                foreach(string group in new[]{"ShortProgram","Free Program"})
                {
                    var list=root.Find(group);if(!list)continue;
                    foreach(Transform row in list)
                    {
                        var r=row as RectTransform;if(!r || !row.GetComponent<Button>() || r.sizeDelta.x<60)continue;
                        Remember(r);r.sizeDelta=new Vector2(74,38);
                    }
                }
            }
            if(name=="Pause")
            {
                Transform settings=root.Find("SettingsUi");if(!settings)return;
                Transform graphics=settings.Find("Graphics");
                if(graphics)
                {
                    string[] quality={"Low","Medium","High"};
                    for(int i=0;i<3;i++)Place(graphics.Find(quality[i]),(i-1)*66,-17,60,24);
                }
            }
        }
        static void WardrobeLayout(Transform root)
        {
            foreach(string group in new[]{"WomanPanel","ManPanel"})
            {
                Transform panel=root.Find(group);if(!panel)continue;
                var bg=panel.GetComponent<Image>();if(bg)RememberColor(bg,new Color(.10f,.22f,.29f,0));
                foreach(Transform item in panel)
                {
                    int index;
                    if(!item.name.StartsWith("skin",StringComparison.OrdinalIgnoreCase) ||
                       !int.TryParse(item.name.Substring(4),out index) || index<1 || index>20)continue;
                    int slot=index-1;Place(item,-89+(slot%4)*80,116-(slot/4)*78,74,72);
                    var skin=item.GetComponent<Button>();if(skin)WardrobeCard(skin);
                    foreach(Transform content in item)
                    {
                        var txt=content.GetComponent<TMP_Text>();
                        if(txt)
                        {
                            Place(content,8,-25,39,16);
                            for(int j=0;j<content.childCount;j++)Place(content.GetChild(j),-26,0,17,15);
                        }
                        else if(content.GetComponent<Image>())
                        {
                            string key=SpriteName(content.GetComponent<Image>());
                            if(key.StartsWith("women",StringComparison.OrdinalIgnoreCase) || key.StartsWith("Female",StringComparison.OrdinalIgnoreCase) || key.StartsWith("Male",StringComparison.OrdinalIgnoreCase))
                                { Place(content,0,10,57,49);var im=content.GetComponent<Image>(); im.preserveAspect=true; }
                            else Place(content,0,-25,16,16);
                        }
                    }
                }
                foreach(Transform item in panel)
                {
                    if(item.GetComponent<TMP_Text>())Place(item,-65,178,154,30);
                    if(item.name.StartsWith("gender",StringComparison.OrdinalIgnoreCase))Place(item,30,179,17,17);
                }
            }
            if(wardrobe!=null)wardrobe.Restore();wardrobe=new WardrobePages(root);
            var dress=root.Find("WomanPanel/Dress");
            if(dress && !dress.Find("FSL category caption"))AddCaption(dress,"裙装",false);
            Place(root.Find("LoadFile1"),73,220,81,29);
            Place(root.Find("SaveFiles/SaveFile1"),202,-391,78,35);
            var random=root.Find("randomise");Place(random,-48,-221,117,35);
            if(random && !random.Find("FSL 随机造型"))
            {
                Place(random.Find("Image"),-43,0,21,21);
                var cost=random.Find("Text (TMP) (1)");Place(cost,39,0,26,20);
                if(cost)Place(cost.Find("Image"),-21,0,15,15);
                ScoreCaption(random,"随机造型",28,-9,43);
            }
            Place(root.Find("randomise Edit(1)"),63,-221,65,35);
        }
        static void ApplyTypography(TMP_Text t,Transform root,Button button,bool dark,bool editing)
        {
            string section=root.name.Trim();
            if(editing){if(dark)t.color=Paper;return;}
            if(!dark)return;
            Color original=t.color;float alpha=original.a;
            if(section=="ScoreUi" && (t.name=="BV SCORE" || t.name=="GOE SCORE")) return;
            bool markupColor=StrongTint(original);
            // Keep warm penalties, green bonuses and native state signaling legible on navy.
            Color tone=markupColor?Color.Lerp(original,Paper,.47f):Paper;
            tone.a=alpha;t.color=tone;
            if(section=="CharacterUi" && t.transform.parent && (t.transform.parent.name=="WomanPanel" || t.transform.parent.name=="ManPanel"))
            {
                t.fontStyle|=FontStyles.Bold;t.enableAutoSizing=true;t.fontSizeMin=18;t.fontSizeMax=24;t.alignment=TextAlignmentOptions.MidlineLeft;return;
            }
            if(button)
            {
                bool direct=t.transform.parent==button.transform;
                if(direct && section=="CharacterUi" && t.name.StartsWith("Price",StringComparison.OrdinalIgnoreCase) &&
                   button.name.StartsWith("skin",StringComparison.OrdinalIgnoreCase) && button.transform.parent &&
                   (button.transform.parent.name=="WomanPanel" || button.transform.parent.name=="ManPanel"))
                {
                    t.fontSize=14;t.enableAutoSizing=true;t.fontSizeMin=11;t.fontSizeMax=14;t.margin=Vector4.zero;
                    t.alignment=TextAlignmentOptions.Center;t.color=Paper;return;
                }
                if(direct && section=="CharacterUi" && !string.IsNullOrEmpty(t.text) && char.IsDigit(t.text[0]) && button.transform.parent &&
                   button.transform.parent.name!="WomanPanel" && button.transform.parent.name!="ManPanel" && button.name!="randomise")
                {
                    var r0=t.rectTransform;
                    if(r0.sizeDelta.x>0 && r0.sizeDelta.x<28)
                    {
                        Remember(r0);r0.sizeDelta=new Vector2(29,19);r0.anchoredPosition=new Vector2(15,0);
                        for(int i=0;i<r0.childCount;i++)if(r0.GetChild(i).GetComponent<Image>())Place(r0.GetChild(i),0,13,12,10);
                        t.enableAutoSizing=true;t.fontSizeMin=8;t.fontSizeMax=12;t.margin=Vector4.zero;t.alignment=TextAlignmentOptions.Center;t.color=Paper;
                        return;
                    }
                }
                if(!direct)return;
                var r=t.rectTransform;
                float width=r.rect.width,height=r.rect.height;
                bool full=(r.anchorMin==Vector2.zero && r.anchorMax==Vector2.one);
                if(full && width>32 && height>16)
                {
                    int length=string.IsNullOrEmpty(t.text)?0:t.text.Length;
                    float maxPoint=length>48?16:19;
                    t.enableAutoSizing=true;
                    t.fontSizeMax=Mathf.Min(maxPoint,Mathf.Max(12,Mathf.Min(t.fontSizeMax,height*.67f)));
                    t.fontSizeMin=Mathf.Min(t.fontSizeMax,Mathf.Max(8,Mathf.Min(11,height*.38f)));
                    t.margin=new Vector4(Mathf.Min(4,width*.04f),1,Mathf.Min(4,width*.04f),1);
                    if(length<44){t.fontStyle|=FontStyles.Bold;t.alignment=TextAlignmentOptions.Center;}
                }
                return;
            }
            if(t.transform.parent==root && (section=="CharacterUi" || section=="PosesUi" || section=="Music Menu" || section=="CoachesUI") &&
               t.name=="Text (TMP)" || section=="RecordsUI" && t.name=="recordsName" || section=="CompetitonScreen" && t.name=="Results" ||
               section=="Pause" && t.name=="Title")
            {
                t.fontStyle|=FontStyles.Bold;t.enableAutoSizing=true;t.fontSizeMin=17;t.fontSizeMax=25;t.color=Paper;
            }
        }
    }
}
