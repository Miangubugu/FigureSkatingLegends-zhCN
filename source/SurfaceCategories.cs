using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UObject=UnityEngine.Object;

namespace FslVisual
{
    internal static partial class SkatingInterface
    {
        static WardrobePages wardrobe;
        static readonly string[] CategoryNames={"SkinsUi","HairUi","Shirt Ui","PantsUi","Skates Ui","TrailUi","Texture Ui","PropsUi","SkirtUI"};
        sealed class Layer
        {
            readonly CanvasGroup group;readonly bool created,interact,block;readonly float alpha;
            internal Layer(Transform host)
            {
                var prior=host.GetComponent<CanvasGroup>();created=!prior;
                group=prior?prior:host.gameObject.AddComponent<CanvasGroup>();
                alpha=group.alpha;interact=group.interactable;block=group.blocksRaycasts;
            }
            internal void Show(bool visible)
            {
                if(!group)return;group.alpha=visible?alpha:0;group.interactable=visible&&interact;group.blocksRaycasts=visible&&block;
            }
            internal void Restore(){Show(true);if(group && created)UObject.Destroy(group);}
        }
        sealed class WardrobePages
        {
            internal readonly Transform Root;
            readonly List<Transform> pages=new List<Transform>();
            readonly List<Layer> underlay=new List<Layer>();
            readonly GameObject back;
            Component native;
            int shown=-2;
            internal WardrobePages(Transform root)
            {
                Root=root;
                foreach(string cat in CategoryNames)
                {
                    var r=root.Find(cat) as RectTransform;if(!r)continue;pages.Add(r);Remember(r);
                    float h=r.sizeDelta.y,scale=Mathf.Min(.94f,394f/Mathf.Max(1,h));
                    r.localScale=new Vector3(scale,scale,1);
                    r.sizeDelta=new Vector2(350/scale,h);r.anchoredPosition=new Vector2(-43,204-h*scale/2);
                    var image=r.GetComponent<Image>();
                    if(image)
                    {
                        SetSurface(image,Inset,false);image.color=new Color32(23,45,59,255);
                    }
                    foreach(var button in r.GetComponentsInChildren<Button>(true))
                    {
                        var direct=button.transform.Find("Image");
                        if(direct && direct.GetComponent<Image>() && button.targetGraphic is Image &&
                           SpriteName((Image)button.targetGraphic)=="button")WardrobeCard(button);
                    }
                }
                foreach(string name in new[]{"WomanPanel","ManPanel"})
                {
                    Transform gallery=root.Find(name);if(!gallery)continue;
                    foreach(Transform item in gallery)
                    {
                        if(item.name.StartsWith("skin",StringComparison.OrdinalIgnoreCase) ||
                           item.name.StartsWith("gender",StringComparison.OrdinalIgnoreCase) || item.GetComponent<TMP_Text>())
                            underlay.Add(new Layer(item));
                    }
                }
                // The source button calls changeSkin.closeAllUi; resolve the same
                // scene-owned receiver without binding this mod to Assembly-CSharp.
                Type receiver=Type.GetType("changeSkin, Assembly-CSharp");
                if(receiver!=null)foreach(var host in root.gameObject.scene.GetRootGameObjects())
                {
                    native=host.GetComponentInChildren(receiver,true);
                    if(native)break;
                }
                back=new GameObject("FSL Wardrobe presets",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image),typeof(Button));
                var rect=(RectTransform)back.transform;rect.SetParent(root,false);
                rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,.5f);rect.anchoredPosition=new Vector2(-142,230);rect.sizeDelta=new Vector2(116,30);
                var plateImage=back.GetComponent<Image>();plateImage.sprite=plate;plateImage.type=Image.Type.Sliced;plateImage.color=Color.white;
                var b=back.GetComponent<Button>();b.targetGraphic=plateImage;
                var colors=b.colors;colors.normalColor=Tile;colors.highlightedColor=new Color32(62,100,109,255);colors.selectedColor=colors.highlightedColor;ApplyInitialPalette(b,colors);
                b.onClick.AddListener(Return);
                var label=new GameObject("FSL Preset label",typeof(RectTransform),typeof(CanvasRenderer),typeof(TextMeshProUGUI));
                var lr=(RectTransform)label.transform;lr.SetParent(rect,false);lr.anchorMin=Vector2.zero;lr.anchorMax=Vector2.one;lr.offsetMin=lr.offsetMax=Vector2.zero;
                var text=label.GetComponent<TextMeshProUGUI>();text.font=font;text.fontSize=15;text.color=Paper;
                text.alignment=TextAlignmentOptions.Center;ModLanguage.Bind(text);text.text="返回造型预设";text.raycastTarget=false;
                Update();
            }
            void Return()
            {
                if(native)native.SendMessage("closeAllUi",null,SendMessageOptions.DontRequireReceiver);
                else foreach(Transform page in pages)if(page)page.gameObject.SetActive(false);
                Update();
            }
            internal void Update()
            {
                if(!Root || !Root.gameObject.activeInHierarchy)return;
                int next=-1;for(int i=0;i<pages.Count;i++)if(pages[i] && pages[i].gameObject.activeSelf){next=i;break;}
                if(next==shown)return;shown=next;
                foreach(var layer in underlay)layer.Show(next<0);
                if(back)back.SetActive(next>=0);
            }
            internal void Restore()
            {
                foreach(var l in underlay)l.Restore();
                if(back){back.SetActive(false);UObject.Destroy(back);}
            }
        }
    }
}
