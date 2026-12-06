using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using TMPro;

namespace FslVisual
{
    internal sealed class ResultDetail
    {
        internal sealed class Element {internal string Name,Base,Execution,Total;}
        internal readonly List<Element> Elements=new List<Element>();
        internal bool Grades,UseReport;
        internal readonly List<string> Report=new List<string>();
        internal string Skills,Presentation,Composition,Factor,Execution;
        static readonly Regex Tags=new Regex(@"</?(?:color|size|align)(?:=[^>]+)?>",RegexOptions.IgnoreCase);
        static readonly Regex Coefficient=new Regex(@"×\s*[-+]?\d+(?:[.,]\d+)?");
        static readonly Regex ExecutionTotal=new Regex(@"(?:Average )?GOE:\s*([-+]?\d+(?:[.,]\d+)?(?:[Ee][-+]?\d+)?)");
        static readonly Regex RowNumber=new Regex(@"(?m)^\s*\d+\.");
        internal static bool Published(string right)
        {return !string.IsNullOrEmpty(right) && right.Contains("Technical Elements") && right.Contains("Total Technical Score:");}

        static string Component(competitionScript c,string path)
        {
            if(!c.components)return null;
            var node=c.components.transform.Find(path);var t=node?node.GetComponent<TMP_Text>():null;
            return t?Tags.Replace(t.text??"","").Trim():null;
        }
        static string F(float value){return value.ToString("F2",CultureInfo.InvariantCulture);}
        void Copy(TMP_Text native)
        {
            if(!native)return;
            var value=native.text??"";
            if(native.textPreprocessor!=null)value=native.textPreprocessor.PreprocessText(value)??value;
            foreach(var line in Tags.Replace(value,"").Replace("\r","").Split(new[]{'\n'}))
                if(!string.IsNullOrWhiteSpace(line))Report.Add(line.Trim());
        }
        internal static ResultPageModel Read(ManagerScript m,string publishedRight,bool gradeRequested)
        {
            var c=m.competitionScript;if(!c)return null;
            string left=c.scores?c.scores.text??"":"",right=Tags.Replace(publishedRight??"","");
            var d=new ResultDetail{Grades=gradeRequested || right.Contains("Average GOE:")};
            var factor=Coefficient.Match(Tags.Replace(left,""));var execution=ExecutionTotal.Match(right);
            d.Factor=factor.Value.Replace(" ","");d.Execution=execution.Groups[1].Value;
            d.Skills=Component(c,"SS/SS (1)/SSText");d.Presentation=Component(c,"PR/PR/TRTExt");d.Composition=Component(c,"CO/CO/COText");
            d.Copy(c.scoresRight);d.Copy(c.scores);
            if(c.components)foreach(var t in c.components.GetComponentsInChildren<TMP_Text>(false))d.Copy(t);
            var elements=m.skater?m.skater.AllElements:null;
            d.UseReport=!Published(publishedRight) || !factor.Success || !execution.Success || elements==null ||
                RowNumber.Matches(right).Count!=elements.Count || string.IsNullOrEmpty(d.Skills) ||
                string.IsNullOrEmpty(d.Presentation) || string.IsNullOrEmpty(d.Composition);
            var translator=c.scoresRight?c.scoresRight.textPreprocessor:null;
            if(!d.UseReport)foreach(var e in elements)
            {
                if(e==null){d.UseReport=true;break;}
                var name=e.name??"";var localized=translator!=null?translator.PreprocessText(name):name;
                d.Elements.Add(new Element{Name=Tags.Replace(localized??name,""),Base=F(e.baseValue),Execution=F(d.Grades?e.goe5:e.goe),Total=F(e.totalScore)});
            }
            return new ResultPageModel{Ranking=true,Free=m.freeProgram,Event=ResultPageReader.EventName(m.statsScript),
                Segment=m.freeProgram?"自由滑":"短节目",Player=m.statsScript.playerName,Total=F(m.totalScore),
                Components=F(m.totalComponentsScore),Tech=F(m.totalTechScore),Deduction=F(m.penalties),
                BestTech=ResultPageReader.Best(c.pbT),BestComponents=ResultPageReader.Best(c.pbC),BestTotal=ResultPageReader.Best(c.pbTotal),Detail=d};
        }
    }
}
