using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;

namespace FslVisual
{
    internal sealed class ResultPageModel
    {
        public bool Ranking, Combined, Free, BestTech, BestComponents, BestTotal;
        public string Event, Segment, Player, Total, Tech, Components, Deduction, Rank, Reward;
        public readonly List<ResultPageRow> Rows=new List<ResultPageRow>();
        public readonly List<KeyValuePair<string,string>> Actions=new List<KeyValuePair<string,string>>();
        public ResultDetail Detail;
    }

    internal sealed class ResultPageRow
    {
        public string Rank, Name, Total, Tech, Components, ShortTotal, FreeTotal;
        public bool Mine;
    }

    internal static class ResultPageReader
    {
        static readonly FieldInfo Players=typeof(competitionScript).GetField("playersa",BindingFlags.NonPublic|BindingFlags.Instance);
        const string Number=@"[-+]?[0-9]+(?:[.,][0-9]+)?(?:[Ee][-+]?[0-9]+)?";
        static readonly Regex Row=new Regex(@"<size=\d+><color=[^>]+>(?<rank>\d+)\.</color> (?<name>[^\r\n]*?) : (?<a>"+Number+") : (?<b>"+Number+") : (?<c>"+Number+")</size>",RegexOptions.CultureInvariant);
        const string PlayerColor="<color=#00FF00>";

        static bool Flag(bool[] values,int index){return values!=null && index<values.Length && values[index];}
        internal static string EventName(StatsScript s)
        {
            if(!s || s.Tutorial || s.Multiplayer || s.europeans2025 || s.continents2025 || s.worlds2025 || s.grandPrix2025)return null;
            int i=s.manGame?0:1;
            if(Flag(s.SuperCup,i) || Flag(s.BlindCup,i) || Flag(s.MysteryCup,i) || Flag(s.Mega,i))return null;
            // Native competition titles take precedence in this order if an old save has overlapping flags.
            if(Flag(s.Olympics,i))return "传奇杯";
            if(Flag(s.worldChampionship,i))return "世界锦标赛";
            if(Flag(s.GrandPri3,i))return "大奖赛总决赛";
            if(Flag(s.GrandPri2,i))return "大奖赛第二站";
            if(Flag(s.GrandPri1,i))return "大奖赛第一站";
            if(Flag(s.localDivision,i))return "地区组";
            return Flag(s.begginersDivision,i)?"入门组":null;
        }

        internal static ResultPageModel Read(ManagerScript manager,bool ranking)
        {
            if(!manager || !manager.ProgramEnded || manager.isMultiplayer || manager.challenge || manager.shortProgram==manager.freeProgram)return null;
            var stats=manager.statsScript;var c=manager.competitionScript;
            var meet=EventName(stats);
            if(meet==null || !c || c.mega || Players==null)return null;
            var roster=Players.GetValue(c) as List<competitionScript.Player>;
            if(roster==null || roster.Count==0)return null;
            var marked=PlayerName(roster,stats.playerName);
            if(marked==null)return null;
            var page=new ResultPageModel{Ranking=ranking,Event=meet,Player=marked,Free=manager.freeProgram,Segment=manager.freeProgram?"自由滑":"短节目"};
            if(ranking)
            {
                if(!c.scores || !FillTable(page,c.scores.text,roster))return null;
                if(!page.Combined && page.Free==manager.freeProgram && Finite(manager.penalties))
                {
                    page.Deduction=Score(manager.penalties);
                    page.BestTech=Best(c.pbT);page.BestComponents=Best(c.pbC);page.BestTotal=Best(c.pbTotal);
                }
                if(c.xpGained && c.xpGained.activeInHierarchy && c.xpText && c.xpText.isActiveAndEnabled)
                {
                    string xp=ReadScore(c.xpText.text??"");
                    if(xp!=null)page.Reward="赛事经验　"+xp+" XP";
                }
                return page;
            }
            if(!c.scoresPlease || string.IsNullOrEmpty(c.scoresPlease.text) || c.myPosition2<1 || c.myPosition2>roster.Count)return null;
            if(!Finite(manager.totalScore) || !Finite(manager.totalTechScore) || !Finite(manager.totalComponentsScore) || !Finite(manager.penalties))return null;
            page.Total=Score(manager.totalScore);page.Tech=Score(manager.totalTechScore);page.Components=Score(manager.totalComponentsScore);
            page.Deduction=Score(manager.penalties);page.Rank=c.myPosition2.ToString(CultureInfo.InvariantCulture);
            page.BestTech=Best(c.pbT);page.BestComponents=Best(c.pbC);page.BestTotal=Best(c.pbTotal);
            return page;
        }

