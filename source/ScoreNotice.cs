using System;
using System.Collections.Generic;
using LapinerTools.uMyGUI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UObject=UnityEngine.Object;

namespace FslVisual
{
    internal sealed class ScoreNotice : IDisposable
    {
        internal static bool Active {get;private set;}
        ManagerScript manager;
        Placement placement;
        int sceneHandle=-1;

        internal void Refresh()
        {
            var scene=SceneManager.GetActiveScene();
            if(sceneHandle!=scene.handle){Dispose();sceneHandle=scene.handle;}
            if(scene.name!="Skating" || !scene.isLoaded)return;
            var messages=uMyGUI_PopupManager.IsInstanceSet?uMyGUI_PopupManager.Instance.Popups:null;
            uMyGUI_PopupText notice=null;
            if(messages!=null)
            {
                foreach(var item in messages)
                {
                    var p=item as uMyGUI_PopupText;
                    if(!p || !p.IsShown)continue;
                    var head=p.transform.Find("BG/Separator/Head");
                    var title=head?head.GetComponent<Text>():null;
                    if(!title)continue;
                    string text=title.text;
                    if(text=="New Record" || text=="Steam Error" || text=="新纪录" || text=="Steam 错误")
                        {notice=p;break;}
                }
            }
            if(!notice){Active=false;if(placement!=null)placement.Return();return;}
            if(!manager)manager=UObject.FindFirstObjectByType<ManagerScript>();
            if(!manager || !manager.totalTechText)return;
            var canvas=manager.totalTechText.GetComponentInParent<Canvas>(true);
            if(!canvas || !canvas.rootCanvas || canvas.rootCanvas.renderMode==RenderMode.WorldSpace)return;
            canvas=canvas.rootCanvas;
            if(placement==null || placement.Popup!=notice)
            {
                if(placement!=null)placement.Dispose();
                placement=new Placement(notice);
            }
            placement.Show(canvas);
            Active=placement.Placed;
        }

        public void Dispose()
        {
            if(placement!=null)placement.Dispose();
            placement=null;manager=null;Active=false;
        }

        sealed class Placement : IDisposable
        {
            internal readonly uMyGUI_PopupText Popup;
            internal bool Placed {get;private set;}
            readonly RectTransform rect;
            readonly Canvas canvas;
            readonly GraphicRaycaster caster;
            readonly bool addedCanvas,addedCaster;
            readonly Button ok;
            Transform oldParent;
            GameObject previousFocus;
            int oldIndex,oldOrder,oldLayer;
            bool oldSorting,oldCanvas,oldCaster;
            Vector2 min,max,pivot,size;
            Vector3 position,scale;
            Quaternion rotation;
            Skin skin;

            internal Placement(uMyGUI_PopupText notice)
            {
                Popup=notice;rect=notice.transform as RectTransform;
                var okTransform=notice.transform.Find("BG/btns/okBtn");
                ok=okTransform?okTransform.GetComponent<Button>():null;
                canvas=notice.GetComponent<Canvas>();addedCanvas=!canvas;
                if(addedCanvas)canvas=notice.gameObject.AddComponent<Canvas>();
                caster=notice.GetComponent<GraphicRaycaster>();addedCaster=!caster;
                if(addedCaster)caster=notice.gameObject.AddComponent<GraphicRaycaster>();
            }

