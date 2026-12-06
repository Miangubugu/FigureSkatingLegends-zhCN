using System.Collections.Generic;
using UnityEngine;

namespace FslVisual
{
    // Mask only the rendering of skating overlays. Their enabled state, logic, TMP colors
    // and CanvasGroups remain under the control of the game and the selected HUD.
    internal sealed class PauseIceBackdrop
    {
        static readonly string[] IceRoots={
            "ScoreUi","Timer","COMPONENTS","Components Timer","Energy","AttentionUi","Actions","Speed",
            "selected Jump","jumps Performed","Information","Next Musical Jump in","musicText","Angles",
            "MobileControlls","Arrows","Combo","combo Chart","multiTimer","rotation","mystyrious","Distance",
            "SpInfoObject","Tutorial","Euler","euler","FSL Competition HUD","FSL Ice Tutorial"
        };
        readonly List<Transform> roots=new List<Transform>();
        readonly List<CanvasRenderer> renderers=new List<CanvasRenderer>();
        readonly Dictionary<CanvasRenderer,float> alphas=new Dictionary<CanvasRenderer,float>();
        Transform owner;
        int childCount=-1;

        internal void Hide(Transform canvas)
        {
            if(!canvas)return;
            if(owner!=canvas){Restore();owner=canvas;}
            if(childCount!=canvas.childCount)
            {
                childCount=canvas.childCount;
                roots.Clear();
                foreach(string path in IceRoots)
                {
                    var root=canvas.Find(path);
                    if(root)roots.Add(root);
                }
            }
            foreach(var root in roots)
            {
                if(!root || !root.gameObject.activeInHierarchy)continue;
                // Include any scoring labels or TMP submeshes the native update has just created.
                root.GetComponentsInChildren(false,renderers);
                foreach(var renderer in renderers)
                {
                    if(!renderer)continue;
                    var tint=renderer.GetColor();
                    if(tint.a==0)continue;
                    // Native animation may write a fresh tint while paused. Remember its latest alpha.
                    alphas[renderer]=tint.a;tint.a=0;renderer.SetColor(tint);
                }
            }
        }

        internal void Restore()
        {
            foreach(var row in alphas)
            {
                if(!row.Key)continue;
                var color=row.Key.GetColor();
                if(color.a!=0)continue;
                color.a=row.Value;row.Key.SetColor(color);
            }
            alphas.Clear();renderers.Clear();roots.Clear();owner=null;childCount=-1;
        }
    }
}
