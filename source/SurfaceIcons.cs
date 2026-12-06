using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UObject=UnityEngine.Object;

namespace FslVisual
{
    internal static class SurfaceIcons
    {
        static readonly Dictionary<string,Sprite> Sprites=new Dictionary<string,Sprite>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<Image,Binding> Bindings=new Dictionary<Image,Binding>();
        static Texture2D atlas;
        internal static void Load(string dir)
        {
            string path=Path.Combine(dir,"panorama_assets","surface-icons.png");
            if(!File.Exists(path))return;
            var texture=new Texture2D(2,2,TextureFormat.RGBA32,false);
            if(!ImageConversion.LoadImage(texture,File.ReadAllBytes(path),true)){UObject.Destroy(texture);return;}
            atlas=texture;atlas.name="FSL native symbols";atlas.wrapMode=TextureWrapMode.Clamp;atlas.filterMode=FilterMode.Bilinear;
            UObject.DontDestroyOnLoad(atlas);
            string[] names={"XP","key","key2","lock","task-6","male","female","skins","hair","shirt","pants","skates","texture","trail","propsIcon","note","rink","records","ticket","video","Checkmark","Dropdown Arrow","skirtIcon","dice","cloud"};
            for(int i=0;i<names.Length;i++)
            {
                Sprite s=Sprite.Create(atlas,new Rect((i%8)*64,atlas.height-(i/8+1)*64,64,64),new Vector2(.5f,.5f),100);
                s.name="FSL symbol "+names[i];UObject.DontDestroyOnLoad(s);Sprites[names[i]]=s;
            }
            Sprites["DropDown CheckMark"]=Sprites["Checkmark"];Sprites["PastTicket"]=Sprites["ticket"];
        }
        sealed class Binding
        {
            readonly Image image;readonly Color oldColor;
            readonly Sprite original;Sprite applied;
            internal Binding(Image im){image=im;oldColor=im.color;original=im.overrideSprite==im.sprite?null:im.overrideSprite;}
            internal void Refresh()
            {
                Sprite wanted;
                if(image.sprite && Sprites.TryGetValue(image.sprite.name,out wanted))
                {
                    if(wanted==applied)return;
                    applied=wanted;image.overrideSprite=wanted;
                    if(image.sprite.name=="XP" || image.sprite.name=="key" || image.sprite.name=="key2" || Mathf.Max(image.color.r,Mathf.Max(image.color.g,image.color.b))<.35f)image.color=new Color(1,1,1,image.color.a);
                }
                else if(applied)
                {
                    applied=null;image.overrideSprite=null;image.color=oldColor;
                }
            }
            internal void Restore()
            {
                if(!image)return;
                image.UnregisterDirtyVerticesCallback(Refresh);image.overrideSprite=original;image.color=oldColor;
            }
        }
        internal static bool Apply(Image image,string name)
        {
            if(!Sprites.ContainsKey(name))return false;
            if(!Bindings.ContainsKey(image))
            {
                var bind=new Binding(image);Bindings.Add(image,bind);bind.Refresh();
                image.RegisterDirtyVerticesCallback(bind.Refresh);
            }
            return true;
        }
        internal static void Purge()
        {
            foreach(Image i in new List<Image>(Bindings.Keys))if(!i)Bindings.Remove(i);
        }
        internal static void RestoreIce()
        {
            foreach(var image in new List<Image>(Bindings.Keys))if(SkatingInterface.InIceSection(image))
            {
                Bindings[image].Restore();Bindings.Remove(image);
            }
        }
        internal static void Restore()
        {
            foreach(Binding b in Bindings.Values)b.Restore();Bindings.Clear();
        }
    }
}
