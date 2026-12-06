using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FslVisual
{
    // Visual-only presentation of the native Menu loading scene. Timings never gate SceneManager.
    public sealed class BladeLoading : MonoBehaviour
    {
        const float ShowSeconds = 2.18f;
        const float FadeSeconds = .22f;
        const float Width = 1920f;
        const float Height = 1080f;
        internal const float Tau = 6.2831853f;
        string assets;
        int shownScene = -1;
        GameObject surface;
        CanvasGroup opacity;
        RectTransform photoPlane, titlePlane;
        RawImage title;
        Texture2D rink, regularTitle, compactTitle, englishWide, englishSmall;
        BladeShimmer cut, dots;
        double firstFrame;
        Coroutine firstPaint;
        bool initialized, compact;
        int lastWidth, lastHeight;
        readonly NativeBladePosters nativePosters = new NativeBladePosters();
        public static bool IsShowing { get; private set; }

        public void Initialize(string root)
        {
            if (initialized) return;
            initialized = true;
            assets = Path.Combine(root, "panorama_assets");
            ModLanguage.Changed += LanguageChanged;
            SceneManager.sceneLoaded += SceneOpened;
            SceneOpened(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        void SceneOpened(Scene scene, LoadSceneMode mode)
        {
            if (scene.IsValid() && (scene.name=="Menu" || scene.name=="Skating"))
            {
                try
                {
                    if (!rink) rink=Read("blade-rink.jpg");
                    if (!regularTitle) regularTitle=Read("blade-title.png");
                    if (!compactTitle) compactTitle=Read("blade-title-small.png");
                    EnsureEnglishTitles();
                    nativePosters.Bind(scene,rink,Wide,Small);
                }
                catch (Exception error) { Debug.LogWarning("[FSL] Native blade artwork unavailable: "+error.Message); }
            }
            if (scene.name != "Menu" || !scene.IsValid())
            {
                if (mode == LoadSceneMode.Single) Release();
                return;
            }
            if (shownScene == scene.handle) return;
            bool firstMenu = shownScene == -1;
            shownScene = scene.handle;
            if (!firstMenu && !GameObject.Find("Canvas/loading")) return;
            Release();
            try
            {
                if (!rink || !regularTitle || !compactTitle) throw new InvalidDataException("Blade textures unavailable.");
                surface = new GameObject("FSL Blade Loading", typeof(RectTransform), typeof(Canvas),
                    typeof(CanvasGroup), typeof(GraphicRaycaster));
                var original=GameObject.Find("Canvas");
                if (!original || !original.GetComponent<Canvas>()) throw new InvalidOperationException("Native Menu canvas unavailable.");
                Fill((RectTransform)surface.transform,original.transform);
                Canvas canvas = surface.GetComponent<Canvas>();
                // Inherit the native menu's screen projection. Its runtime strips the
                // root renderMode setter and defaults new standalone canvases to WorldSpace.
                canvas.overrideSorting=true;
                canvas.sortingOrder = 32760;
                opacity = surface.GetComponent<CanvasGroup>();
                opacity.ignoreParentGroups=true;
                // This overlay only intercepts a click while the boot image is visible.
                opacity.interactable = false;
                opacity.blocksRaycasts = true;
                photoPlane = MakePlane("Ice and blade",surface.transform);
                RawImage photo = ImageOn(photoPlane, "Ice", rink);
                photo.raycastTarget = true;
                cut = ShimmerOn(photoPlane, "Edge reflection", false);
                titlePlane = MakePlane("Lettering",surface.transform);
                title = ImageOn(titlePlane,"Title",Wide);
                dots = ShimmerOn(titlePlane, "Loading indicator", true);
                firstFrame = -1;
                lastWidth = lastHeight = -1;
                IsShowing = true;
                Draw(0);
                firstPaint = StartCoroutine(WaitForPaint());
                Debug.Log("[FSL] Blade loading visible in Menu.");
            }
            catch (Exception error)
            {
                Debug.LogWarning("[FSL] Blade loading unavailable: " + error.Message);
                Release();
            }
        }

        Texture2D Wide { get { return ModLanguage.English?englishWide:regularTitle; } }
        Texture2D Small { get { return ModLanguage.English?englishSmall:compactTitle; } }
        void EnsureEnglishTitles()
        {
            if(!ModLanguage.English)return;
            if(!englishWide)englishWide=Read("blade-title-en.png");
            if(!englishSmall)englishSmall=Read("blade-title-small-en.png");
        }
        void LanguageChanged()
        {
            EnsureEnglishTitles();
            nativePosters.SetTitles(Wide,Small);
            if(title)title.texture=compact?Small:Wide;
        }
        IEnumerator WaitForPaint()
        {
            // The first render can follow blocking initialization of the shipped game.
            yield return new WaitForEndOfFrame();
            firstFrame = Time.realtimeSinceStartupAsDouble;
            firstPaint = null;
        }

        void LateUpdate()
        {
            if (!surface) return;
            float elapsed = firstFrame < 0 ? 0f : (float)(Time.realtimeSinceStartupAsDouble - firstFrame);
            if (elapsed >= ShowSeconds)
            {
                Release();
                Debug.Log("[FSL] Blade loading complete.");
                return;
            }
            Draw(elapsed);
        }

        void Draw(float elapsed)
        {
            // The menu's own CanvasScaler sets its logical units independently of the window.
            Rect region=((RectTransform)surface.transform).rect;
            int w=Mathf.RoundToInt(region.width),h=Mathf.RoundToInt(region.height);
            if(w<1 || h<1){w=Screen.width;h=Screen.height;}
            float cover=Mathf.Max(w/Width,h/Height);
            if (w!=lastWidth || h!=lastHeight || compact!=(Screen.width<=750))
            {
                lastWidth=w; lastHeight=h;
                compact=Screen.width<=750;
                title.texture=compact?Small:Wide;
                titlePlane.localScale=Vector3.one*Mathf.Min(w/Width,h/Height);
            }
            float u=elapsed/2.4f;
            float zoom=1f+.0085f*(1f-Mathf.Cos(u*Tau));
            // Zoom around the point of blade contact, at 72% / 67% of the camera frame.
            photoPlane.localScale=Vector3.one*(cover*zoom);
            photoPlane.anchoredPosition=new Vector2(-.22f*Width*cover*(zoom-1f),
                                                    .17f*Height*cover*(zoom-1f));
            cut.Frame(u,false);
            dots.Frame(u,compact);
            opacity.alpha=1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(ShowSeconds-FadeSeconds,ShowSeconds,elapsed));
        }

        Texture2D Read(string file)
        {
            byte[] data=File.ReadAllBytes(Path.Combine(assets,file));
            var tex=new Texture2D(2,2,TextureFormat.RGBA32,false);
            if (!ImageConversion.LoadImage(tex,data,true))
            {
                Destroy(tex);
                throw new InvalidDataException(file);
            }
            tex.wrapMode=TextureWrapMode.Clamp;
            tex.filterMode=FilterMode.Bilinear;
            tex.name=file;
            return tex;
        }

        static RectTransform MakePlane(string name,Transform parent)
        {
            var obj=new GameObject(name,typeof(RectTransform));
            var rect=(RectTransform)obj.transform;
            rect.SetParent(parent,false);
            rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,.5f);
            rect.anchoredPosition=Vector2.zero;
            rect.sizeDelta=new Vector2(Width,Height);
            return rect;
        }
        static RawImage ImageOn(Transform parent,string name,Texture image)
        {
            var obj=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(RawImage));
            Fill((RectTransform)obj.transform,parent);
            RawImage raw=obj.GetComponent<RawImage>();
            raw.texture=image;
            raw.raycastTarget=false;
            return raw;
        }
        static BladeShimmer ShimmerOn(Transform parent,string name,bool isDots)
        {
            var obj=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(BladeShimmer));
            Fill((RectTransform)obj.transform,parent);
            var shine=obj.GetComponent<BladeShimmer>();
            shine.Dots=isDots;
            shine.raycastTarget=false;
            return shine;
        }
        static void Fill(RectTransform rect,Transform parent)
        {
            rect.SetParent(parent,false);
            rect.anchorMin=Vector2.zero; rect.anchorMax=Vector2.one;
            rect.offsetMin=rect.offsetMax=Vector2.zero;
        }
        void Release()
        {
            if (firstPaint!=null) { StopCoroutine(firstPaint); firstPaint=null; }
            if (surface) { surface.SetActive(false); Destroy(surface); }
            surface=null;
            IsShowing=false;
        }
        void OnDestroy()
        {
            ModLanguage.Changed-=LanguageChanged;
            if (initialized) SceneManager.sceneLoaded-=SceneOpened;
            Release();
            nativePosters.Restore();
            if (rink) Destroy(rink);
            if (regularTitle) Destroy(regularTitle);
            if (compactTitle) Destroy(compactTitle);
            if(englishWide) Destroy(englishWide);if(englishSmall) Destroy(englishSmall);
        }
    }

    internal sealed class BladeShimmer : MaskableGraphic
    {
        internal bool Dots;
        bool compact;
        float phase;
        internal void Frame(float u,bool small)
        {
            phase=u;
            compact=small;
            SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (Dots)
            {
                float x=ModLanguage.English?(compact?444.375f:342f):(compact?443.34f:341.31f), y=compact?907.97f:916.05f;
                float step=compact?14.344f:9.781f, size=compact?7.172f:4.891f;
                for(int i=0;i<3;i++)
                {
                    float alpha=.30f+.70f*(.5f+.5f*Mathf.Cos((phase*2f-i*.13f)*BladeLoading.Tau));
                    Dot(mesh,new Vector2(x+i*step+size*.5f-960f,540f-y-size*.5f),size*.5f,
                        new Color(.75f,.92f,.91f,alpha));
                }
                return;
            }
            float lead=(1f-Mathf.Pow(1f-phase,1.65f))*1.19f-.008f;
            float alphaScale=Mathf.Clamp01(Mathf.Min(phase*12f,(1f-phase)*9f));
            Stroke(mesh,lead,.115f,4.9f,new Color(.55f,.91f,1f,.39f*alphaScale));
            Stroke(mesh,lead,.087f,2.1f,new Color(.9f,.98f,1f,.96f*alphaScale));
        }
        static Vector2 Point(float t)
        {
            float b=1f-t,bb=b*b,tt=t*t;
            float x=-75f*bb*b+744f*bb*t+1935f*b*tt+974f*t*tt;
            float y=988f*bb*b+2928f*bb*t+2790f*b*tt+868f*t*tt;
            return new Vector2(x-960f,540f-y);
        }
        static void Stroke(VertexHelper mesh,float lead,float length,float thickness,Color color)
        {
            const int pieces=20;
            float first=Mathf.Clamp01(lead-length),last=Mathf.Clamp01(lead);
            if(last<=first) return;
            int start=mesh.currentVertCount;
            for(int i=0;i<=pieces;i++)
            {
                float t=Mathf.Lerp(first,last,i/(float)pieces);
                Vector2 at=Point(t);
                Vector2 tangent=(Point(t+.001f)-Point(t-.001f)).normalized;
                Vector2 normal=new Vector2(-tangent.y,tangent.x)*(.5f*thickness);
                Color c=color;
                float fraction=(t-(lead-length))/length;
                c.a*=Mathf.Clamp01(Mathf.Min(fraction*4f,(1f-fraction)*9f));
                mesh.AddVert(at+normal,c,Vector2.zero);
                mesh.AddVert(at-normal,c,Vector2.zero);
                if(i==0)continue;
                int j=start+2*i;
                mesh.AddTriangle(j-2,j-1,j);
                mesh.AddTriangle(j,j-1,j+1);
            }
        }
        static void Dot(VertexHelper mesh,Vector2 center,float radius,Color color)
        {
            int start=mesh.currentVertCount;
            mesh.AddVert(center,color,Vector2.zero);
            for(int i=0;i<=10;i++)
            {
                float angle=i*(BladeLoading.Tau/10f);
                mesh.AddVert(center+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius,color,Vector2.zero);
                if(i>0)mesh.AddTriangle(start,start+i+1,start+i);
            }
        }
    }
}
