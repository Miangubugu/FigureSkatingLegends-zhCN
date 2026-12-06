using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FslVisual
{
    internal static class SkatingLighting
    {
        private const string IceShader = "Custom/LowPolyIceReflectiveShadows";
        private static readonly List<LightState> lights = new List<LightState>();
        private static readonly List<RendererTint> tints = new List<RendererTint>();
        private static readonly Dictionary<Material,Material> standFinishes = new Dictionary<Material,Material>();
        private static readonly List<IceSurface> ice = new List<IceSurface>();
        private static readonly List<GameObject> fixtures = new List<GameObject>();
        private static int sceneHandle = -1;
        private static bool surfaceEnabled = true;
        private static Texture2D scratches, gloss;
        private static Texture2D rinkAlbedo;
        private static string albedoPath;
        private static bool triedAlbedo;
        private static Material iceFilm;

        public static void Initialize(string pluginDir)
        {
            albedoPath = Path.Combine(pluginDir,"arena-ice.jpg");
        }

        public static void SetSurfaceEnabled(bool enabled)
        {
            surfaceEnabled = enabled;
            foreach (IceSurface surface in ice) surface.Update(enabled);
        }

        public static void Refresh(bool force)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded) return;
            if (scene.handle != sceneHandle)
            {
                Restore();
                if (scene.buildIndex != 0 && scene.buildIndex != 1) return;
                // A loader scene may become active before it has its own roots.
                GameObject[] roots = scene.GetRootGameObjects();
                GameObject main = Find(roots, "Main Camera");
                GameObject sunObject = Find(roots, "Directional Light");
                if (!main || !sunObject) return;
                bool rink = Find(roots, "rink") != null;
                sceneHandle = scene.handle;
                Light key = sunObject.GetComponent<Light>();
                if (key)
                {
                    lights.Add(new LightState(key));
                    key.transform.rotation = Quaternion.Euler(rink ? 52f : 36f, rink ? -32f : -26f, 0f);
                    key.color = rink ? new Color(1f, .968f, .922f) : new Color(1f, .975f, .956f);
                    key.intensity = rink ? .92f : .98f;
                    key.shadows = LightShadows.Soft;
                    key.shadowStrength = rink ? .82f : .58f;
                    key.shadowBias = rink ? .023f : .032f;
                    key.shadowNormalBias = rink ? .15f : .20f;
                }
                if (rink)
                {
                    Light fill = AddLight(sunObject.transform, "FSL rink ambient bounce", LightType.Directional);
                    fill.transform.rotation = Quaternion.Euler(18f, 137f, 0f);
                    fill.color = new Color(.81f, .91f, 1f);
                    fill.intensity = .23f;
                    ConfigureRink(roots);
                }
                else
                {
                    Light edge = AddLight(main.transform, "FSL preview edge", LightType.Directional);
                    edge.transform.rotation = Quaternion.Euler(30f, 138f, 0f);
                    edge.color = new Color(.81f, .89f, 1f);
                    edge.intensity = .24f;
                    Light face = AddLight(main.transform, "FSL preview face fill", LightType.Directional);
                    face.transform.localRotation = Quaternion.Euler(6f, 8f, 0f);
                    face.color = new Color(1f, .967f, .94f);
                    face.intensity = .27f;
                }
            }
            foreach (IceSurface surface in ice) surface.Update(surfaceEnabled);
        }

        private static GameObject Find(GameObject[] roots, string name)
        {
            foreach (GameObject root in roots) if (root.name == name) return root;
            return null;
        }

        private static void ConfigureRink(GameObject[] roots)
        {
            GameObject floor = Find(roots, "rink");
            Light warmBank = null, coolBank = null;
            foreach (Light spot in floor.GetComponentsInChildren<Light>(true))
            {
                if (spot.type != LightType.Spot) continue;
                lights.Add(new LightState(spot));
                bool cool = spot.name.EndsWith("(1)", StringComparison.Ordinal);
                spot.color = cool ? new Color(.76f, .875f, 1f) : new Color(1f, .91f, .77f);
                spot.intensity *= cool ? .85f : 1.16f;
                Vector3 foot = spot.transform.position;
                foot.y = floor.transform.position.y;
                Vector3 aim = Vector3.Lerp(floor.transform.position,foot,cool ? .53f : .30f);
                spot.transform.LookAt(aim);
                if (cool) coolBank = spot; else warmBank = spot;
            }
            if (warmBank && coolBank) VenueLight.Attach(floor,warmBank,coolBank);
            foreach (MeshRenderer mesh in floor.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mesh.name == "rink" || mesh.name == "rink (1)") ice.Add(new IceSurface(mesh));
            }
            GameObject stands = Find(roots, "Seats");
            if (stands)
            {
                foreach (MeshRenderer mesh in stands.GetComponentsInChildren<MeshRenderer>(true))
                {
                    // Single large banks of seats and their architectural panels only.
                    string n = mesh.name;
                    Transform parent = mesh.transform.parent;
                    int bank;
                    if (!parent || !(n.StartsWith("seats", StringComparison.OrdinalIgnoreCase)
                        || (n.StartsWith("Cube", StringComparison.Ordinal) && int.TryParse(parent.name, out bank)))) continue;
                    Material material = mesh.sharedMaterial;
                    if (!material || !material.HasProperty("_Color")) continue;
                    RendererTint tint = new RendererTint(mesh);
                    tints.Add(tint);
                    Color c = material.GetColor("_Color");
                    float l = .21f * c.r + .72f * c.g + .07f * c.b;
                    Color quiet = Color.Lerp(c, new Color(l * .91f, l * .97f, l, c.a), .36f);
                    quiet = new Color(quiet.r * .74f, quiet.g * .78f, quiet.b * .82f, c.a);
                    float bounce = Mathf.Clamp01(1f - l * 3.5f);
                    quiet.r += .072f * bounce; quiet.g += .105f * bounce; quiet.b += .145f * bounce;
                    tint.Set(quiet);
                }
            }
            GameObject podium = Find(roots, "Podium");
            Transform camera = podium ? podium.transform.Find("PodiumCamera") : null;
            if (camera)
            {
                Light portrait = AddLight(camera, "FSL podium softbox", LightType.Spot);
                portrait.transform.localPosition = new Vector3(-.65f, .60f, .15f);
                portrait.transform.localRotation = Quaternion.Euler(2f, 4f, 0f);
                portrait.color = new Color(1f, .96f, .92f);
                portrait.range = 32f;
                portrait.spotAngle = 70f;
                portrait.intensity = 1.45f;
            }
        }

        private static Light AddLight(Transform parent, string name, LightType type)
        {
            GameObject fixture = new GameObject(name);
            fixtures.Add(fixture);
            fixture.transform.SetParent(parent, false);
            Light light = fixture.AddComponent<Light>();
            light.type = type;
            light.shadows = LightShadows.None;
            return light;
        }

        private sealed class IceSurface
        {
            private readonly MeshRenderer renderer;
            private Material baseMaterial;
            private Material finish;
            private bool applied;

            public IceSurface(MeshRenderer renderer) { this.renderer = renderer; }

            public void Update(bool enabled)
            {
                if (!renderer) return;
                Material material = renderer.sharedMaterial;
                if (!enabled || !material || !material.shader || material.shader.name != IceShader)
                {
                    Clear();
                    return;
                }
                if (applied && material == finish) return;
                Clear();
                baseMaterial = material;
                finish = new Material(material);
                finish.name = material.name + " [FSL ice]";
                Texture sourceImage = material.GetTexture("_MainTex");
                Color tint;
                if (sourceImage && GetRinkTint(sourceImage.name,out tint) && LoadAlbedo())
                {
                    finish.SetTexture("_MainTex",rinkAlbedo);
                    // Competition emblems are separate SpriteRenderers over this single-source albedo.
                    finish.SetColor("_IceColor",Color.Lerp(tint,material.GetColor("_IceColor"),.10f));
                }
                else finish.SetColor("_IceColor",Color.Lerp(material.GetColor("_IceColor"),new Color(.88f,.948f,.978f),.64f));
                finish.SetColor("_IceShadowColor",new Color(.20f,.27f,.345f));
                finish.SetColor("_IceHighlightColor",new Color(.967f,.979f,.992f));
                finish.SetColor("_RimColor",new Color(.75f,.835f,.90f));
                finish.SetFloat("_RimPower",2.3f);
                finish.SetFloat("_HighlightStrength",1.035f);
                finish.SetFloat("_ShadowStrength",.41f);
                finish.SetFloat("_ShadowDistance",58f);
                renderer.sharedMaterial = finish;
                applied = true;
                Material film = GetIceFilm();
                Material[] slots = renderer.sharedMaterials;
                if (film && slots.Length == 1) renderer.sharedMaterials = new Material[] { slots[0],film };
            }

            public void Clear()
            {
                if (!applied) return;
                if (renderer)
                {
                    Material[] slots = renderer.sharedMaterials;
                    List<Material> keep = new List<Material>(slots);
                    if (iceFilm) keep.Remove(iceFilm);
                    if (keep.Count > 0 && keep[0] == finish) keep[0] = baseMaterial;
                    renderer.sharedMaterials = keep.ToArray();
                }
                if (finish) Object.Destroy(finish);
                finish = null;
                applied = false;
                baseMaterial = null;
            }
        }

        private static Material GetIceFilm()
        {
            if (iceFilm) return iceFilm;
            Shader shader = Shader.Find("Standard");
            if (!shader) return null;
            iceFilm = new Material(shader);
            iceFilm.name = "FSL polished ice and blade tracks";
            iceFilm.SetFloat("_Mode",3f);
            iceFilm.SetFloat("_SrcBlend",1f);
            iceFilm.SetFloat("_DstBlend",10f);
            iceFilm.SetFloat("_ZWrite",0f);
            iceFilm.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            iceFilm.EnableKeyword("_METALLICGLOSSMAP");
            iceFilm.SetColor("_Color",new Color(.86f,.92f,.97f,1f));
            iceFilm.SetFloat("_GlossMapScale",1f);
            iceFilm.SetFloat("_Glossiness",.67f);
            iceFilm.SetFloat("_Metallic",.025f);
            iceFilm.renderQueue = 2992;
            BuildTrackMaps();
            iceFilm.SetTexture("_MainTex",scratches);
            iceFilm.SetTexture("_MetallicGlossMap",gloss);
            iceFilm.SetTextureScale("_MainTex",new Vector2(7f,3.5f));
            return iceFilm;
        }

        private static bool GetRinkTint(string name, out Color tint)
        {
            // Match verified, unmarked stock textures. Preserve custom artwork supplied by players.
            switch (name)
            {
                case "rink": tint = new Color(.990f,.988f,.980f); break;
                case "iceRink3": tint = new Color(.942f,.973f,.997f); break;
                case "iceRink2": tint = new Color(.914f,.963f,.990f); break;
                case "icerink": tint = new Color(.927f,.975f,.961f); break;
                case "Ice5": tint = new Color(.951f,.944f,.982f); break;
                case "ice6": tint = new Color(.969f,.979f,.990f); break;
                default: tint = Color.white; return false;
            }
            return true;
        }

        private static bool LoadAlbedo()
        {
            if (triedAlbedo) return rinkAlbedo != null;
            triedAlbedo = true;
            if (string.IsNullOrEmpty(albedoPath) || !File.Exists(albedoPath))
            {
                Debug.LogWarning("[FSL] Ice finish uses the stock texture because arena-ice.jpg is missing.");
                return false;
            }
            Texture2D texture = new Texture2D(2,2,TextureFormat.RGB24,true);
            if (!ImageConversion.LoadImage(texture,File.ReadAllBytes(albedoPath),false))
            {
                Object.Destroy(texture);
                Debug.LogWarning("[FSL] The rink texture could not be decoded.");
                return false;
            }
            texture.name = "FSL resurfaced competition ice";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Trilinear;
            texture.anisoLevel = 4;
            texture.Apply(true,true);
            rinkAlbedo = texture;
            Debug.Log("[FSL] Loaded competition ice " + texture.width + "x" + texture.height);
            return true;
        }

        // Antialiased travelling-edge arcs cut a subtle local highlight and reduce specularity.
        // Mip filtering removes sub-pixel cuts as the competition camera pulls away.
        private static void BuildTrackMaps()
        {
            const int size = 512;
            const double pi = 3.141592653589793;
            float[] cuts = new float[size*size];
            uint random = 41827;
            for (int i = 0; i < 90; ++i)
            {
                double cx = Sample(ref random)*size, cy = Sample(ref random)*size;
                double radius = 14 + Sample(ref random)*145;
                double start = Sample(ref random)*pi*2, sweep = .22 + Sample(ref random);
                int steps = Math.Max(2,(int)(radius*sweep*1.8));
                for(int j=0; j<=steps; ++j)
                {
                    double t=(double)j/steps, a=start+sweep*t;
                    float x=(float)(cx+Math.Cos(a)*radius), y=(float)(cy+Math.Sin(a)*radius);
                    float strength=(float)Math.Sin(pi*t)*.72f;
                    int ix=Mathf.FloorToInt(x), iy=Mathf.FloorToInt(y);
                    float fx=x-ix, fy=y-iy;
                    for(int oy=0;oy<2;++oy)
                    for(int ox=0;ox<2;++ox)
                    {
                        int at=((iy+oy+size)%size)*size+((ix+ox+size)%size);
                        float v=strength*(ox==0?1f-fx:fx)*(oy==0?1f-fy:fy);
                        if(v>cuts[at]) cuts[at]=v;
                    }
                }
            }
            Color32[] art = new Color32[cuts.Length], spec = new Color32[cuts.Length];
            for(int i=0;i<cuts.Length;++i)
            {
                float amount=cuts[i];
                art[i]=new Color32(219,232,240,(byte)(7f+amount*105f));
                spec[i]=new Color32(6,0,0,(byte)(179f-amount*91f));
            }
            scratches=MakeMap(size,art,"FSL translucent cut marks",false);
            gloss=MakeMap(size,spec,"FSL ice roughness",true);
        }

        private static Texture2D MakeMap(int size, Color32[] pixels, string name, bool linear)
        {
            Texture2D texture = new Texture2D(size,size,TextureFormat.RGBA32,true,linear);
            texture.name = name;
            texture.wrapMode = TextureWrapMode.Repeat;
            texture.filterMode = FilterMode.Trilinear;
            texture.anisoLevel = 4;
            texture.SetPixels32(pixels);
            texture.Apply(true,true);
            return texture;
        }

        private static double Sample(ref uint state)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return state / 4294967296.0;
        }

        private sealed class LightState
        {
            private readonly Light light;
            private readonly Quaternion rotation;
            private readonly Color color;
            private readonly float intensity, strength, bias, normalBias;
            private readonly LightShadows shadows;
            public LightState(Light l)
            {
                light=l; rotation=l.transform.rotation; color=l.color; intensity=l.intensity;
                shadows=l.shadows; strength=l.shadowStrength; bias=l.shadowBias; normalBias=l.shadowNormalBias;
            }
            public void Restore()
            {
                if(!light) return;
                light.transform.rotation=rotation; light.color=color; light.intensity=intensity;
                light.shadows=shadows; light.shadowStrength=strength; light.shadowBias=bias; light.shadowNormalBias=normalBias;
            }
        }

        private sealed class RendererTint
        {
            private readonly Renderer renderer;
            private readonly Material original;
            private Material tinted;
            public RendererTint(Renderer r) { renderer=r; original = r.sharedMaterial; }
            public void Set(Color c)
            {
                if (!standFinishes.TryGetValue(original,out tinted))
                {
                    tinted = new Material(original);
                    tinted.name = original.name + " [FSL stands]";
                    tinted.SetColor("_Color",c);
                    standFinishes.Add(original,tinted);
                }
                renderer.sharedMaterial = tinted;
            }
            public void Restore()
            {
                if(renderer && renderer.sharedMaterial == tinted) renderer.sharedMaterial = original;
            }
        }

        public static void Restore()
        {
            VenueLight.Clear();
            foreach (IceSurface surface in ice) surface.Clear();
            foreach (RendererTint tint in tints) tint.Restore();
            foreach (Material finish in standFinishes.Values) if (finish) Object.Destroy(finish);
            standFinishes.Clear();
            foreach (LightState light in lights) light.Restore();
            foreach (GameObject fixture in fixtures)
                if (fixture) { fixture.SetActive(false); Object.Destroy(fixture); }
            ice.Clear(); tints.Clear(); lights.Clear(); fixtures.Clear();
            if (iceFilm) Object.Destroy(iceFilm);
            if (scratches) Object.Destroy(scratches);
            if (gloss) Object.Destroy(gloss);
            if (rinkAlbedo) Object.Destroy(rinkAlbedo);
            iceFilm=null; scratches=null; gloss=null; rinkAlbedo=null; triedAlbedo=false; sceneHandle=-1;
        }
    }
}