        internal static bool Best(string text){return !string.IsNullOrEmpty(text) && text.Contains("PB");}
        static bool Finite(float n){return !float.IsInfinity(n) && !float.IsNaN(n);}
        static string Score(float n){return n.ToString("0.00",CultureInfo.InvariantCulture);}

        static string PlayerName(IList<competitionScript.Player> roster,string saved)
        {
            if(!string.IsNullOrWhiteSpace(saved))return saved;
            // The native roster also marks the active skater in saves without a profile name.
            string found=null;
            foreach(var row in roster)
            {
                string name=row==null?null:row.name;
                if(name==null || !name.StartsWith(PlayerColor,StringComparison.Ordinal) || !name.EndsWith("</color>",StringComparison.Ordinal))continue;
                if(found!=null)return null;
                found=name.Substring(PlayerColor.Length,name.Length-PlayerColor.Length-"</color>".Length);
            }
            return found;
        }

        internal static bool FillTable(ResultPageModel page,string text,IList<competitionScript.Player> roster)
        {
            if(string.IsNullOrEmpty(text))return false;
            if(text.StartsWith("<align=center><size=20>Combined Programs Score</align>",StringComparison.Ordinal))
                {page.Combined=true;page.Free=false;page.Segment="总榜";}
            else if(text.StartsWith("<align=center><size=20>Free Skating</align>",StringComparison.Ordinal))
                {page.Free=true;page.Segment="自由滑";}
            else if(text.StartsWith("<align=center><size=20>Short Program</align>",StringComparison.Ordinal))
                {page.Free=false;page.Segment="短节目";}
            else return false;

            // findSP/findFS can re-sort playersa after a different leaderboard tab has already rendered.
            // Follow the actual published row order and cross-check every named row against the native roster.
            var names=new Dictionary<string,int>(StringComparer.Ordinal);
            foreach(var p in roster)
            {
                if(p==null || p.name==null)return false;
                int count;names.TryGetValue(p.name,out count);names[p.name]=count+1;
            }
            string marked=PlayerColor+page.Player+"</color>";
            ResultPageRow mine=null;
            foreach(Match match in Row.Matches(text))
            {
                string rank=match.Groups["rank"].Value,name=match.Groups["name"].Value;
                int count;
                if(rank!=(page.Rows.Count+1).ToString(CultureInfo.InvariantCulture) || !names.TryGetValue(name,out count) || count==0)return false;
                names[name]=count-1;
                string a=ReadScore(match.Groups["a"].Value),b=ReadScore(match.Groups["b"].Value),total=ReadScore(match.Groups["c"].Value);
                if(a==null || b==null || total==null)return false;
                var row=new ResultPageRow{Rank=rank,Mine=name==marked,Name=name==marked?page.Player:name,Total=total};
                if(page.Combined){row.ShortTotal=a;row.FreeTotal=b;}
                else{row.Components=a;row.Tech=b;}
                if(row.Mine){if(mine!=null)return false;mine=row;}
                page.Rows.Add(row);
            }
            if(mine==null || page.Rows.Count!=roster.Count)return false;
            page.Total=mine.Total;page.Rank=mine.Rank;page.Tech=mine.Tech;page.Components=mine.Components;
            return true;
        }

        static string ReadScore(string value)
        {
            float number;
            return float.TryParse(value.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out number) && Finite(number)?Score(number):null;
        }
    }
}