            internal void Show(Canvas target)
            {
                if(!rect || !Popup || !canvas || !caster)return;
                if(!Placed)
                {
                    oldParent=rect.parent;oldIndex=rect.GetSiblingIndex();
                    min=rect.anchorMin;max=rect.anchorMax;pivot=rect.pivot;size=rect.sizeDelta;
                    position=rect.anchoredPosition3D;scale=rect.localScale;rotation=rect.localRotation;
                    oldCanvas=canvas.enabled;oldCaster=caster.enabled;oldSorting=canvas.overrideSorting;
                    oldOrder=canvas.sortingOrder;oldLayer=canvas.sortingLayerID;
                    if(EventSystem.current)previousFocus=EventSystem.current.currentSelectedGameObject;
                    rect.SetParent(target.transform,false);rect.SetAsLastSibling();
                    rect.localRotation=Quaternion.identity;rect.localScale=Vector3.one;
                    rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.pivot=new Vector2(.5f,.5f);
                    rect.sizeDelta=Vector2.zero;rect.anchoredPosition3D=Vector3.zero;
                    canvas.enabled=true;canvas.overrideSorting=true;canvas.sortingLayerID=target.sortingLayerID;canvas.sortingOrder=2000;
                    caster.enabled=true;Placed=true;
                    SkatingInterface.PrepareNotice(Popup);
                    skin=Skin.Create(Popup,ok);
                }
                if(skin!=null)skin.Refresh();
                if(ok && ok.isActiveAndEnabled && ok.IsInteractable() && EventSystem.current)
                {
                    var focus=EventSystem.current.currentSelectedGameObject;
                    if(!focus || !focus.transform.IsChildOf(rect))EventSystem.current.SetSelectedGameObject(ok.gameObject);
                }
            }

            internal void Return()
            {
                if(!Placed)return;
                Placed=false;
                if(skin!=null){skin.Dispose();skin=null;}
                if(!rect)return;
                rect.SetParent(oldParent?oldParent:null,false);
                if(oldParent)rect.SetSiblingIndex(Mathf.Min(oldIndex,oldParent.childCount-1));
                rect.anchorMin=min;rect.anchorMax=max;rect.pivot=pivot;rect.sizeDelta=size;
                rect.anchoredPosition3D=position;rect.localScale=scale;rect.localRotation=rotation;
                canvas.sortingLayerID=oldLayer;canvas.sortingOrder=oldOrder;canvas.overrideSorting=oldSorting;
                canvas.enabled=!addedCanvas && oldCanvas;caster.enabled=!addedCaster && oldCaster;
                var es=EventSystem.current;
                if(es && previousFocus && previousFocus.activeInHierarchy && !previousFocus.transform.IsChildOf(rect) &&
                    (!es.currentSelectedGameObject || es.currentSelectedGameObject.transform.IsChildOf(rect)))
                    es.SetSelectedGameObject(previousFocus);
                previousFocus=null;
            }

            public void Dispose()
            {
                Return();
                if(addedCaster && caster)UObject.Destroy(caster);
                if(addedCanvas && canvas)UObject.Destroy(canvas);
            }
        }

        sealed class Skin : IDisposable
        {
            static readonly Color32 Ink=new Color32(16,35,45,255),Panel=new Color32(26,50,62,255),
                Paper=new Color32(241,248,247,255),Quiet=new Color32(205,222,223,255),Mint=new Color32(170,231,209,255);
            readonly List<Action> restore=new List<Action>();
            readonly uMyGUI_PopupText popup;
            readonly RectTransform screen,bg,buttons,button;
            readonly Text nativeHead,nativeBody,nativeOK;
            readonly Button ok;
            RectTransform design,viewport;
            TextMeshProUGUI heading,body,caption;
            ScrollRect scroll;
            Image scrollHit;
            string lastHead,lastBody,lastOK;
            Vector2 screenSize;

            Skin(uMyGUI_PopupText p,Button b)
            {
                popup=p;screen=(RectTransform)p.transform;ok=b;
                bg=(RectTransform)p.transform.Find("BG");button=(RectTransform)b.transform;buttons=button.parent as RectTransform;
                nativeHead=bg.Find("Separator/Head").GetComponent<Text>();nativeBody=bg.Find("Body").GetComponent<Text>();
                var nativeLabel=button.Find("Text");nativeOK=nativeLabel?nativeLabel.GetComponent<Text>():null;
            }

