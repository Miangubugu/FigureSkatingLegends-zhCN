using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace FslVisual
{
    internal sealed class ResultView : IDisposable
    {
        const int RowsPerPage=12;
        const int ElementsPerPage=10;
        static readonly Color32 Ink=new Color32(16,35,45,255),Paper=new Color32(241,248,247,255),
            Quiet=new Color32(188,209,211,255),Mint=new Color32(170,231,209,255),
            Rule=new Color32(55,81,92,255),Mine=new Color32(32,75,78,255);
        readonly RectTransform canvas,root,stage;
        readonly Image backdrop;
        readonly TMP_FontAsset font;
        readonly Action<string> invoke;
        readonly Texture2D leftFade,bottomFade;
        readonly List<Button> controls=new List<Button>();
        RectTransform content;
        Button primary;
        GameObject previousSelection;
        ResultPageModel model;
        int pageIndex,knownChildren=-1,detailPages=1;
        bool visible,showBreakdown;

        internal ResultView(RectTransform canvas,TMP_FontAsset font,Action<string> invoke)
        {
            this.canvas=canvas;this.font=font;this.invoke=invoke;
            root=Box(canvas,"FSL Results",0,0,0,0);
            root.anchorMin=Vector2.zero;root.anchorMax=Vector2.one;root.offsetMin=root.offsetMax=Vector2.zero;
            backdrop=root.gameObject.AddComponent<Image>();backdrop.raycastTarget=true;
            stage=Box(root,"Stage",0,0,1280,720);
            stage.anchorMin=stage.anchorMax=stage.pivot=new Vector2(.5f,.5f);
            leftFade=FadeTexture(true);bottomFade=FadeTexture(false);
            root.gameObject.SetActive(false);Canvas.preWillRenderCanvases+=BeforeRender;
        }

        static RectTransform Box(Transform parent,string name,float x,float y,float w,float h)
        {
            var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            r.SetParent(parent,false);r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);
            r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);return r;
        }

        static Texture2D FadeTexture(bool horizontal)
        {
            int width=horizontal?128:1,height=horizontal?1:128;
            var t=new Texture2D(width,height,TextureFormat.RGBA32,false);
            var pixels=new Color32[128];
            for(int i=0;i<pixels.Length;i++)
            {
                float fraction=i/127f;
                float alpha=horizontal?1f-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.40f,1,fraction)):
                    1f-Mathf.SmoothStep(0,1,fraction);
                pixels[i]=new Color32(Ink.r,Ink.g,Ink.b,(byte)(255*alpha));
            }
            t.wrapMode=TextureWrapMode.Clamp;t.SetPixels32(pixels);t.Apply(false,true);return t;
        }

        void BeforeRender()
        {
            if(!visible || !root || !canvas)return;
            var rect=canvas.rect;
            float scale=Mathf.Min(rect.width/1280f,rect.height/720f);
            if(scale>0 && !Mathf.Approximately(stage.localScale.x,scale))stage.localScale=new Vector3(scale,scale,1);
            // Popup objects can be created after a result has already been drawn.
            if(knownChildren!=canvas.childCount){knownChildren=canvas.childCount;OrderBelowPopups();}
        }

        bool OrderBelowPopups()
        {
            for(int i=0;i<canvas.childCount;i++)
            {
                var t=canvas.GetChild(i);
                if(!t.gameObject.activeInHierarchy || !t.name.StartsWith("popup_text_root",StringComparison.Ordinal))continue;
                int at=root.GetSiblingIndex();
                if(at!=i-1)root.SetSiblingIndex(at<i?i-1:i);
                return true;
            }
            if(root.GetSiblingIndex()!=canvas.childCount-1)root.SetAsLastSibling();
            return false;
        }

        internal void Draw(ResultPageModel m)
        {
            if(m==null){Hide();return;}
            bool fresh=!visible || model==null || m.Event!=model.Event || m.Segment!=model.Segment ||
                m.Ranking!=model.Ranking || m.Combined!=model.Combined || m.Free!=model.Free ||
                (m.Detail==null)!=(model.Detail==null) || m.Detail!=null && model.Detail!=null && m.Detail.Grades!=model.Detail.Grades;
            string focusName=fresh?null:SelectedControl();
            if(!visible && EventSystem.current)previousSelection=EventSystem.current.currentSelectedGameObject;
            model=m;visible=true;root.gameObject.SetActive(true);
            if(fresh)
            {
                pageIndex=0;showBreakdown=false;
                if(m.Ranking && m.Rows!=null)
                {
                    int mine=m.Rows.FindIndex(row=>row.Mine);
                    if(mine>=0)pageIndex=mine/RowsPerPage;
                }
            }
            BeforeRender();Render(focusName,!OrderBelowPopups());
        }

        string SelectedControl()
        {
            var es=EventSystem.current;
            if(!es || !es.currentSelectedGameObject || !es.currentSelectedGameObject.transform.IsChildOf(root))return null;
            return es.currentSelectedGameObject.name;
        }

        void Render(string focusName,bool focusAllowed)
        {
            if(content){content.gameObject.SetActive(false);Object.Destroy(content.gameObject);}
            controls.Clear();primary=null;
            content=Box(stage,model.Detail!=null?"Details":model.Ranking?"Ranking":"Summary",0,0,1280,720);
            backdrop.color=model.Ranking?new Color32(12,31,41,255):new Color32(0,0,0,1);
            if(model.Detail!=null)Details();else if(model.Ranking)Ranks();else Summary();
            WireControls();
            if(!focusAllowed || !EventSystem.current)return;
            Button chosen=focusName==null?null:controls.Find(b=>b.name==focusName && b.IsInteractable());
            if(!chosen)chosen=primary;
            if(chosen)EventSystem.current.SetSelectedGameObject(chosen.gameObject);
        }

        TMP_Text Text(Transform parent,string id,string value,float x,float y,float w,float h,int size,Color color,
            bool bold=false,bool right=false,bool wrap=false)
        {
            var t=Box(parent,id,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
            t.font=font;t.richText=false;t.raycastTarget=false;t.fontSize=size;t.fontStyle=bold?FontStyles.Bold:FontStyles.Normal;
            t.alignment=right?TextAlignmentOptions.MidlineRight:TextAlignmentOptions.MidlineLeft;
            t.textWrappingMode=wrap?TextWrappingModes.Normal:TextWrappingModes.NoWrap;
            t.overflowMode=TextOverflowModes.Ellipsis;t.enableAutoSizing=true;t.fontSizeMax=size;t.fontSizeMin=Mathf.Max(12,size*.72f);
            t.color=color;if(id!="Player" && id!="Name")ModLanguage.Bind(t);t.text=value??"";return t;
        }

        static Image Surface(Transform parent,string id,float x,float y,float w,float h,Color color)
        {
            var image=Box(parent,id,x,y,w,h).gameObject.AddComponent<Image>();image.color=color;image.raycastTarget=false;return image;
        }

        void Fade(string name,Texture2D t,float x,float y,float w,float h)
        {
            var r=Box(content,name,x,y,w,h).gameObject.AddComponent<RawImage>();r.texture=t;r.raycastTarget=false;
        }

        void Crumb(string section)
        {
            Surface(content,"Event mark",48,48,25,3,Mint);
            Text(content,"Event",string.IsNullOrEmpty(model.Event)?section:model.Event+"　/　"+section,86,26,1000,48,19,Quiet);
        }

        static string RankLabel(string rank){return string.IsNullOrEmpty(rank) || rank=="—"?"":"第 "+rank+" 名";}
        static string Number(string value){return string.IsNullOrEmpty(value)?"—":value;}
        static string Skater(string name){return string.IsNullOrWhiteSpace(name)?ModLanguage.Pick("选手","Skater"):name;}
        string ScoreCaption(){return model.Combined?"总成绩":"本段总分";}
        void LargeTotal(float x,float y,float w,float h,int size)
        {
            var t=Text(content,"Total",Number(model.Total),x,y,w,h,size,Paper,true);
            // Preserve the complete native score even when the active CJK font has oversized ascent/descent.
            t.fontSizeMin=24;t.overflowMode=TextOverflowModes.Overflow;
        }

        void Summary()
        {
            Fade("Kiss and cry left shade",leftFade,0,0,565,502);
            Fade("Kiss and cry bottom shade",bottomFade,0,393,1280,102);
            Surface(content,"Score band",0,495,1280,225,Ink);
            Crumb(ModLanguage.English?ModLanguage.Text(model.Segment)+" results":model.Segment+"成绩");
            Text(content,"Player",Skater(model.Player),47,112,409,70,34,Paper,true,false,true);
            Text(content,"Total caption",ScoreCaption(),48,201,330,30,18,Quiet);
            LargeTotal(44,220,405,111,82);
            if(model.BestTotal)Text(content,"Best total","个人最佳",49,327,270,28,16,Mint);
            Text(content,"Rank",RankLabel(model.Rank),48,model.BestTotal?365:337,330,49,27,Paper);
            Surface(content,"Metrics rule",48,511,1184,1,Rule);
            Metric("Technical","技术分",model.Tech,model.BestTech,48);
            Metric("Components",ModLanguage.Pick("节目内容分","Components"),model.Components,model.BestComponents,285);
            Metric("Deduction","扣分",model.Deduction,false,522);
            Actions(true);
        }

        void Metric(string id,string title,string value,bool best,float x)
        {
            Text(content,id+" caption",title,x,531,210,32,18,Quiet);
            Text(content,id,Number(value),x,564,210,57,39,Paper,true);
            if(best)Text(content,id+" best","个人最佳",x,620,200,26,15,Mint);
        }

        void Ranks()
        {
            Crumb(model.Combined?"总排名":model.Segment);
            Text(content,"Heading",model.Combined?"总排名":model.Segment+"排名",47,61,505,65,38,Paper,true);
            ButtonAt("Score columns",showBreakdown?"收起分项":"展开分项",612,79,133,42,ToggleBreakdown,false);
            int count=model.Rows==null?0:model.Rows.Count;
            int pages=Mathf.Max(1,(count+RowsPerPage-1)/RowsPerPage);
            pageIndex=Mathf.Clamp(pageIndex,0,pages-1);
            Text(content,"Position header","名次",65,139,74,35,16,Quiet);
            Text(content,"Name header","选手",151,139,showBreakdown?219:385,35,16,Quiet);
            if(showBreakdown)
            {
                Text(content,"First score header",model.Combined?"短节目":ModLanguage.Pick("技术分","TES"),384,139,103,35,16,Quiet,false,true);
                Text(content,"Second score header",model.Combined?"自由滑":ModLanguage.Pick("节目内容分","PCS"),493,139,103,35,16,Quiet,false,true);
            }
            Text(content,"Score header",ScoreCaption(),610,139,118,35,16,Quiet,false,true);
            Surface(content,"Header rule",48,172,697,1,Rule);
            int first=pageIndex*RowsPerPage;
            for(int i=first;i<Mathf.Min(count,first+RowsPerPage);i++)
            {
                var row=model.Rows[i];float y=173+(i-first)*39;
                var group=Box(content,"Rank row "+(i+1),48,y,697,39);
                if(row.Mine)
                {
                    Surface(group,"My row",0,0,697,39,Mine);
                    Surface(group,"My row marker",0,0,4,39,Mint);
                }
                Color color=row.Mine?Mint:Paper;
                Text(group,"Position",row.Rank,17,0,77,38,21,color,row.Mine);
                Text(group,"Name",Skater(row.Name),103,1,showBreakdown?226:420,36,21,color,row.Mine,false,true);
                if(showBreakdown)
                {
                    Text(group,model.Combined?"Short":"Technical",Number(model.Combined?row.ShortTotal:row.Tech),336,0,103,38,19,color,false,true);
                    Text(group,model.Combined?"Free":"Components",Number(model.Combined?row.FreeTotal:row.Components),445,0,103,38,19,color,false,true);
                }
                Text(group,"Score",Number(row.Total),557,0,123,38,21,color,true,true);
                Surface(group,"Rule",0,38,697,1,Rule);
            }
            if(pages>1)
            {
                ButtonAt("Previous page","上一页",48,653,108,43,()=>TurnPage(-1),false,pageIndex>0);
                Text(content,"Page count",(pageIndex+1)+" / "+pages,175,654,103,42,18,Quiet);
                ButtonAt("Next page","下一页",270,653,108,43,()=>TurnPage(1),false,pageIndex<pages-1);
            }
            Surface(content,"Summary divider",815,155,1,346,Rule);
            string rank=RankLabel(model.Rank);
            string own=model.Combined?"我的总成绩":"我的"+model.Segment;
            Text(content,"Rank",string.IsNullOrEmpty(rank)?own:own+"　/　"+rank,849,151,385,37,18,Quiet);
            Text(content,"Player",Skater(model.Player),848,193,387,68,31,Paper,true,false,true);
            LargeTotal(846,253,390,95,68);
            if(model.BestTotal)Text(content,"Best total","个人最佳",850,340,360,25,15,Mint);
            if(model.Combined)
            {
                var mine=model.Rows==null?null:model.Rows.Find(row=>row.Mine);
                if(mine!=null)
                {
                    RankMetric("Short","短节目",Number(mine.ShortTotal),false,367);
                    RankMetric("Free","自由滑",Number(mine.FreeTotal),false,404);
                }
            }
            else
            {
                int yDetail=367;
                if(!string.IsNullOrEmpty(model.Tech)){RankMetric("Technical","技术分",model.Tech,model.BestTech,yDetail);yDetail+=37;}
                if(!string.IsNullOrEmpty(model.Components)){RankMetric("Components",ModLanguage.Pick("节目内容分","Components"),model.Components,model.BestComponents,yDetail);yDetail+=37;}
                if(!string.IsNullOrEmpty(model.Deduction))RankMetric("Deduction","扣分",model.Deduction,false,yDetail);
            }
            if(!string.IsNullOrEmpty(model.Reward))Text(content,"Reward",model.Reward,850,472,383,36,16,Mint,false,false,true);
            Actions(false);
        }

        void RankMetric(string id,string title,string value,bool best,int y)
        {
            Text(content,id+" caption",title,850,y,138,33,19,Quiet);
            if(best)Text(content,id+" best","个人最佳",987,y,92,33,14,Mint);
            Text(content,id,value,1084,y,147,33,23,Paper,true,true);
        }

        void Details()
        {
            var d=model.Detail;
            Crumb(model.Segment+"　/　"+Skater(model.Player));
            Text(content,"Title",d.Grades?"执行分明细":"动作明细",47,77,752,62,40,Paper,true);
            var measure=Text(content,"Measure","",0,0,1,1,16,Color.clear,false,false,true);
            measure.enableAutoSizing=false;
            bool report=d.UseReport;
            if(!report)foreach(var e in d.Elements)
                if(measure.GetPreferredValues(e.Name,306,4096).y>40){report=true;break;}
            if(report)
            {
                PrintedReport(d,measure);measure.enabled=false;
                RankMetric("Technical","技术分",model.Tech,model.BestTech,183);
                RankMetric("Components",ModLanguage.Pick("节目内容分","Components"),model.Components,model.BestComponents,225);
                RankMetric("Deduction","扣分",model.Deduction,false,267);
                RankMetric("Score","本段总分",model.Total,model.BestTotal,309);
                Actions(false);return;
            }
            measure.enabled=false;
            Text(content,"Order heading","序号",48,148,39,30,16,Quiet);
            Text(content,"Element heading","技术动作",90,148,294,30,17,Quiet);
            Text(content,"Base heading","基础分",395,148,95,30,17,Quiet,false,true);
            Text(content,"Execution heading",d.Grades?"执行等级（−5～+5）":"执行分加减",496,148,169,30,17,Quiet,false,true);
            Text(content,"Total heading","动作合计",674,148,112,30,17,Quiet,false,true);
            Surface(content,"Table rule",48,183,740,1,Rule);
            int count=d.Elements.Count,pages=Mathf.Max(1,(count+ElementsPerPage-1)/ElementsPerPage);
            detailPages=pages;
            pageIndex=Mathf.Clamp(pageIndex,0,pages-1);
            for(int i=pageIndex*ElementsPerPage;i<Mathf.Min(count,(pageIndex+1)*ElementsPerPage);i++)
            {
                var e=d.Elements[i];float y=187+(i%ElementsPerPage)*43;
                Text(content,"Number "+i,(i+1).ToString(),48,y,39,40,18,Quiet);
                Text(content,"Element "+i,e.Name,90,y,310,40,19,Paper,false,false,true);
                Text(content,"Base "+i,e.Base,411,y,79,40,20,Paper,false,true);
                Text(content,"Execution "+i,e.Execution,537,y,128,40,20,e.Execution.StartsWith("-",StringComparison.Ordinal)?
                    new Color32(244,171,151,255):Mint,false,true);
                Text(content,"Total "+i,e.Total,680,y,106,40,20,Paper,true,true);
                Surface(content,"Rule "+i,48,y+40,740,1,Rule);
            }
            if(count==0)Text(content,"Empty","本段没有已判分的技术动作",48,215,635,57,21,Quiet);
            if(pages>1)
            {
                ButtonAt("Previous page","上一页",48,648,108,43,()=>TurnPage(-1),false,pageIndex>0);
                Text(content,"Page count",(pageIndex+1)+" / "+pages,175,648,103,43,18,Quiet);
                ButtonAt("Next page","下一页",270,648,108,43,()=>TurnPage(1),false,pageIndex<pages-1);
            }
            Surface(content,"Summary divider",815,149,1,338,Rule);
            Text(content,"Components heading","节目内容",849,144,374,34,22,Paper,true);
            RankMetric("Skating skills","滑行技术",d.Skills,false,182);
            RankMetric("Presentation","表演",d.Presentation,false,215);
            RankMetric("Composition","编排",d.Composition,false,248);
            RankMetric("Factor","系数",d.Factor,false,281);
            Surface(content,"Summary rule",850,319,380,1,Rule);
            RankMetric("Components",ModLanguage.Pick("节目内容分","Components"),model.Components,model.BestComponents,327);
            RankMetric("Execution",d.Grades?"平均执行等级":"执行分合计",d.Execution,false,361);
            RankMetric("Technical","技术分",model.Tech,model.BestTech,395);
            RankMetric("Deduction","扣分",model.Deduction,false,429);
            RankMetric("Score","本段总分",model.Total,model.BestTotal,463);
            Actions(false);
        }

        void PrintedReport(ResultDetail d,TMP_Text measure)
        {
            var lines=new List<string>();
            measure.fontSize=19;measure.textWrappingMode=TextWrappingModes.NoWrap;
            foreach(var line in d.Report)
            {
                int start=0;
                while(start<line.Length)
                {
                    int lo=1,hi=line.Length-start;
                    while(lo<hi)
                    {
                        int mid=(lo+hi+1)/2;
                        if(measure.GetPreferredValues(line.Substring(start,mid),32000f,32000f).x<=732)lo=mid;
                        else hi=mid-1;
                    }
                    int n=lo;
                    if(start+n<line.Length && n>1 && char.IsHighSurrogate(line[start+n-1]))n--;
                    lines.Add(line.Substring(start,n));start+=n;
                }
            }
            const int perPage=15;
            detailPages=Mathf.Max(1,(lines.Count+perPage-1)/perPage);pageIndex=Mathf.Clamp(pageIndex,0,detailPages-1);
            for(int i=pageIndex*perPage;i<Mathf.Min(lines.Count,(pageIndex+1)*perPage);i++)
            {
                var t=Text(content,"Report line "+i,lines[i],48,155+31*(i%perPage),742,31,19,Paper);
                t.enableAutoSizing=false;t.overflowMode=TextOverflowModes.Overflow;
            }
            if(lines.Count==0)Text(content,"Empty","本段尚无裁判记录",48,187,695,40,20,Quiet);
            if(detailPages>1)
            {
                ButtonAt("Previous page","上一页",48,648,108,43,()=>TurnPage(-1),false,pageIndex>0);
                Text(content,"Page count",(pageIndex+1)+" / "+detailPages,175,648,103,43,18,Quiet);
                ButtonAt("Next page","下一页",270,648,108,43,()=>TurnPage(1),false,pageIndex<detailPages-1);
            }
        }

        void TurnPage(int delta)
        {
            if(!visible || model==null || !model.Ranking)return;
            pageIndex+=delta;
            var focus=delta>0?"Next page":"Previous page";
            int last=model.Detail!=null?detailPages-1:(model.Rows.Count-1)/RowsPerPage;
            if(delta>0 && pageIndex>=last)focus="Previous page";
            if(delta<0 && pageIndex<=0)focus="Next page";
            Render(focus,!OrderBelowPopups());
        }

        void ToggleBreakdown()
        {
            if(!visible || model==null || !model.Ranking)return;
            showBreakdown=!showBreakdown;
            Render("Score columns",!OrderBelowPopups());
        }

        void Actions(bool summary)
        {
            if(model.Actions==null || model.Actions.Count==0)return;
            int count=model.Actions.Count;
            int lines=count/2;
            float x=summary?850:849,y=summary?(count==1?596:Mathf.Max(501,638-lines*43)):Mathf.Min(529,641-lines*43);
            for(int i=0;i<count;i++)
            {
                var a=model.Actions[i];string id=a.Key;
                if(i==0)
                {
                    float primaryX=summary && count==1?977:x;
                    float width=summary && count==1?255:383;
                    primary=ButtonAt(id,a.Value,primaryX,y,width,55,()=>invoke(id),true);
                }
                else
                {
                    int j=i-1;
                    ButtonAt(id,a.Value,x+j%2*194,y+61+j/2*43,188,39,()=>invoke(id),false);
                }
            }
        }

        Button ButtonAt(string id,string label,float x,float y,float w,float h,Action click,bool main,bool enabled=true)
        {
            var r=Box(content,id,x,y,w,h);r.gameObject.SetActive(false);
            var target=r.gameObject.AddComponent<Image>();target.color=Color.white;
            var b=r.gameObject.AddComponent<Button>();b.targetGraphic=target;
            var c=b.colors;
            c.normalColor=main?Mint:new Color32(22,45,56,255);
            c.highlightedColor=main?new Color32(197,245,224,255):new Color32(46,78,87,255);
            c.selectedColor=main?new Color32(209,249,236,255):new Color32(54,88,95,255);
            c.pressedColor=main?new Color32(144,209,188,255):new Color32(66,97,102,255);
            c.disabledColor=new Color32(18,36,45,255);c.fadeDuration=.06f;b.colors=c;
            Text(r,"Label",label,main?17:11,0,w-(main?48:22),h,main?21:17,main?Ink:enabled?Paper:new Color32(133,151,157,255),main);
            if(main)Text(r,"Arrow","›",w-37,0,25,h,28,Ink,true,true);
            target.canvasRenderer.SetColor(c.normalColor);
            b.onClick.AddListener(delegate{click();});b.interactable=enabled;
            r.gameObject.SetActive(true);controls.Add(b);return b;
        }

        void WireControls()
        {
            foreach(var b in controls)
            {
                var n=b.navigation;n.mode=Navigation.Mode.Explicit;
                n.selectOnLeft=Neighbor(b,Vector2.left);n.selectOnRight=Neighbor(b,Vector2.right);
                n.selectOnUp=Neighbor(b,Vector2.up);n.selectOnDown=Neighbor(b,Vector2.down);
                b.navigation=n;
            }
        }

        Button Neighbor(Button from,Vector2 direction)
        {
            var source=(RectTransform)from.transform;Vector2 center=source.TransformPoint(source.rect.center);
            Button best=null;float score=1e12f;
            foreach(var b in controls)
            {
                if(!b.IsInteractable() || b==from)continue;
                var r=(RectTransform)b.transform;Vector2 diff=(Vector2)r.TransformPoint(r.rect.center)-center;
                float ahead=Vector2.Dot(diff,direction),side=Mathf.Abs(diff.x*direction.y-diff.y*direction.x);
                if(ahead<=.01f || side>ahead*2)continue;
                float cost=ahead+2.8f*side;
                if(cost<score){score=cost;best=b;}
            }
            return best;
        }

        internal void Hide()
        {
            if(!visible)return;
            visible=false;model=null;
            // Scene changes destroy the native canvas before the persistent plugin releases its view.
            if(!root){previousSelection=null;return;}
            var es=EventSystem.current;
            bool owns=es && es.currentSelectedGameObject && es.currentSelectedGameObject.transform.IsChildOf(root);
            root.gameObject.SetActive(false);
            if(owns)
            {
                var target=previousSelection?previousSelection.GetComponent<Selectable>():null;
                es.SetSelectedGameObject(target && target.isActiveAndEnabled && target.IsInteractable()?previousSelection:null);
            }
            previousSelection=null;
        }

        public void Dispose()
        {
            Canvas.preWillRenderCanvases-=BeforeRender;
            if(root){Hide();Object.Destroy(root.gameObject);}
            if(leftFade)Object.Destroy(leftFade);if(bottomFade)Object.Destroy(bottomFade);
        }
    }
}
