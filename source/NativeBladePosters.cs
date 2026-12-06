using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FslVisual
{
    // The same stock illustration is also serialized into the rules screen and
    // two different native loading panels. Match each specific image and sprite.
    internal sealed class NativeBladePosters
    {
        struct Original { public Image image; public Color color; public Sprite sprite; }
        readonly List<Original> originals=new List<Original>();
        readonly List<GameObject> panels=new List<GameObject>();
        Sprite replacement;
        int handle=-1;

        internal void Bind(Scene scene,Texture2D rink,Texture2D title,Texture2D small)
        {
            if (scene.handle==handle) return;
            var roots=scene.GetRootGameObjects();
            Transform canvas=null;
            foreach (GameObject item in roots)
                if (item.name=="Canvas" && item.GetComponent<Canvas>()) {canvas=item.transform;break;}
            if (!canvas) return;
            ClearScene();
            handle=scene.handle;
            if (!replacement)
            {
                replacement=Sprite.Create(rink,new Rect(0,0,rink.width,rink.height),new Vector2(.5f,.5f),100);
                replacement.name="FSL blade photograph";
            }
            int count=0;
            if(scene.name=="Menu")
            {
                count+=Panel(canvas,"loading","Header 3",true,rink,title,small);
                count+=Panel(canvas,"LoadingScreen","iceskates2",true,rink,title,small);
            }
            if(scene.name=="Skating")
            {
                count+=Panel(canvas,"loading","header",true,rink,title,small);
                count+=Panel(canvas,"Menu","Header 3",false,rink,title,small);
                // Existing center gradient sits behind the actual rules and buttons. Its
                // decorative child is a translucent second copy of the full-screen poster.
                Image gradient=Match(canvas,"Menu/Image","gradient");
                Image inset=Match(canvas,"Menu/Image/Image","Header 3");
                if(gradient && inset)
                {
                    Track(gradient);Track(inset);
                    gradient.color=new Color32(26,62,76,250);
                    inset.color=new Color(1f,1f,1f,0f);
                }
            }
            Debug.Log("[FSL] Replaced "+count+" native loading/briefing backdrops in "+scene.name+".");
        }
        static Image Match(Transform canvas,string path,string expected)
        {
            var node=canvas.Find(path);
            Image im=node?node.GetComponent<Image>():null;
            return im && im.sprite && im.sprite.name==expected ? im : null;
        }
        void Track(Image image)
        {
            originals.Add(new Original {image=image,color=image.color,sprite=image.overrideSprite});
        }
        int Panel(Transform canvas,string path,string expected,bool loading,Texture rink,Texture title,Texture small)
        {
            Image image=Match(canvas,path,expected);
            if(!image)return 0;
            Track(image);
            image.overrideSprite=replacement;image.color=Color.white;
            var go=new GameObject("FSL Blade "+(loading?"transition":"briefing"),typeof(RectTransform),typeof(NativeBladePanel));
            var rect=(RectTransform)go.transform;
            rect.SetParent(image.transform,false);
            // On loading screens the design replaces the printed logo too. In the
            // briefing it must be below every interactive and informational sibling.
            rect.SetSiblingIndex(loading?image.transform.childCount-1:0);
            panels.Add(go);
            go.GetComponent<NativeBladePanel>().Setup((RectTransform)canvas,rink,loading?title:null,small);
            return 1;
        }
        internal void SetTitles(Texture wide,Texture small)
        {
            foreach(var item in panels)if(item)item.GetComponent<NativeBladePanel>().SetTitles(wide,small);
        }
        void ClearScene()
        {
            foreach(var p in panels)if(p){p.SetActive(false);Object.Destroy(p);}
            foreach(var o in originals)if(o.image){o.image.overrideSprite=o.sprite;o.image.color=o.color;}
            originals.Clear();panels.Clear();
        }
        internal void Restore()
        {
            ClearScene();
            if(replacement)Object.Destroy(replacement);
            replacement=null;handle=-1;
        }
    }

    internal sealed class NativeBladePanel : MonoBehaviour
    {
        RectTransform host,viewport,photo,titlePlane;
        RawImage caption;
        Texture wide,small;
        BladeShimmer cut,dots;
        double start;
        bool ready,screenText;
        int oldW,oldH;

        internal void Setup(RectTransform canvas,Texture rink,Texture title,Texture smallTitle)
        {
            viewport=canvas;
            host=(RectTransform)transform;
            host.anchorMin=host.anchorMax=host.pivot=new Vector2(.5f,.5f);
            photo=Plane("Photo",host);
            var image=photo.gameObject.AddComponent<RawImage>();
            image.texture=rink;image.raycastTarget=false;
            screenText=title!=null;
            if(screenText)
            {
                cut=MakeShimmer(photo,false);
                wide=title;small=smallTitle;
                titlePlane=Plane("Title",host);
                caption=titlePlane.gameObject.AddComponent<RawImage>();
                caption.raycastTarget=false;
                dots=MakeShimmer(titlePlane,true);
            }
            ready=true;
            Refresh();
        }
        internal void SetTitles(Texture regular,Texture compact)
        {
            if(!screenText)return;
            wide=regular;small=compact;
            if(caption)caption.texture=Screen.width<=750?small:wide;
        }
        static RectTransform Plane(string name,Transform parent)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer));
            var rect=(RectTransform)go.transform;rect.SetParent(parent,false);
            rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,.5f);
            rect.sizeDelta=new Vector2(1920,1080);rect.anchoredPosition=Vector2.zero;
            return rect;
        }
        static BladeShimmer MakeShimmer(Transform parent,bool isDots)
        {
            var rect=Plane(isDots?"Indicator":"Blade glint",parent);
            var graphic=rect.gameObject.AddComponent<BladeShimmer>();
            graphic.raycastTarget=false;graphic.Dots=isDots;return graphic;
        }
        void OnEnable(){start=Time.realtimeSinceStartupAsDouble;oldW=oldH=-1;}
        void LateUpdate()
        {
            if(!ready)return;
            if(screenText || oldW!=Screen.width || oldH!=Screen.height)Refresh();
        }
        void Refresh()
        {
            // The stock pre-skate root is larger than its canvas and offset downward.
            // Invert that transform so the blade always fills the actual viewport.
            var parent=(RectTransform)host.parent;
            Rect r=viewport.rect;
            Vector3 a=parent.InverseTransformPoint(viewport.TransformPoint(new Vector3(r.xMin,r.yMin,0)));
            Vector3 b=parent.InverseTransformPoint(viewport.TransformPoint(new Vector3(r.xMax,r.yMax,0)));
            Vector3 center=(a+b)*.5f;
            host.localPosition=center;
            float w=Mathf.Abs(b.x-a.x),h=Mathf.Abs(b.y-a.y);
            if(w<1 || h<1)return;
            oldW=Screen.width;oldH=Screen.height;
            float cover=Mathf.Max(w/1920f,h/1080f);
            float phase=screenText?(float)((Time.realtimeSinceStartupAsDouble-start)%2.4/2.4):0f;
            float zoom=screenText?1f+.0085f*(1f-Mathf.Cos(phase*BladeLoading.Tau)):1f;
            photo.localScale=Vector3.one*(cover*zoom);
            photo.anchoredPosition=new Vector2(-.22f*1920f*cover*(zoom-1f),.17f*1080f*cover*(zoom-1f));
            if(screenText)
            {
                bool compact=Screen.width<=750;
                caption.texture=compact?small:wide;
                titlePlane.localScale=Vector3.one*Mathf.Min(w/1920f,h/1080f);
                cut.Frame(phase,false);dots.Frame(phase,compact);
            }
        }
    }
}
