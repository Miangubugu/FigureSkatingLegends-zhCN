using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using UObject = UnityEngine.Object;

namespace FslVisual
{
    internal static partial class SkatingInterface
    {
        private static readonly Dictionary<string, string> Words = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<TMP_Text, LabelState> Labels = new Dictionary<TMP_Text, LabelState>();
        private static readonly Dictionary<Image, PanelState> Panels = new Dictionary<Image, PanelState>();
        private static readonly HashSet<Transform> Sections = new HashSet<Transform>();
        private static readonly Dictionary<RectTransform,LayoutState> Layouts = new Dictionary<RectTransform,LayoutState>();
        private static readonly List<Image> NewSurfaces = new List<Image>();
        private static readonly List<GameObject> ExtraLabels = new List<GameObject>();
        private static readonly Color Ink = new Color32(17, 42, 56, 255);
        private static readonly Color Accent = new Color32(170, 230, 214, 255);
        private static readonly Color Paper = new Color32(236, 245, 242, 255);
        private static readonly Regex WhiteSpace = new Regex(@"\s+");
        private static readonly Regex Markup = new Regex(@"(<[A-Za-z/#][^>\n]{0,100}>)");
        private static readonly Regex TournamentDate = new Regex(@"(?<w>星期[一二三四五六日天]),?\s*(?<d>\d{1,2})\s*(?<m>[一二三四五六七八九十]+月)\s*(?<y>\d{4})");
        private static readonly Regex StatNumbers = new Regex(@"(?:<color=(?<color>[^>]+)>)?[ \t]*(?<field>Total Triple Combos|Total Step/Choreo?|Total Combos|Total Spins|Total Jumps|Axels|ToeLoops|Loops|Salchows|Flips|Lutze?s):?[ \t]*(?<value>\d+(?:[ \t]*/[ \t]*\d+)?)",RegexOptions.IgnoreCase);
        private static readonly Regex RankedName = new Regex(@"^\s*(?:<[^>]+>\s*)*\d+\.?(?:</[^>]+>)*\s+");
        private static readonly Regex EmptySlot = new Regex(@"(?m)^(\d+\.)[ \t]*\r?$");
        private static readonly Regex CardRank = new Regex(@"名次\s*[:：]\s*(\d+)");
        private static Regex phrases;
        private static TMP_FontAsset font;
        internal static TMP_FontAsset ChineseFont { get { return font; } }
        private static Material fallbackIceInk;
        private static Sprite plate;
        private static Texture2D plateTexture;
        private static int sceneHandle = -1;
        private static readonly HashSet<string> HudRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "ScoreUi", "Timer", "Speed", "Energy", "AttentionUi", "selected Jump" };

