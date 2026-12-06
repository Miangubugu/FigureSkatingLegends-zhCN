using UnityEngine;
using Object = UnityEngine.Object;

namespace FslVisual
{
    internal static class VenueLight
    {
        private static GameObject projector;
        private static Sprite throwPattern;
        private static Texture2D irradiance;
        private static Material pass;

        // The stock ice shader has quantized bands and largely drops the two local lights.
        // Bake their soft footprint into one low-resolution world-space pass on the ice.
        // The actual spot lights shade the skater, boards and props from the same directions.
        public static void Attach(GameObject floor, Light warm, Light cool)
        {
            MeshRenderer baseRenderer = floor.GetComponent<MeshRenderer>();
            Shader shader = Shader.Find("Sprites/Default");
            if (!baseRenderer || !shader) return;
            Bounds bounds = baseRenderer.localBounds;
            if (bounds.size.x <= 0 || bounds.size.y <= 0) return;
            Vector3 warmLocal = floor.transform.InverseTransformPoint(warm.transform.position);
            Vector3 coolLocal = floor.transform.InverseTransformPoint(cool.transform.position);
            float wx = Mathf.Lerp(.5f,(warmLocal.x-bounds.min.x)/bounds.size.x,.46f);
            float cx = Mathf.Lerp(.5f,(coolLocal.x-bounds.min.x)/bounds.size.x,.75f);
            float wy = (warmLocal.y-bounds.min.y)/bounds.size.y;
            float cy = (coolLocal.y-bounds.min.y)/bounds.size.y;

            const int w = 192, h = 96;
            Color32[] pixels = new Color32[w*h];
            // The four corner quadrants feather to zero before the rounded rink boundary.
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
            {
                float u=(x+.5f)/w, v=(y+.5f)/h;
                float wGain = .42f * Spread(u,v,wx,wy+.022f,.18f,.40f,.42f);
                float cGain = .30f * Spread(u,v,cx,cy-.050f,.19f,.43f,-.48f);
                float sum=wGain+cGain;
                float edge=Mathf.Min(Mathf.Min(u,1f-u),Mathf.Min(v,1f-v));
                float cornerX=Mathf.Max(0f,(Mathf.Abs(u-.5f)-.255f)/.205f);
                float cornerY=Mathf.Max(0f,(Mathf.Abs(v-.5f)-.255f)/.205f);
                float inside=Mathf.SmoothStep(0f,1f,Mathf.Clamp01((1f-cornerX*cornerX-cornerY*cornerY)*4f));
                float alpha=sum*inside*Mathf.SmoothStep(0f,1f,Mathf.Clamp01(edge/.074f));
                Color hue=Color.Lerp(new Color(.635f,.785f,.905f), new Color(.982f,.909f,.793f),
                    wGain/Mathf.Max(.0001f,sum));
                hue.a=Mathf.Min(.48f,alpha);
                pixels[y*w+x]=(Color32)hue;
            }

            irradiance=new Texture2D(w,h,TextureFormat.RGBA32,true);
            irradiance.name="FSL overhead light falloff";
            irradiance.wrapMode=TextureWrapMode.Clamp;
            irradiance.filterMode=FilterMode.Trilinear;
            irradiance.SetPixels32(pixels);
            irradiance.Apply(true,false);
            throwPattern=Sprite.Create(irradiance,new Rect(0,0,w,h),new Vector2(.5f,.5f),
                100f,0,SpriteMeshType.FullRect);
            pass=new Material(shader);
            pass.name="FSL soft overhead throw";
            // Render ahead of the alpha-blended event emblem and all other transparent objects.
            // The stock sprite shader reads depth without writing it.
            pass.renderQueue=2451;
            projector=new GameObject("FSL venue lighting on ice");
            projector.layer=floor.layer;
            projector.transform.SetParent(floor.transform,false);
            projector.transform.localRotation=Quaternion.identity;
            Vector3 center=bounds.center;
            // The rink has an inset duplicate 5 cm above the main surface.
            center.z += .00064f;
            projector.transform.localPosition=center;
            projector.transform.localScale=new Vector3(bounds.size.x/(w*.01f),bounds.size.y/(h*.01f),1f);
            SpriteRenderer sprite=projector.AddComponent<SpriteRenderer>();
            sprite.sharedMaterial=pass;
            sprite.sprite=throwPattern;
            sprite.color=Color.white;
            Debug.Log("[FSL] Venue lighting placed from the two arena spot banks.");
        }

        private static float Spread(float u,float v,float cx,float cy,float rx,float ry,float lean)
        {
            float y=v-cy;
            float x=(u-cx-lean*y*.18f)/rx;
            y/=ry;
            float r=1f+.25f*(x*x+y*y);
            return 1f/(r*r);
        }

        public static void Clear()
        {
            if(projector) { projector.SetActive(false); Object.Destroy(projector); }
            if(pass) Object.Destroy(pass);
            if(throwPattern) Object.Destroy(throwPattern);
            if(irradiance) Object.Destroy(irradiance);
            projector=null; pass=null; throwPattern=null; irradiance=null;
        }
    }
}