            internal static Skin Create(uMyGUI_PopupText p,Button b)
            {
                if(!b || !SkatingInterface.ChineseFont || !p.transform.Find("BG/Body") || !p.transform.Find("BG/Separator/Head"))return null;
                var value=new Skin(p,b);
                if(!value.nativeHead || !value.nativeBody || !value.nativeOK || !value.buttons)return null;
                try{value.Build();return value;}
                catch(Exception e){value.Dispose();Debug.LogWarning("[FSL UI] Notification style: "+e.Message);return null;}
            }

            void Remember(RectTransform r)
            {
                var min=r.anchorMin;var max=r.anchorMax;var p=r.pivot;var pos=r.anchoredPosition3D;var size=r.sizeDelta;
                restore.Add(delegate{if(r){r.anchorMin=min;r.anchorMax=max;r.pivot=p;r.sizeDelta=size;r.anchoredPosition3D=pos;}});
            }
            void Hide(Behaviour component)
            {
                if(!component || !component.enabled)return;
                component.enabled=false;restore.Add(delegate{if(component)component.enabled=true;});
            }
            void Flat(Image image,Color color)
            {
                if(!image)return;
                var sprite=image.sprite;var previous=image.overrideSprite;var type=image.type;var tone=image.color;
                restore.Add(delegate{if(image){image.sprite=sprite;image.overrideSprite=previous;image.type=type;image.color=tone;}});
                image.sprite=null;image.overrideSprite=null;image.type=Image.Type.Simple;image.color=color;
            }

            void Build()
            {
                Remember(bg);Remember(buttons);Remember(button);
                foreach(var g in bg.GetComponentsInChildren<LayoutGroup>(true))Hide(g);
                foreach(var g in bg.GetComponentsInChildren<ContentSizeFitter>(true))Hide(g);
                foreach(var g in bg.GetComponentsInChildren<Shadow>(true))Hide(g);
                foreach(var text in new[]{nativeHead,nativeBody,nativeOK})
                {
                    foreach(var copy in text.GetComponentsInChildren<TMP_Text>(true))Hide(copy);
                    Hide(text);
                }
                Flat(bg.GetComponent<Image>(),Panel);
                Hide(bg.Find("Separator").GetComponent<Image>());
                Flat(ok.targetGraphic as Image,Color.white);
                var colors=ok.colors;var transition=ok.transition;
                restore.Add(delegate{if(ok){ok.transition=transition;ok.colors=colors;}});
                var c=colors;c.normalColor=Mint;c.selectedColor=new Color32(188,239,221,255);
                c.highlightedColor=new Color32(201,246,227,255);c.pressedColor=new Color32(144,209,188,255);
                c.colorMultiplier=1;c.fadeDuration=.06f;ok.transition=Selectable.Transition.ColorTint;ok.colors=c;
                design=Rect(bg,"FSL score message");
                heading=Label(design,"Title",28,Paper,true);
                viewport=Rect(design,"Message");scrollHit=viewport.gameObject.AddComponent<Image>();
                scrollHit.color=Color.clear;viewport.gameObject.AddComponent<RectMask2D>();
                scroll=viewport.gameObject.AddComponent<ScrollRect>();scroll.viewport=viewport;scroll.horizontal=false;
                scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=30;
                body=Label(viewport,"Content",19,Quiet,false);body.textWrappingMode=TextWrappingModes.Normal;
                scroll.content=body.rectTransform;
                caption=Label(button,"FSL confirm label",19,Ink,true);caption.alignment=TextAlignmentOptions.Center;
                caption.rectTransform.anchorMin=Vector2.zero;caption.rectTransform.anchorMax=Vector2.one;
                caption.rectTransform.offsetMin=caption.rectTransform.offsetMax=Vector2.zero;
                var rule=Rect(design,"Rule");Place(rule,28,18,31,2);var im=rule.gameObject.AddComponent<Image>();im.color=Mint;im.raycastTarget=false;
            }

