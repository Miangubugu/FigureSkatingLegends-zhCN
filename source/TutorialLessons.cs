using UnityEngine;
using System.Globalization;

namespace FslVisual
{
    // JumpKinds follows the independent counters in the player, not the Tab groups.
    internal static class TutorialLessons
    {
        internal struct Lesson
        {
            internal string Section, Title, Hint, Key, Verb, Tip, Goal, Progress, Support, Kinds;
            internal Lesson(string section,string title,string hint,string key,string verb,string tip,string goal,string progress,string support)
            {
                Section=section;Title=title;Hint=hint;Key=key;Verb=verb;Tip=tip;Goal=goal;Progress=progress;Support=support;Kinds="";
            }
        }

        static readonly string[] Names={"阿克塞尔跳","后外点冰跳","后外结环跳","后内结环跳","后内点冰跳","勾手跳"};
        static readonly string[] Charge={"按住约 1.6 秒，松开起跳","按约半秒，松开起跳","按约 1.3 秒，松开起跳","按约 1 秒，松开起跳","按约 1.8 秒，松开起跳","按约 2.8 秒，松开起跳"};
        static readonly string[] Tips={"向前滑行起跳，空中按住 Q 转体。","超过 1 秒会跳成后外结环。","短于 1 秒会跳成后外点冰。","超过 1.5 秒会跳成后内点冰。","短于 1.5 秒会跳成后内结环。","倒滑起跳，注意蓄力和落冰时机。"};
        static readonly string[] Groups={"","后外点冰／后外结环","后内结环／后内点冰","勾手跳"};
        static readonly int[] GroupIndex={0,1,1,2,2,3};
        internal static string JumpName(int i){return i>=0 && i<Names.Length ? Names[i] : "";}
        internal static string JumpChoice(TutorialFrame f)
        {
            int group=Mathf.Clamp(f.SelectedGroup,1,3);
            return f.Reversed?"倒滑 · 第 "+group+" 组 · "+Groups[group]:"前滑 · 阿克塞尔跳";
        }
        internal static string StepChoice(TutorialFrame f){return f.SelectedStep==2 ? "编排接续步" : "接续步";}
        internal static string SpinChoice(TutorialFrame f){return string.IsNullOrEmpty(f.SpinChoice)?"旋转 "+f.SelectedSpin:f.SpinChoice;}
        internal static int Count(TutorialFrame f,int index)
        {
            return f.JumpKinds!=null && index<f.JumpKinds.Length?f.JumpKinds[index]:0;
        }
        internal static int CountKinds(TutorialFrame f)
        {
            int count=0;
            for(int i=0;i<Names.Length;i++)if(Count(f,i)>=2)count++;
            return count;
        }
        internal static int Target(TutorialFrame f)
        {
            int activeGroup=f.Reversed?f.SelectedGroup:0;
            int first=-1;
            for(int i=0;i<Names.Length;i++)
            {
                if(Count(f,i)>=2)continue;
                if(first<0)first=i;
                if(GroupIndex[i]==activeGroup)return i;
            }
            return first;
        }
        static Lesson Jump(TutorialFrame f,int target)
        {
            if(target<0)return new Lesson("六种跳跃","六种跳跃均已完成","接下来练习连续起跳。","","准备练习联跳","","练习进度","6 / 6 种","");
            int group=GroupIndex[target];
            bool reverse=group!=0;
            string key="Enter",verb=Charge[target],tip=Tips[target];
            string hint="当前　"+JumpChoice(f);
            if(!f.Grounded)
            {
                key="Q";verb="腾空后按住转体";tip="对准落冰方向，留意这一跳的判定。";
            }
            else if(f.Reversed!=reverse)
            {
                key="Q";verb=reverse?"转身，切换为倒滑":"转身，切换为前滑";tip=reverse?"倒滑后再选择跳跃组。":"向前滑行时可做阿克塞尔跳。";
            }
            else if(reverse && f.SelectedGroup!=group)
            {
                key="Tab";verb="切换跳跃组";tip="选到「"+Groups[group]+"」再起跳。";
            }
            var result=new Lesson("六种跳跃","练习"+Names[target],hint,key,verb,tip,"本项进度",Mathf.Min(Count(f,target),2)+" / 2","Q  空中转体      Tab  切换跳跃组");
            result.Kinds="已完成 "+CountKinds(f)+" / 6 种";
            return result;
        }
        internal static Lesson Describe(TutorialFrame f,int stage)
        {
            switch(stage)
            {
                case 0:return new Lesson("移动","滑行中转一次身",f.Reversed?"当前　倒滑":"当前　前滑","Q","滑行时轻按一次","按住 W、A、S 或 D 滑行，轻按 Q 转身。","接下来练习","第一次跳跃","空格  冲刺");
                case 1:
                    var first=Jump(f,1);first.Section="第一次跳跃";first.Title="试一次后外点冰跳";first.Goal="起跳次数";
                    first.Progress=Mathf.Min(f.Jumps,1)+" / 1";first.Kinds="";return first;
                case 2:return Jump(f,f.TargetJump);
                case 3:return new Lesson("联跳","把两次跳跃连起来","当前　"+JumpChoice(f),f.Grounded?"Enter":"Q",f.Grounded?"红线还在时，接第二跳":"腾空后按住转体","第一跳落冰后保持滑行，沿冰上红线接跳。","已完成联跳",Mathf.Min(f.Combos,3)+" / 3","Q  空中转体      空格  冲刺");
                case 4:
                    if(f.SequenceActive && !f.ChoreoActive)
                        return new Lesson("接续步","滑进数字圈再转身","当前预选　"+StepChoice(f),f.StepInside?"Q":"WASD",f.StepInside?"现在转身，收下步点":"先把冰刀滑进数字圈","圈内按 Q 收下 +1 至 +4，8 个步点升一级。","本套步点",f.StepPoints+" 点","WASD  滑行      Q  圈内转身");
                    return SequenceSetup(f,false);
                case 5:
                    if(f.SequenceActive && f.ChoreoActive)
                        return new Lesson("编排接续步","滑过蓝圈和绿圈","当前预选　"+StepChoice(f),"WASD","滑过彩圈，自动做动作","蓝圈触发编排，绿圈触发编舞。绕开黑圈。","本套已过圈",f.SequenceTiles+" 个","空格  冲刺");
                    return SequenceSetup(f,true);
                case 6:return new Lesson("原地旋转","练习三次旋转","当前　"+SpinChoice(f),"右 Ctrl","按住开始旋转","用 Q 转体，松开旋转键后查看本次得分。","已完成旋转",Mathf.Min(f.Spins,3)+" / 3","Tab  切换旋转动作      Q  转体");
                case 7:return new Lesson("技术动作","技术练习完成","你已练完跳跃、步法和旋转。","","接下来拾取冰面标记","标记出现后，滑过去就能拾取。","下一项","冰面标记","");
                case 8:return new Lesson("冰面标记",f.Pickups>=10?"10 个标记已集齐":"任取 10 个冰面标记",f.Spawned>0?"冰上共投放 "+f.Spawned+" 个标记":"滑向彩色标记。","WASD","滑过标记即可拾取","每种颜色都算 1 个。集齐 10 个进入音乐练习。","已拾取",Mathf.Clamp(f.Pickups,0,10)+" / 10","空格  冲刺");
                case 9:return new Lesson("音乐性","提前跳，在亮区落冰","当前　"+JumpChoice(f),f.Grounded?"Enter":"Q",f.Grounded?"提前起跳":"空中转体，准备落冰","瞄准倒计时归零的那一刻落冰，最高 +3。","音乐性得分",f.MusicPoints.ToString("0.##",CultureInfo.InvariantCulture)+" / 6","");
                default:return new Lesson("音乐性","冰上教学已达标","本次音乐性目标为 6 分。","","即将进入结算","可以返回大厅参赛，或再练一次。","音乐性得分",f.MusicPoints.ToString("0.##",CultureInfo.InvariantCulture)+" / 6","");
            }
        }
        static Lesson SequenceSetup(TutorialFrame f,bool choreo)
        {
            string name=choreo?"编排接续步":"接续步";
            bool selected=f.SelectedStep==(choreo?2:1);
            return new Lesson(name,"开始一套"+name,"当前　"+StepChoice(f),selected?"E":"Tab",
                selected?"开始"+name:"切换到"+name,choreo?"滑过绿圈触发编舞，黑圈会让你失衡。":"滑进 +1 至 +4 的数字圈，进圈后按 Q。",
                "本套结束时","自动结算","Tab  切换动作");
        }
    }
}
