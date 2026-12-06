using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace FslVisual
{
    // The game generates, saves and sorts its own results. This layer presents them
    // and delegates every action to the button that is live for this stage.
    internal sealed class CompetitionResults : IDisposable
    {
        static readonly string[] IceOnly={"ScoreUi","Timer","Information","selected Jump","jumps Performed",
            "COMPONENTS","Components Timer","Speed","Energy","Next Musical Jump in","AttentionUi","Actions",
            "Arrows","combo Chart","Combo","Angles","MobileControlls","rotation","musicText","multiTimer"};
        sealed class Mask
        {
            readonly CanvasGroup group;
            bool hidden,blocks,interaction;
            float alpha;
            internal Mask(Transform t){group=t.GetComponent<CanvasGroup>();if(!group)group=t.gameObject.AddComponent<CanvasGroup>();}
            internal void Hide()
            {
                if(hidden || !group)return;
                alpha=group.alpha;blocks=group.blocksRaycasts;interaction=group.interactable;
                group.alpha=0;group.blocksRaycasts=false;group.interactable=false;hidden=true;
            }
            internal void Show()
            {
                if(!hidden)return;
                if(group){group.alpha=alpha;group.blocksRaycasts=blocks;group.interactable=interaction;}
                hidden=false;
            }
        }
        sealed class Route
        {
            internal string Id,Label;
            internal Button Native;
            internal UnityAction Listener;
        }
        readonly List<Route> routes=new List<Route>();
        readonly List<Mask> ice=new List<Mask>();
        Mask summaryMask,rankMask;
        ResultView view;
        ManagerScript manager;
        RectTransform canvas;
        Transform summary,rank;
        TMP_Text summaryText,rankText,rankRight;
        int handle=-1,frame=-1,lastAvailability=-1;
        bool showing,wasRanking,dirty=true,failed,iceHidden,detailRequested,gradeRequested;
        float nextBind;
        string lastText,lastRight,lastReward,returnRoute,returnLabel;

        internal void Refresh()
        {
            var scene=SceneManager.GetActiveScene();
            if(handle!=scene.handle){Dispose();handle=scene.handle;}
            if(failed || !scene.isLoaded || scene.name!="Skating" || frame==Time.frameCount)return;
            frame=Time.frameCount;
            try
            {
                if(!manager)
                {
                    if(Time.unscaledTime<nextBind)return;
                    nextBind=Time.unscaledTime+.15f;
                    var candidate=Object.FindFirstObjectByType<ManagerScript>();
                    if(!candidate || !candidate.statsScript || !candidate.scoresPlease || !candidate.endScreen || !candidate.totalTechText)return;
                    var c=candidate.totalTechText.GetComponentInParent<Canvas>(true);
                    if(!c || !SkatingInterface.ChineseFont)return;
                    manager=candidate;canvas=(RectTransform)c.rootCanvas.transform;
                    summary=manager.scoresPlease.transform;rank=manager.endScreen.transform;
                }
                bool card=summary.gameObject.activeInHierarchy, board=rank.gameObject.activeInHierarchy;
                if(manager.statsScript.Tutorial || manager.statsScript.Multiplayer || manager.isMultiplayer ||
                    manager.challenge || manager.trainingProgram || ResultPageReader.EventName(manager.statsScript)==null)
                {Leave();return;}
                if(manager.podiumUi && manager.podiumUi.activeInHierarchy)
                {
                    if(showing)ShowNative();TrackIce();return;
                }
                if(!card && !board){Leave();return;}
                if(summaryMask==null)Bind();
                TrackIce();
                bool ranking=board && !card;
                var current=ranking?rankText:summaryText;
                var source=current?current.text:null;
                var right=ranking && rankRight?rankRight.text:null;
                var competition=manager.competitionScript;
                var reward=ranking && competition && competition.xpGained && competition.xpGained.activeInHierarchy &&
                    competition.xpText && competition.xpText.isActiveAndEnabled?competition.xpText.text:null;
                int active=Available();
                if(showing && ranking==wasRanking && !dirty && source==lastText && right==lastRight && reward==lastReward && active==lastAvailability)return;
                bool detail=ranking && (ResultDetail.Published(right) || detailRequested && competition && competition.components && competition.components.activeInHierarchy);
                var model=detail?ResultDetail.Read(manager,right,gradeRequested):ResultPageReader.Read(manager,ranking);
                if(model==null){ShowNative();return;}
                if(ranking && !detail)
                {
                    returnRoute=model.Combined?"combined":model.Free?"free":Can("sp-ranks")?"sp-ranks":"short";
                    returnLabel=model.Combined?"返回总榜":"返回"+model.Segment+"排名";
                }
                if(detail)
                {
                    if(!Can(returnRoute))
                    {
                        returnRoute=Can("sp-ranks")?"sp-ranks":Can("free")?"free":Can("combined")?"combined":"short";
                        returnLabel="返回排名";
                    }
                    if(Can(returnRoute))model.Actions.Add(new KeyValuePair<string,string>("detail-back",returnLabel));
                }
                foreach(var route in routes)
                {
                    if(!Ready(route.Native))continue;
                    if(ranking==(route.Id=="rank"))continue;
                    if(detail && (route.Id=="short" || route.Id=="free" || route.Id=="combined" || route.Id=="sp-ranks" ||
                        model.Detail.Grades && route.Id.EndsWith("-goe",StringComparison.Ordinal) ||
                        !model.Detail.Grades && route.Id.EndsWith("-detail",StringComparison.Ordinal)))continue;
                    if(route.Id=="sp-ranks" || route.Id=="short" && !model.Free && !model.Combined ||
                        route.Id=="free" && model.Free && !model.Combined || route.Id=="combined" && model.Combined)continue;
                    string label=route.Label;
                    if(!detail && manager.freeProgram && (model.Combined || !model.Free))
                    {
                        if(route.Id=="fs-detail")label="自由滑动作明细";
                        if(route.Id=="fs-goe")label="自由滑执行分";
                    }
                    model.Actions.Add(new KeyValuePair<string,string>(route.Id,label));
                }
                if(model.Actions.Count==0){ShowNative();return;}
                if(view==null)view=new ResultView(canvas,SkatingInterface.ChineseFont,Press);
                view.Draw(model);
                if(ranking){summaryMask.Show();rankMask.Hide();}else{rankMask.Show();summaryMask.Hide();}
                showing=true;dirty=false;wasRanking=ranking;lastText=source;lastRight=right;lastReward=reward;lastAvailability=active;
            }
            catch(Exception e){Dispose();handle=scene.handle;failed=true;Debug.LogError("[FSL results] "+e);}
        }
        static bool Ready(Button button){return button && button.isActiveAndEnabled && button.interactable;}
        bool Can(string id){return routes.Exists(r=>r.Id==id && Ready(r.Native));}
        int Available()
        {
            int flags=0;for(int i=0;i<routes.Count;i++)if(Ready(routes[i].Native))flags|=1<<i;
            return flags;
        }
        void Bind()
        {
            summaryMask=new Mask(summary);rankMask=new Mask(rank);
            foreach(var t in summary.GetComponentsInChildren<TMP_Text>(true))
                if(!t.GetComponentInParent<Button>(true) && t.name=="Results")summaryText=t;
            var scores=rank.Find("scores");var right=rank.Find("scoresRight");
            if(scores)rankText=scores.GetComponent<TMP_Text>();if(right)rankRight=right.GetComponent<TMP_Text>();
            foreach(var b in summary.GetComponentsInChildren<Button>(true))if(b.name=="Results"){Add("rank","查看排名",b);break;}
            var menu=rank.Find("freeProgram Buttons");if(!menu)return;
            Add(menu,"All SP/free","advance","继续自由滑");
            Add(menu,"Show Total","initial-combined","查看总成绩");
            Add(menu,"All PROGRAMS/Podium","podium","查看领奖台");
            Add(menu,"All PROGRAMS/short","short","短节目排名");
            Add(menu,"All PROGRAMS/free","free","自由滑排名");
            Add(menu,"All PROGRAMS/total","combined","两段总成绩");
            Add(menu,"All SP/Details","sp-detail","动作明细");
            Add(menu,"All PROGRAMS/Details","fs-detail","动作明细");
            Add(menu,"All SP/Details 2 (1)","sp-goe","执行分明细");
            Add(menu,"All PROGRAMS/Details 2","fs-goe","执行分明细");
            Add(menu,"All SP/Menu","sp-menu","返回大厅");Add(menu,"All PROGRAMS/Menu","fs-menu","返回大厅");
            Add(menu,"All SP/Display","sp-ranks","短节目排名");
        }
        void Add(Transform parent,string path,string id,string label)
        {var t=parent.Find(path);if(t)Add(id,label,t.GetComponent<Button>());}
        void Add(string id,string label,Button b)
        {
            if(!b)return;
            var route=new Route{Id=id,Label=label,Native=b};
            route.Listener=delegate{
                gradeRequested=id.EndsWith("-goe",StringComparison.Ordinal);
                detailRequested=gradeRequested || id.EndsWith("-detail",StringComparison.Ordinal);
                dirty=true;
            };
            b.onClick.AddListener(route.Listener);routes.Add(route);
        }
        void Press(string id)
        {
            if(ScoreNotice.Active)return;
            if(id=="detail-back")id=returnRoute;
            foreach(var r in routes)
            {
                if(r.Id!=id || !Ready(r.Native))continue;
                var mask=id=="rank"?summaryMask:rankMask;
                mask.Show();
                try{if(r.Native.IsInteractable())r.Native.onClick.Invoke();}
                finally{mask.Hide();dirty=true;frame=-1;Refresh();}
                return;
            }
        }
        void TrackIce()
        {
            if(ice.Count==0)foreach(var n in IceOnly)
            {
                var t=canvas.Find(n);if(!t)continue;
                ice.Add(new Mask(t));
            }
            foreach(var m in ice)m.Hide();iceHidden=true;
        }
        void ShowNative()
        {
            if(summaryMask!=null)summaryMask.Show();if(rankMask!=null)rankMask.Show();
            if(view!=null)view.Hide();
            showing=false;dirty=true;
        }
        void Leave()
        {
            if(showing)ShowNative();if(iceHidden){foreach(var m in ice)m.Show();iceHidden=false;}
            returnRoute=returnLabel=null;detailRequested=gradeRequested=false;
        }
        public void Dispose()
        {
            ShowNative();Leave();
            foreach(var r in routes)if(r.Native)r.Native.onClick.RemoveListener(r.Listener);
            routes.Clear();ice.Clear();
            if(view!=null)view.Dispose();
            view=null;manager=null;summary=null;rank=null;summaryText=null;rankText=null;rankRight=null;
            canvas=null;summaryMask=null;rankMask=null;handle=-1;frame=-1;nextBind=0;failed=false;lastText=lastRight=lastReward=null;
        }
    }
}
