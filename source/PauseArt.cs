using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace FslVisual
{
    internal static class PauseArt
    {
        static Texture2D sheet;
        static Sprite pill;
        static readonly Dictionary<string,Sprite> icons=new Dictionary<string,Sprite>();

        internal static void Sheet(RectTransform parent)
        {
            if(!sheet)sheet=MakeSheet();
            var layer=Full(parent,"Rink tint");
            layer.SetAsFirstSibling();
            var image=layer.gameObject.AddComponent<RawImage>();
            image.texture=sheet;image.raycastTarget=false;
        }
        internal static void Pill(Image target)
        {
            if(!target)return;
            if(!pill)
            {
                const int size=48;
                var pixels=new Color32[size*size];
                for(int y=0;y<size;y++)for(int x=0;x<size;x++)
                {
                    float dx=Mathf.Max(Mathf.Abs(x+.5f-size*.5f)-3f,0);
                    float dy=Mathf.Max(Mathf.Abs(y+.5f-size*.5f)-3f,0);
                    float coverage=Mathf.Clamp01(20.5f-Mathf.Sqrt(dx*dx+dy*dy));
                    pixels[y*size+x]=new Color32(255,255,255,(byte)(255*coverage));
                }
                var tex=Bitmap("Rounded control",size,size,pixels);
                pill=Sprite.Create(tex,new Rect(0,0,size,size),new Vector2(.5f,.5f),200,0,SpriteMeshType.FullRect,new Vector4(22,22,22,22));
                pill.name="FSL rounded control";
            }
            target.sprite=pill;target.type=Image.Type.Sliced;
        }

        internal static void Icon(RectTransform parent,string kind,Color color)
        {
            if(!parent || string.IsNullOrEmpty(kind))return;
            string key=kind.ToLowerInvariant();
            Sprite sprite;
            if(!icons.TryGetValue(key,out sprite) || !sprite)
            {
                sprite=MakeIcon(key);if(!sprite)return;
                icons[key]=sprite;
            }
            var icon=Full(parent,"Pause "+key+" symbol").gameObject.AddComponent<Image>();
            icon.sprite=sprite;icon.color=color;icon.preserveAspect=true;icon.raycastTarget=false;
        }

        static RectTransform New(Transform parent,string name)
        {
            var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            r.SetParent(parent,false);return r;
        }

        static RectTransform Full(Transform parent,string name)
        {
            var r=New(parent,name);
            r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;
            return r;
        }

        static Texture2D Bitmap(string name,int w,int h,Color32[] pixels)
        {
            var t=new Texture2D(w,h,TextureFormat.RGBA32,false);
            t.name="FSL Pause "+name;t.filterMode=FilterMode.Bilinear;t.wrapMode=TextureWrapMode.Clamp;
            t.SetPixels32(pixels);t.Apply(false,true);return t;
        }

        static Texture2D MakeSheet()
        {
            const int width=280;
            const float featherStart=485f/560f;
            var pixels=new Color32[width];
            for(int x=0;x<width;x++)
            {
                float u=x/(width-1f);
                float body=Mathf.SmoothStep(0,1,u/featherStart);
                float fade=Mathf.SmoothStep(0,1,Mathf.InverseLerp(featherStart,1,u));
                pixels[x]=new Color32((byte)Mathf.Lerp(9,13,body),(byte)Mathf.Lerp(32,45,body),
                    (byte)Mathf.Lerp(44,58,body),(byte)(255*Mathf.Lerp(.89f,.8f,body)*(1-fade)));
            }
            return Bitmap("Rink tint",width,1,pixels);
        }
        // Draft the five symbols on a 22-unit grid, rasterized at 3x to keep thin diagonals smooth.
        static Sprite MakeIcon(string key)
        {
            const int size=66;
            var pix=new Color32[size*size];
            switch(key)
            {
                case "hud":
                    Stroke(pix,7,4, 3,4, 3,9);Stroke(pix,15,4, 19,4, 19,9);
                    Stroke(pix,3,13, 3,18, 7,18);Stroke(pix,19,13, 19,18, 15,18);
                    Stroke(pix,7,10, 15,10);Stroke(pix,7,13, 12,13);
                    break;
                case "audio":
                    Stroke(pix,3,9, 6,9, 11,5, 11,17, 6,13, 3,13, 3,9);
                    Stroke(pix,14,8, 15.2f,9.4f, 15.6f,11, 15.2f,12.6f, 14,14);
                    Stroke(pix,16.7f,5.6f, 18.4f,8, 19,11, 18.4f,14, 16.7f,16.4f);
                    break;
                case "graphics":
                    Stroke(pix,5,4, 17,4, 19,6, 19,16, 17,18, 5,18, 3,16, 3,6, 5,4);
                    Stroke(pix,4,15, 8.7f,10.3f, 13,14.5f, 15.3f,12.2f, 18,15);
                    Stroke(pix,14,8, 14.7f,8);
                    break;
                case "controls":
                    Stroke(pix,3,7, 6,7);Stroke(pix,11,7, 19,7);
                    Stroke(pix,8.5f,4.5f, 11,7, 8.5f,9.5f, 6,7, 8.5f,4.5f);
                    Stroke(pix,3,15, 11,15);Stroke(pix,16,15, 19,15);
                    Stroke(pix,13.5f,12.5f, 16,15, 13.5f,17.5f, 11,15, 13.5f,12.5f);
                    break;
                case "practice":
                    Stroke(pix,6,4, 11.6f,4, 12,8, 15,10, 18.5f,11, 19,13, 17,14, 5,14, 6,4);
                    Stroke(pix,8,14, 8,17);Stroke(pix,15,14, 15,17);
                    Stroke(pix,3,16, 4.5f,17.5f, 16.5f,17.5f, 19,16);
                    break;
                default:return null;
            }
            var texture=Bitmap(key,size,size,pix);
            var sprite=Sprite.Create(texture,new Rect(0,0,size,size),new Vector2(.5f,.5f),100);
            sprite.name="FSL Pause "+key;return sprite;
        }

        static void Stroke(Color32[] pixels,params float[] points)
        {
            const int size=66;
            const float scale=3f,radius=2.3f;
            for(int i=2;i<points.Length;i+=2)
            {
                float ax=scale*points[i-2],ay=scale*(22-points[i-1]);
                float bx=scale*points[i],by=scale*(22-points[i+1]);
                float dx=bx-ax,dy=by-ay,length=dx*dx+dy*dy;
                int left=Mathf.Max(0,Mathf.FloorToInt(Mathf.Min(ax,bx)-3)),right=Mathf.Min(size-1,Mathf.CeilToInt(Mathf.Max(ax,bx)+3));
                int bottom=Mathf.Max(0,Mathf.FloorToInt(Mathf.Min(ay,by)-3)),top=Mathf.Min(size-1,Mathf.CeilToInt(Mathf.Max(ay,by)+3));
                for(int y=bottom;y<=top;y++)for(int x=left;x<=right;x++)
                {
                    float tx=x+.5f-ax,ty=y+.5f-ay;
                    float along=Mathf.Clamp01((tx*dx+ty*dy)/length);
                    tx-=along*dx;ty-=along*dy;
                    byte a=(byte)(255*Mathf.Clamp01(radius+.5f-Mathf.Sqrt(tx*tx+ty*ty)));
                    int index=y*size+x;
                    if(a>pixels[index].a)pixels[index]=new Color32(255,255,255,a);
                }
            }
        }
    }
}