        internal static void Initialize(string pluginDir)
        {
            string file = Path.Combine(pluginDir, "zh-CN.tsv");
            foreach (string line in Lines(file))
            {
                int split = line.IndexOf('\t');
                if (split < 1) continue;
                string key = line.Substring(0, split).Replace("\\n", "\n");
                Words[Key(key)] = line.Substring(split + 1).Replace("\\n", "\n");
            }
            string tokenFile = Path.Combine(pluginDir, "zh-HUD.tsv");
            var tokens = new List<string>();
            foreach (string line in Lines(tokenFile))
            {
                var parts = line.Split('\t');
                if (parts.Length != 2) continue;
                Words[Key(parts[0])] = parts[1];
                tokens.Add(parts[0]);
            }
            tokens.Sort(delegate(string a, string b) { return b.Length.CompareTo(a.Length); });
            for (int i = 0; i < tokens.Count; ++i) tokens[i] = Regex.Escape(tokens[i]);
            phrases = new Regex(@"(?<![A-Za-z])(?:" + string.Join("|", tokens.ToArray()) + @")(?![A-Za-z])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            string systemFonts = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
            foreach (string name in new string[] { "msyh.ttc", "NotoSansSC-VF.ttf", "simhei.ttf", "simsun.ttc" })
            {
                string path = Path.Combine(systemFonts, name);
                if (!File.Exists(path)) continue;
                try
                {
                    var candidate = TMP_FontAsset.CreateFontAsset(path, 0, 52, 5, GlyphRenderMode.SDFAA, 2048, 2048);
                    if (candidate != null && candidate.TryAddCharacters("冰场选手音乐比赛完成", false))
                    {
                        font = candidate;
                        legacyFont=FindLegacyFont();
                        // LocalizedStrings can install rich-text fonts after the native component
                        // has been bound. Register a fallback for that original material as well.
                        var fallbacks=TMP_Settings.fallbackFontAssets;
                        if(fallbacks!=null && !fallbacks.Contains(font))fallbacks.Add(font);
                        font.name = "FSL Chinese";
                        UObject.DontDestroyOnLoad(font);
                        Debug.Log("[FSL UI] Chinese font: " + path);
                        break;
                    }
                    if (candidate != null) UObject.Destroy(candidate);
                }
                catch (Exception err) { Debug.LogWarning("[FSL UI] " + name + ": " + err.Message); }
            }
            if (!font)
            {
                font = TMP_Settings.defaultFontAsset;
                if (!font) throw new InvalidOperationException("No UI font could be opened.");
                ModLanguage.UseLatinFont();
                Debug.LogWarning("[FSL UI] Using the game font and English; install a Chinese Windows font to display Chinese.");
            }
            plate = MakePlate();
            SurfaceIcons.Load(pluginDir);
            Debug.Log("[FSL UI] Loaded " + Words.Count + " translation keys.");
        }

        static Font FindLegacyFont()
        {
            // The stripped player keeps Font(family), but has no CreateDynamicFontFromOSFont.
            foreach(string family in new[]{"Microsoft YaHei","Microsoft YaHei UI","Noto Sans SC","SimHei","SimSun"})
            {
                var candidate=new Font(family);
                if(candidate.dynamic && candidate.HasCharacter('冰') && candidate.HasCharacter('A'))
                {
                    UObject.DontDestroyOnLoad(candidate);
                    return candidate;
                }
                UObject.Destroy(candidate);
            }
            return null;
        }

        private static IEnumerable<string> Lines(string file)
        {
            using (var reader = new StreamReader(File.OpenRead(file), true))
            {
                string line;
                while ((line = reader.ReadLine()) != null) yield return line;
            }
        }
        private static string Key(string text) { return WhiteSpace.Replace(text.Trim(), " "); }

        private sealed class Translator : ITextPreprocessor
        {
            internal ITextPreprocessor Previous;
            internal bool Dynamic, IceLocale, CustomMusicSlot;
            internal bool Protected;
            internal bool OnDark;
            internal bool ScoreTable;
            internal bool Schedule;
            internal string Caption;
            internal bool Stats, Keys, MusicStrip, CompositionClock, Declaration, RankedRows, NamedScoreCard;
            private string lastSource;
            private string lastResult;
            public string PreprocessText(string text)
            {
                if (Caption != null) return IceLocale?ModLanguage.IceText(Caption):ModLanguage.Text(Caption);
                if (Previous != null) text = Previous.PreprocessText(text);
                if (IceLocale?HudDisplayMode.English:ModLanguage.English)
                {
                    if (string.IsNullOrEmpty(text) || Protected || !OnDark) return text;
                    return text.Replace("<color=blue>", "<color=#85D8FF>").Replace("<color=black>", "<color=#F1F8FF>");
                }
                if (CompositionClock && text!=null) return Regex.Replace(text,@"\bCO\b","编排");
                if(CustomMusicSlot && !string.IsNullOrEmpty(text))
                {
                    // Game slots show a generic name until a player supplies a track title.
                    string slot=text.Trim();
                    string translated;
                    if((slot=="Custom" || slot=="Custom 2" || slot=="Custom 3") && Words.TryGetValue(slot,out translated))return translated;
                    return text;
                }
                if(text!=null && text.StartsWith("Max ",StringComparison.Ordinal) &&
                   text.EndsWith(" cards can be equipped",StringComparison.OrdinalIgnoreCase))
                    return "最多可装备 "+text.Substring(4,text.Length-4-" cards can be equipped".Length)+" 张教练卡";
                if (MusicStrip && text!=null) return text.Replace("> MUSIC <","> 曲目 <").Replace("> Music <","> 曲目 <");
                if (string.IsNullOrEmpty(text) || Protected) return text;
                if (text == lastSource) return lastResult;
                lastSource = text;
                if (Stats)
                {
                    string summary=CompactStats(text);
                    if (summary!=null) { lastResult=summary;return summary; }
                }
                if (Schedule && text.StartsWith("TOURNAMENT",StringComparison.OrdinalIgnoreCase))
                {
                    string s=Markup.Replace(text,delegate(Match _) { return ""; }).Substring(10).Trim();
                    DateTime date;
                    Match m=TournamentDate.Match(s);
                    string[] months = { "", "一月","二月","三月","四月","五月","六月","七月","八月","九月","十月","十一月","十二月" };
                    if (m.Success) s=m.Groups["y"].Value+"年"+Array.IndexOf(months,m.Groups["m"].Value)+"月"+m.Groups["d"].Value.TrimStart('0')+"日 "+m.Groups["w"].Value;
                    else if (DateTime.TryParse(s,System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out date)) s=date.ToString("yyyy年M月d日");
                    lastResult="每周锦标赛"+(s.Length==0?"":"\n"+s);
                    return lastResult;
                }
                if (char.IsDigit(text[0]) && !HasLatin(text) && !Declaration) { lastResult=text; return text; }
                string output;
                if (ScoreTable && string.Equals(text.Trim(),"Components",StringComparison.OrdinalIgnoreCase)) output="节目内容分";
                else if (!Words.TryGetValue(Key(text), out output))
                {
                    output = text;
                    if (Dynamic && HasLatin(text))
                    {
                        if (NamedScoreCard)
                        {
                            int end=inputNameEnd(text);
                            string card=TranslateMarkup(text.Substring(end),true).Replace("技术动作","技术分");
                            output=text.Substring(0,end)+CardRank.Replace(card,"名次：第 $1 名");
                        }
                        else if (ScoreTable)
                        {
                            var lines=text.Split('\n');
                            for(int i=0;i<lines.Length;i++)
                                if(!(RankedRows && RankedName.IsMatch(lines[i]))) lines[i]=TranslateMarkup(lines[i],true);
                            output=string.Join("\n",lines);
                        }
                        else output=TranslateMarkup(text,false);
                    }
                }
                if (Declaration) output=EmptySlot.Replace(output,"$1　待选");
                if (OnDark) output = output.Replace("<color=blue>", "<color=#85D8FF>").Replace("<color=black>", "<color=#F1F8FF>");
                if (Keys)
                {
                    var lines=output.Replace("\r","").Split(new char[]{'\n'},StringSplitOptions.RemoveEmptyEntries);
                    var result=new StringBuilder();
                    for(int i=0;i<lines.Length;i++) { if(i>0) result.Append(i%2==0 ? "\n" : "　　"); result.Append(lines[i].Trim()); }
                    output=result.ToString().Replace("<color=green>","<color=#8AE4E3>");
                }
                lastResult = output;
                return output;
            }
        }
        private static int inputNameEnd(string value)
        {
            if(!value.StartsWith("<size=",StringComparison.OrdinalIgnoreCase)) return 0;
            int end=value.IndexOf("</size>",StringComparison.OrdinalIgnoreCase);
            return end<0 ? 0 : end+7;
        }
        private static string CompactStats(string text)
        {
            MatchCollection rows=StatNumbers.Matches(text);
            if(rows.Count!=11) return null;
            var v=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach(Match row in rows)
            {
                string field=row.Groups["field"].Value;
                if(field=="Lutzes") field="Lutzs";
                if(field=="Total Step/Chore") field="Total Step/Choreo";
                string quantity=row.Groups["value"].Value;
                string color=row.Groups["color"].Value;
                if(color.Length>0) quantity="<color="+(color=="green"?"#86E1C0":color)+">"+quantity+"</color>";
                v[field]=quantity;
            }
            string[] fields={"Total Jumps","Total Spins","Total Step/Choreo","Total Combos","Total Triple Combos","Axels","ToeLoops","Loops","Salchows","Flips","Lutzs"};
            foreach(string field in fields) if(!v.ContainsKey(field)) return null;
            return "跳跃 "+v[fields[0]]+"　旋转 "+v[fields[1]]+"　步法 "+v[fields[2]]+"\n联跳 "+v[fields[3]]+"　三连跳 "+v[fields[4]]+
                "\n<size=10>A"+v[fields[5]]+"　T"+v[fields[6]]+"　Lo"+v[fields[7]]+"　S"+v[fields[8]]+"　F"+v[fields[9]]+"　Lz"+v[fields[10]]+"</size>";
        }
        private static string TranslateMarkup(string text, bool scoreTable)
        {
            var formatted=new StringBuilder(); int start=0;
            foreach(Match tag in Markup.Matches(text))
            {
                formatted.Append(ReplaceFields(text.Substring(start,tag.Index-start),scoreTable));formatted.Append(tag.Value);start=tag.Index+tag.Length;
            }
            formatted.Append(ReplaceFields(text.Substring(start),scoreTable));return formatted.ToString();
        }
        private static string ReplaceFields(string value, bool scoreTable)
        {
            string result=phrases.Replace(value, delegate(Match m) { return Words[Key(m.Value)]; });
            return scoreTable ? Regex.Replace(result,@"(?i)\bComponents?\b","节目内容分") : result;
        }

        private static bool HasLatin(string s)
        {
            for (int i = 0; i < s.Length; i++)
                if ((s[i] >= 'A' && s[i] <= 'Z') || (s[i] >= 'a' && s[i] <= 'z')) return true;
            return false;
        }

        internal static void Refresh(bool force)
        {
            if (font == null) return;
            RefreshSurfaces(force);
        }

        private static void Prepare(TMP_Text label, Transform root)
        {
            TMP_InputField input = label.GetComponentInParent<TMP_InputField>();

            var state = new LabelState(label);
            Labels.Add(label, state);
            string section = root.name.Trim();
            string path = RelativePath(label.transform, root);
            if (Sections.Add(root)) DecorateSection(root, section);
            bool nav = section == "TopMenu" && !Contains(path, "russian") && !Contains(path, "english");
            bool hud = HudRoots.Contains(section);
            bool musicTitle = Contains(path, "music title") || section == "musicText" || Contains(path, "/songname") || Contains(path, "/trackname");
            string slotParent=section=="Music Menu" && label.transform.parent ? label.transform.parent.name.Trim() : "";
            bool customSlot=slotParent=="Custom" || slotParent=="Custom 2" || slotParent=="Custom 3";
            bool dynamic = hud || section == "CompetitonScreen" || section == "SpInfoObject" || section == "Actions" ||
                           section == "Pause" || section == "Timer" || section == "Menu" || section == "Challenge End" ||
                           section == "EndScreen" || section == "PodiumUi" || section == "Tutorial" || section == "Speed" ||
                           section == "Information" || section == "jumps Performed" || section == "Next Musical Jump in" ||
                           section == "Components Timer" || section == "COMPONENTS" || section == "Scores Please...";
            bool protect = musicTitle || (section == "name" && !label.text.Trim().Equals("Name", StringComparison.OrdinalIgnoreCase)) ||
                           Contains(path, "/username") || Contains(path, "/chatmessage") || Contains(path,"/ChatText") || Contains(path,"/filename") || Contains(path,"/file name") || Contains(path,"/folder name") || Contains(path,"/Custom ") && section=="Music Menu" || Contains(path,"/workshop/title");
            bool editing = input && input.textComponent == label;
            bool modal = section == "NewUpadte";
            Button button = label.GetComponentInParent<Button>(true);
            bool styled = button && ThemedControl(button);
            bool dark = SectionOnDark(section) || styled;
            label.font = font;
            label.textPreprocessor = new Translator { CustomMusicSlot=customSlot && !editing, IceLocale=IceSection(root), Previous = state.preprocessor, Dynamic = dynamic || !editing, Protected = editing || protect || (section=="SpInfoObject" && path=="/name" && label.text!="Name"), OnDark = dark || modal || section=="Information", ScoreTable=section=="CompetitonScreen" || section=="SpInfoObject" || section=="Scores Please...", Schedule=section=="Tournament", Caption=section=="CharacterUi" && label.transform.parent==root && label.name=="Text (TMP)" ? "" : section=="CharacterUi" && label.transform.parent && (label.transform.parent.name=="WomanPanel" || label.transform.parent.name=="ManPanel") ? "造型预设" : nav ? NavTitle(button) : null, Stats=section=="jumps Performed", Keys=section=="Information", MusicStrip=section=="musicText", Declaration=section=="Menu" && Contains(path,"declaration Text"), RankedRows=section=="CompetitonScreen" && path=="/scores", NamedScoreCard=section=="Scores Please..." && path=="/Results" };
            ApplyTypography(label, root, button, dark, editing);
            if (section=="jumps Performed" || section=="Information")
            {
                bool stats=section=="jumps Performed";
                FixedLabel(label, stats?new Vector2(0,1):Vector2.zero, stats?new Vector2(14,-209):new Vector2(14,32), new Vector2(stats?188:240,57), 12);
                label.margin=new Vector4(7,3,5,3);

            }
            else if (section=="selected Jump" && label.transform!=root)
            {
                int y=label.gameObject.name=="Current Jump"?-15:label.gameObject.name=="Step"?-33:-50;
                FixedLabel(label,new Vector2(0,1),new Vector2(0,y),new Vector2(188,17),13);
                label.fontStyle|=FontStyles.Bold;
            }
            else if (section=="ScoreUi") ScoreLabel(label);
            if (hud && section == "ScoreUi" && (label.gameObject.name == "GOE SCORE" || label.gameObject.name == "BV SCORE"))
                label.fontStyle |= FontStyles.Bold;
            if (hud || section=="Information" || section=="jumps Performed" || section=="Next Musical Jump in" || section=="COMPONENTS" || section=="Components Timer")
            {
                label.fontSharedMaterial=FallbackIceInk();
                if(section=="selected Jump" || section=="Speed")label.color=IceLettering.Cyan;
            }
            if (label.isActiveAndEnabled) label.ForceMeshUpdate(false, true);
        }

        private static bool Contains(string text, string part) { return text.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0; }
        private static void FixedLabel(TMP_Text label, Vector2 anchor, Vector2 pos, Vector2 size, float point)
        {
            var r=label.rectTransform;
            if (!Layouts.ContainsKey(r)) Layouts.Add(r,new LayoutState(r));
            r.anchorMin=r.anchorMax=r.pivot=anchor; r.sizeDelta=size; r.anchoredPosition=pos;
            label.enableAutoSizing=false; label.fontSize=point; label.margin=Vector4.zero;
            label.color=Paper; label.alignment=TextAlignmentOptions.MidlineLeft;
        }
        private static Material FallbackIceInk()
        {
            if(!fallbackIceInk)fallbackIceInk=IceLettering.Create(font);
            return fallbackIceInk;
        }
        private static void ClearScoreBackground(Transform node)
        {
            var image=node?node.GetComponent<Image>():null;
            if(!image)return;
            var c=image.color;c.a=0;RememberColor(image,c);
        }
        private static void ScoreLabel(TMP_Text label)
        {
            string n=label.name;
            int x=7,y=0,w=136,size=13;
            if(n=="score") { y=-3; }
            else if(n=="BV SCORE" || n=="GOE SCORE") { x=n=="BV SCORE"?46:114; y=-23; w=32;size=12; }
            else if(n=="Total Score") { x=68; y=-42; w=78; }
            else if(n=="Total Tech Score" || n=="TotalLeaderScore") { x=n=="Total Tech Score"?7:83; y=-72; w=67;size=15;}
            else return;
            FixedLabel(label,new Vector2(0,1),new Vector2(x,y),new Vector2(w,18),size);
        }
        private static void ScoreCaption(Transform parent,string title,int x,int y,int width)
        {
            var go=new GameObject("FSL "+title,typeof(RectTransform),typeof(CanvasRenderer),typeof(TextMeshProUGUI));
            var r=(RectTransform)go.transform;r.SetParent(parent,false);
            r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,y);r.sizeDelta=new Vector2(width,15);
            var t=go.GetComponent<TextMeshProUGUI>();t.font=font;if(parent.name=="ScoreUi")ModLanguage.BindIce(t);else ModLanguage.Bind(t);t.text=title;t.fontSize=10;t.color=new Color32(165,218,228,255);
            if(parent.name=="ScoreUi"){t.fontSharedMaterial=FallbackIceInk();t.color=IceLettering.Cyan;}
            t.alignment=TextAlignmentOptions.MidlineLeft;t.raycastTarget=false;
            ExtraLabels.Add(go);
        }
        private static string NavTitle(Button b)
        {
            if (!b) return null;
            switch (b.name.ToLowerInvariant())
            {
                case "character": return "选手";
                case "rink": return "冰场";
                case "spins": return "旋转";
                case "step/choreo": return "步法编舞";
                case "components": return "拾取编排";
                case "music": return "选曲";
                case "poses": return "姿势";
                case "coaches": return "教练";
                case "records": return "赛季记录";
                default: return null;
            }
        }
        private static void DecorateSection(Transform root, string name)
        {
            PageLayout(root,name);
            Color frost = Inset;
            Color pale = Deep;
            if (name == "Play menu")
            {
                Surface(root, frost);
                foreach (string part in new string[] { "begginers", "Local", "GrandPri", "GrandPri/Panel" })
                    Surface(root.Find(part), pale);
            }
            else if (name == "NewUpadte")
            {
                Surface(root, Ink);
                Surface(root.Find("Panel (1)"), Ink);
                var rule=root.Find("zayak") as RectTransform;
                if (rule)
                {
                    Layouts.Add(rule,new LayoutState(rule));
                    rule.anchorMin=rule.anchorMax=rule.pivot=new Vector2(.5f,.5f);
                    rule.sizeDelta=new Vector2(95,26); rule.anchoredPosition=new Vector2(185,-151);
                    var button=rule.GetComponent<Button>();
                    if (button) DressControl(button);
                    AddCaption(rule,"重复跳规则",true);
                }
            }
            else if (name == "Music Menu")
            {
                Surface(root,pale);

            }
            else if (name=="ScoreUi")
            {
                ClearScoreBackground(root);ClearScoreBackground(root.Find("image"));ClearScoreBackground(root.Find("Panel"));
                ScoreCaption(root,"基础分",7,-24,38); ScoreCaption(root,"执行分",82,-24,39);
                ScoreCaption(root,"动作合计",7,-43,57);
                ScoreCaption(root,"当前得分",7,-60,69); ScoreCaption(root,"领先得分",83,-60,64);
            }
            else if (name == "CharacterUi")
            {
                Surface(root,pale);

                WardrobeLayout(root);
                string[] tabs = { "Skin","Hair","Shirt","Pants","Skates","Trail","Texture","Capes" };
                string[] titles = { "肤色","发型","上衣","下装","冰鞋","滑行轨迹","纹理","道具" };
                for (int i=0;i<tabs.Length;i++)
                {
                    Transform t=root.Find(tabs[i]);
                    if (t && !t.Find("FSL category caption")) AddCaption(t,titles[i],false);
                }
                foreach (string p in new string[] { "Randomise Settings", "SaveOutfit" })
                    Surface(root.Find(p), pale);
            }
        }