            static RectTransform Rect(Transform parent,string id)
            {
                var r=(RectTransform)new GameObject(id,typeof(RectTransform)).transform;r.SetParent(parent,false);return r;
            }
            static void Place(RectTransform r,float x,float y,float w,float h)
            {
                r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);
            }
            static TextMeshProUGUI Label(Transform p,string id,float point,Color c,bool bold)
            {
                var t=Rect(p,id).gameObject.AddComponent<TextMeshProUGUI>();
                t.font=SkatingInterface.ChineseFont;t.fontSize=point;t.color=c;t.raycastTarget=false;t.richText=false;
                t.fontStyle=bold?FontStyles.Bold:FontStyles.Normal;t.alignment=TextAlignmentOptions.TopLeft;
                t.textWrappingMode=TextWrappingModes.NoWrap;t.overflowMode=TextOverflowModes.Overflow;
                return t;
            }
            static string Rendered(Text t)
            {
                var child=t.transform.Find("FSL notification text");var fallback=child?child.GetComponent<TMP_Text>():null;
                return fallback?fallback.text:t.text;
            }

            internal void Refresh()
            {
                if(!screen || !design)return;
                var size=screen.rect.size;
                if(lastHead==nativeHead.text && lastBody==nativeBody.text && lastOK==nativeOK.text && size==screenSize)return;
                SkatingInterface.PrepareNotice(popup);
                lastHead=nativeHead.text;lastBody=nativeBody.text;lastOK=nativeOK.text;screenSize=size;
                float unit=Mathf.Min(size.x/1280f,size.y/720f);
                if(unit<=0)return;
                float width=Mathf.Min(446,size.x/unit-40),inner=width-56;
                heading.text=Rendered(nativeHead);caption.text=Rendered(nativeOK);
                body.richText=heading.text=="新纪录" || heading.text=="New Record";
                var message=Rendered(nativeBody)??"";
                body.text=body.richText?message.Replace("<color=green>","<color=#AAE7D1>").Replace("<color=red>","<color=#FFAB99>"):message;
                float full=Mathf.Max(31,Mathf.Ceil(body.GetPreferredValues(body.text,inner,16000f).y)+4);
                float available=Mathf.Max(54,Mathf.Min(330,size.y/unit-235));
                float height=Mathf.Min(full,available),panelHeight=height+153;
                bg.anchorMin=bg.anchorMax=bg.pivot=new Vector2(.5f,.5f);bg.anchoredPosition=Vector2.zero;bg.sizeDelta=new Vector2(width,panelHeight)*unit;
                Place(design,0,0,width,panelHeight);design.localScale=new Vector3(unit,unit,1);
                Place(heading.rectTransform,28,28,inner,40);
                bool overflow=full>height;
                scroll.StopMovement();scroll.content=null;
                body.rectTransform.SetParent(overflow?viewport:design,false);
                viewport.gameObject.SetActive(overflow);
                if(overflow)
                {
                    Place(viewport,28,80,inner,height);Place(body.rectTransform,0,0,inner,full);
                    scroll.vertical=true;scrollHit.raycastTarget=true;scroll.content=body.rectTransform;
                }
                else Place(body.rectTransform,28,80,inner,full);
                Place(buttons,(width-130)*unit,(panelHeight-60)*unit,102*unit,38*unit);
                button.anchorMin=Vector2.zero;button.anchorMax=Vector2.one;button.offsetMin=button.offsetMax=Vector2.zero;
                caption.fontSize=19*unit;
            }

            public void Dispose()
            {
                if(design){design.gameObject.SetActive(false);UObject.Destroy(design.gameObject);}
                if(caption){caption.gameObject.SetActive(false);UObject.Destroy(caption.gameObject);}
                for(int i=restore.Count-1;i>=0;i--)restore[i]();
                restore.Clear();
            }
        }
    }
}
