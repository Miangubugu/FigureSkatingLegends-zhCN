using UnityEngine;
using UnityEngine.UI;
namespace FslVisual
{
    // Preserve the gameplay script's raw Image.color. The original green/red flags
    // are converted to the lobby palette only on the generated UI vertices.
    internal sealed class FslWardrobeTint:BaseMeshEffect
    {
        public override void ModifyMesh(VertexHelper mesh)
        {
            if(!IsActive() || mesh.currentVertCount<4)return;
            UIVertex first=new UIVertex();mesh.PopulateUIVertex(ref first,0);
            Color original=first.color;
            bool selected=original.g>original.r+.12f && original.g>original.b+.12f;
            Color tone=selected?new Color32(40,96,92,255):new Color32(38,62,75,255);
            tone.a=original.a;
            for(int i=0;i<mesh.currentVertCount;i++)
            {
                UIVertex v=new UIVertex();mesh.PopulateUIVertex(ref v,i);v.color=tone;mesh.SetUIVertex(v,i);
            }
            if(!selected)return;
            var rect=((RectTransform)transform).rect;
            int start=mesh.currentVertCount;UIVertex vtx=first;vtx.color=new Color32(169,233,211,255);
            float x0=rect.xMin+2,x1=rect.xMax-2,y1=rect.yMax-1,y0=y1-2;
            vtx.position=new Vector3(x0,y0);mesh.AddVert(vtx);
            vtx.position=new Vector3(x0,y1);mesh.AddVert(vtx);
            vtx.position=new Vector3(x1,y1);mesh.AddVert(vtx);
            vtx.position=new Vector3(x1,y0);mesh.AddVert(vtx);
            mesh.AddTriangle(start,start+1,start+2);mesh.AddTriangle(start+2,start+3,start);
        }
    }
}