        private static void Surface(Transform host, Color color)
        {
            if (!host) return;
            var im=host.GetComponent<Image>();
            if (!im || Panels.ContainsKey(im)) return;
            Panels.Add(im,new PanelState(im));
            color.a = im.color.a;
            im.overrideSprite=plate;
            im.type=Image.Type.Sliced;
            im.color=color;
        }

        private static void AddCaption(Transform host, string title, bool full)
        {
            var go = new GameObject("FSL category caption", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var rt=(RectTransform)go.transform;
            rt.SetParent(host,false);
            rt.anchorMin=Vector2.zero; rt.anchorMax=new Vector2(1,full?1:0); rt.pivot=new Vector2(.5f,0);
            rt.sizeDelta=new Vector2(0,full?0:14); rt.anchoredPosition=Vector2.zero;
            var bg=go.GetComponent<Image>(); bg.sprite=plate; bg.type=Image.Type.Sliced; bg.color=full?new Color32(36,99,116,255):Ink; bg.raycastTarget=false;
            NewSurfaces.Add(bg);
            var child=new GameObject("FSL caption",typeof(RectTransform),typeof(CanvasRenderer),typeof(TextMeshProUGUI));
            var cr=(RectTransform)child.transform;
            cr.SetParent(rt,false); cr.anchorMin=Vector2.zero; cr.anchorMax=Vector2.one; cr.offsetMin=Vector2.zero; cr.offsetMax=Vector2.zero;
            var caption=child.GetComponent<TextMeshProUGUI>();
            caption.font=font; ModLanguage.Bind(caption);caption.text=title; caption.fontSize=full?15:10; caption.color=Paper;
            caption.alignment=TextAlignmentOptions.Center; caption.raycastTarget=false;
        }
        private static string RelativePath(Transform t, Transform root)
        {
            string result = "";
            while (t && t != root) { result = "/" + t.name + result; t = t.parent; }
            return result;
        }

        private static Sprite MakePlate()
        {
            const int n = 24;
            plateTexture = new Texture2D(n,n,TextureFormat.RGBA32,false);
            plateTexture.wrapMode = TextureWrapMode.Clamp;
            plateTexture.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[n*n];
            for (int y=0;y<n;y++) for (int x=0;x<n;x++)
            {
                float dx = Mathf.Max(Mathf.Abs(x + .5f - n/2) - 6,0);
                float dy = Mathf.Max(Mathf.Abs(y + .5f - n/2) - 6,0);
                float a = Mathf.Clamp01(6.5f - Mathf.Sqrt(dx*dx+dy*dy));
                pixels[y*n+x] = new Color(1,1,1,a);
            }
            plateTexture.SetPixels32(pixels);
            plateTexture.Apply(false,true);
            var s = Sprite.Create(plateTexture, new Rect(0,0,n,n), new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect,new Vector4(8,8,8,8));
            UObject.DontDestroyOnLoad(plateTexture);
            UObject.DontDestroyOnLoad(s);
            return s;
        }

        private sealed class LabelState
        {
            internal ITextPreprocessor preprocessor;
            private TMP_FontAsset originalFont;
            private Material originalMaterial;
            private Color color;
            private Vector4 margin;
            private FontStyles style;
            private TextAlignmentOptions alignment;
            private bool auto;
            private float lo, hi;
            private float point;
            private Vector2 anchorMin, anchorMax, offsetMin, offsetMax;
            internal LabelState(TMP_Text t)
            {
                preprocessor=t.textPreprocessor; originalFont=t.font;originalMaterial=t.fontSharedMaterial; color=t.color; style=t.fontStyle; alignment=t.alignment; margin=t.margin;
                auto=t.enableAutoSizing; lo=t.fontSizeMin; hi=t.fontSizeMax; point=t.fontSize;
                var r=t.rectTransform; anchorMin=r.anchorMin; anchorMax=r.anchorMax; offsetMin=r.offsetMin; offsetMax=r.offsetMax;
            }
            internal void Restore(TMP_Text t)
            {
                if (!t) return;
                t.textPreprocessor=preprocessor; t.font=originalFont;if(originalMaterial)t.fontSharedMaterial=originalMaterial; t.color=color; t.fontStyle=style; t.alignment=alignment; t.margin=margin;
                t.fontSize=point; t.enableAutoSizing=auto; t.fontSizeMin=lo; t.fontSizeMax=hi;
                var r=t.rectTransform; r.anchorMin=anchorMin; r.anchorMax=anchorMax; r.offsetMin=offsetMin; r.offsetMax=offsetMax;
                if (t.isActiveAndEnabled) t.ForceMeshUpdate(false,true);
            }
        }
        private sealed class PanelState
        {
            private Sprite sprite;
            private Image.Type type;
            private Color color;
            internal PanelState(Image image)
            {
                sprite=image.overrideSprite == image.sprite ? null : image.overrideSprite;
                type=image.type; color=image.color;
            }
            internal void Restore(Image image) { if (image) { image.overrideSprite=sprite; image.type=type; image.color=color; } }
        }
        private sealed class LayoutState
        {
            private Vector2 min,max,pivot,size,pos; private Vector3 scale;
            internal LayoutState(RectTransform r) { min=r.anchorMin;max=r.anchorMax;pivot=r.pivot;size=r.sizeDelta;pos=r.anchoredPosition;scale=r.localScale; }
            internal void Restore(RectTransform r) { if (r) { r.anchorMin=min;r.anchorMax=max;r.pivot=pivot;r.sizeDelta=size;r.anchoredPosition=pos;r.localScale=scale; } }
        }

        internal static void Restore()
        {
            foreach (var image in NewSurfaces) if (image) UObject.Destroy(image.gameObject);
            NewSurfaces.Clear();
            foreach(var t in ExtraLabels) if(t) UObject.Destroy(t);
            ExtraLabels.Clear();
            RestoreSurfaces();
            foreach (var pair in Panels) pair.Value.Restore(pair.Key);
            Panels.Clear();
            Sections.Clear();
            foreach (var pair in Labels) pair.Value.Restore(pair.Key);
            Labels.Clear();
            foreach (var layout in Layouts) layout.Value.Restore(layout.Key);
            Layouts.Clear();
            nativeIce=stockChinese=false;
            if(fallbackIceInk){UObject.Destroy(fallbackIceInk);fallbackIceInk=null;}
            sceneHandle=-1;
        }
    }
}
