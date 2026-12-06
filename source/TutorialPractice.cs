using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FslVisual
{
    // Observes the same trigger as each native tile. The game remains the sole source of points.
    internal sealed class TutorialCircleContact : MonoBehaviour
    {
        internal TutorialPractice Owner;
        internal Component Tile;
        internal int Mode;
        internal bool Entered, Accepted;
        internal int Kind
        {
            get
            {
                if (Mode==4) return 1;
                if (Mode==5) return Tile.CompareTag("green") ? 3 : Tile.CompareTag("red") ? 4 : 2;
                var pickup=Tile as ComponentsTile;
                return pickup ? 10+pickup.randomNumber : 0;
            }
        }
        void OnTriggerEnter(Collider other) { Enter(other); }
        void OnTriggerStay(Collider other) { if (!Entered) Enter(other); }
        void Enter(Collider other)
        {
            if (Owner==null || Entered || !other.CompareTag("Player")) return;
            Entered=true; Owner.Enter(this);
        }
        void OnTriggerExit(Collider other)
        {
            if (Owner==null || !Entered || !other.CompareTag("Player")) return;
            Entered=false; Owner.Exit(this);
        }
    }

    internal sealed class TutorialPractice : IDisposable
    {
        static readonly CultureInfo Invariant=CultureInfo.InvariantCulture;
        readonly List<TutorialCircleContact> markers=new List<TutorialCircleContact>();
        readonly int[] priorJumps=new int[6];
        int lastStage=-1, lastPoints, lastTiles, lastPickups, target=-1, pickedTypes, mode, sequenceNumber=-1, contactKind, feedbackKind;
        int lastRevision;
        float lastMusic, priorBeat, until, nextScan;
        string feedback="", lastMusicReceipt="";
        TutorialCircleContact inside;
        bool missed;

        internal void Enter(TutorialCircleContact tile)
        {
            inside=tile;
            contactKind=tile.Kind;
        }
        internal void Exit(TutorialCircleContact tile)
        {
            if (inside!=tile) return;
            if (tile.Mode==4 && !tile.Accepted) missed=true;
            inside=null;
        }
        void Say(string value,int kind)
        {
            feedback=value; feedbackKind=kind; until=Time.unscaledTime+3.2f;
        }
        internal void Read(Skater s,TutorialFrame f)
        {
            if (lastStage<0 || f.Opening || f.Stage<lastStage)
            {
                target=-1; pickedTypes=0; feedback=""; lastMusicReceipt=""; until=0; feedbackKind=0;
                ResetCounters(f);
            }
            if (f.Stage==2 && target<0) target=TutorialLessons.Target(f);
            int currentTarget=target;
            bool creditedJump=false;
            for (int i=0;i<priorJumps.Length;i++)
            {
                if (f.JumpKinds[i]>priorJumps[i] && (lastStage==1 || lastStage==2))
                {
                    string action=TutorialLessons.JumpName(i);
                    string result=currentTarget<0 || currentTarget==i ?
                        "本项 "+Mathf.Min(2,f.JumpKinds[i])+"/2" : "目标仍是"+TutorialLessons.JumpName(currentTarget);
                    Say("你跳了"+action+" · "+result,0);
                    creditedJump=true;
                }
                priorJumps[i]=f.JumpKinds[i];
            }
            if (f.Stage==2 && currentTarget>=0 && f.JumpKinds[currentTarget]>=2)
                target=TutorialLessons.Target(f);
            f.TargetJump=target;
            var sequence=s.stepSequence;
            int next=f.SequenceActive && (f.Stage==4 || f.Stage==5) ? (f.ChoreoActive?5:4) :
                f.Stage==8 ? 8 : 0;
            int number=sequence && (next==4 || next==5) ? sequence.totalStepSequences : -1;
            bool changed=mode!=next || number!=sequenceNumber;
            // The last pickup or circle can advance the lesson in the same Unity update.
            if (mode==4)
            {
                if (f.StepPoints>lastPoints)
                {
                    if (inside) inside.Accepted=true;
                    Say("步点 +"+(f.StepPoints-lastPoints)+" · 本套 "+f.StepPoints+" 点",1);
                    missed=false;
                }
                else if (missed && !changed) Say("这个圈滑过了 · 下一个圈内再按转体键",5);
                missed=false;
            }
            else if (mode==5 && f.SequenceTiles>lastTiles)
            {
                if (inside) inside.Accepted=true;
                string actual=contactKind==3 ? "绿圈 · 已触发编舞" : contactKind==4 ?
                    (s.fell ? "黑圈 · 摔倒" : "黑圈 · 失去平衡") : contactKind==2 ? "蓝圈 · 已完成编排动作" : "已完成编排动作";
                Say(actual,contactKind); contactKind=0;
            }
            if (f.Pickups>lastPickups && (mode==8 || lastStage==8))
            {
                int kind=f.Pickups-lastPickups==1?contactKind:0;
                bool first=kind>=10 && kind<=15 && (pickedTypes&(1<<kind))==0;
                if (first) pickedTypes|=1<<kind;
                string effect=kind==14?"橙色火箭 · 已加速":kind==13?"黄色标记 · 已恢复体力":
                    kind==15?"绿色标记 · 已转身":kind==10?"蓝色标记 · 已做基础动作":"已触发动作";
                Say((first?effect+" · ":"")+"已拾取 "+Mathf.Min(f.Pickups,10)+"/10",kind);
                contactKind=0;
            }
            if (lastStage==9 && f.MusicPoints>lastMusic+.005f)
            {
                float gain=f.MusicPoints-lastMusic;
                float t=f.BeatTimer>.1f?f.BeatTimer:priorBeat;
                string timing=gain>=2.995f?"踩中亮区":t<2f?"落早了":"落晚了";
                lastMusicReceipt=timing+" · 本次音乐性 +"+gain.ToString("0.##",Invariant);
                Say(lastMusicReceipt+" · 累计 "+f.MusicPoints.ToString("0.##",Invariant)+"/6",0);
            }
            else if (lastStage==9 && f.Stage==9 && f.ActionRevision>lastRevision && f.Grounded && !creditedJump && f.BeatTimer<=.1f)
                Say("落冰在拍点窗口外 · 本次音乐性 +0",0);
            if (changed)
            {
                ClearMarkers(); mode=next; sequenceNumber=number; nextScan=0; contactKind=0; missed=false;
            }
            if (mode!=0 && markers.Count==0 && Time.unscaledTime>=nextScan)
            {
                nextScan=Time.unscaledTime+.15f;
                if (mode==4) Watch<StepTile>(s);
                else if (mode==5) Watch<choreoTile>(s);
                else Watch<ComponentsTile>(s);
            }
            int nearest=0;
            float best=12f*12f;
            var position=s.transform.position;
            foreach (var marker in markers)
            {
                if (!marker || !marker.Tile || marker.Accepted || !marker.gameObject.activeInHierarchy) continue;
                var p=marker.transform.position;
                float x=p.x-position.x, z=p.z-position.z, d=x*x+z*z;
                if (d>=best) continue;
                best=d; nearest=marker.Kind;
            }
            f.StepInside=mode==4 && inside && inside.Entered && !inside.Accepted;
            f.MarkerKind=nearest; f.Nearby=Near(nearest);
            f.Feedback=Time.unscaledTime<until?feedback:""; f.FeedbackKind=feedbackKind; f.LastMusic=lastMusicReceipt;
            ResetCounters(f);
        }
        void ResetCounters(TutorialFrame f)
        {
            lastPoints=f.StepPoints; lastTiles=f.SequenceTiles; lastPickups=f.Pickups; lastMusic=f.MusicPoints;
            priorBeat=f.BeatTimer; lastRevision=f.ActionRevision; lastStage=f.Stage;
            Array.Copy(f.JumpKinds,priorJumps,priorJumps.Length);
        }
        void Watch<T>(Skater s) where T:Component
        {
            foreach (var tile in Object.FindObjectsByType<T>(FindObjectsInactive.Exclude,FindObjectsSortMode.None))
            {
                if (tile.gameObject.scene.handle!=s.gameObject.scene.handle) continue;
                var marker=tile.gameObject.AddComponent<TutorialCircleContact>();
                marker.Tile=tile; marker.Mode=mode; marker.Owner=this; markers.Add(marker);
            }
        }
        static string Near(int kind)
        {
            switch (kind)
            {
                case 1:return "前方数字圈 · 冰刀进圈后按转体键";
                case 2:return "蓝圈 · 滑过做编排动作";
                case 3:return "绿圈 · 滑过自动做编舞";
                case 4:return "黑圈 · 绕开旋转障碍";
                case 10:return "蓝色标记 · 滑过做基础动作";
                case 13:return "黄色标记 · 滑过恢复体力";
                case 14:return "橙色火箭 · 滑过短时加速";
                case 15:return "绿色标记 · 滑过转身";
                default:return "";
            }
        }
        void ClearMarkers()
        {
            foreach (var m in markers) if (m) {m.Owner=null; Object.Destroy(m);}
            markers.Clear(); inside=null;
        }
        public void Dispose() {ClearMarkers();}
    }
}
