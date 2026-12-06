using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;

namespace FslVisual
{
    internal static class ModLanguage
    {
        const string Preference = "FslVisual.Interface.Language";
        static readonly Dictionary<string,string> Captions = new Dictionary<string,string>(StringComparer.Ordinal);
        static readonly OverlayText Overlay = new OverlayText(false), IceOverlay = new OverlayText(true);
        static Regex fragments;
        internal static bool English { get; private set; }
        internal static bool SupportsChinese = true;
        internal static void UseLatinFont()
        {
            SupportsChinese = false;
            if (English) return;
            English = true;
            if (Changed != null) Changed();
        }
        internal static event Action Changed;

        internal static void Initialize(string root)
        {
            English = PlayerPrefs.GetString(Preference, "zh-CN") == "en";
            using (var reader = new StreamReader(File.OpenRead(Path.Combine(root, "en-UI.tsv")), true))
            for (string line; (line = reader.ReadLine()) != null;)
            {
                int tab = line.IndexOf('\t');
                if (tab < 1 || line.StartsWith("#", StringComparison.Ordinal)) continue;
                string value = line.Substring(tab+1);
                Captions[line.Substring(0, tab).Replace("\\n","\n")] =
                    value == @"\0" ? "" : value.Replace(@"\n","\n").Replace(@"\s"," ");
            }
            var keys = new List<string>(Captions.Keys);
            keys.Sort((a,b) => b.Length.CompareTo(a.Length));
            var escaped = new string[keys.Count];
            for (int i = 0; i < keys.Count; i++) escaped[i] = Regex.Escape(keys[i]);
            fragments = new Regex(string.Join("|", escaped), RegexOptions.CultureInvariant);
        }

        internal static void SetEnglish(bool value)
        {
            if (English == value || (!value && !SupportsChinese)) return;
            // The mod translates the game's English locale. Both display choices use it.
            var changer = UnityEngine.Object.FindFirstObjectByType<LanguageChanger>();
            if (changer && PlayerPrefs.GetString("selected_language","en")!="en") changer.SetLanguage("en");
            English = value;
            PlayerPrefs.SetString(Preference, value ? "en" : "zh-CN");
            PlayerPrefs.Save();
            if (Changed != null) Changed();
            // Some native labels and most of the lobby are static between scene loads.
            foreach (var t in UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t.textPreprocessor == null) continue;
                t.havePropertiesChanged = true;
                t.SetVerticesDirty();
                if (t.isActiveAndEnabled) t.ForceMeshUpdate(false, true);
            }
            Debug.Log("[FSL UI] Interface language: " + (value ? "en" : "zh-CN"));
        }

        internal static string Pick(string zh, string en) { return English ? en : zh; }
        internal static string IcePick(string zh,string en) { return HudDisplayMode.English ? en : zh; }
        internal static string IceText(string authored) { return Translate(authored,HudDisplayMode.English); }
        internal static string Text(string authored) { return Translate(authored,English); }
        internal static void RefreshIce()
        {
            foreach(var t in UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            {
                if(t.textPreprocessor!=IceOverlay && !SkatingInterface.InIceSection(t))continue;
                t.havePropertiesChanged=true;t.SetVerticesDirty();
                if(t.isActiveAndEnabled)t.ForceMeshUpdate(false,true);
            }
        }
        static string Translate(string authored,bool english)
        {
            if (!english || string.IsNullOrEmpty(authored) || fragments==null) return authored;
            string result;
            if (Captions.TryGetValue(authored, out result)) return result;
            foreach (char c in authored)
                if (c >= 0x3400 && c <= 0x9fff)
                    return fragments.Replace(authored, match => Captions[match.Value]);
            return authored;
        }

        // Apply only to mod-authored captions. Names, file paths and song titles retain their source.
        internal static void Bind(TMP_Text label) { label.textPreprocessor = Overlay; }
        internal static void BindIce(TMP_Text label) { label.textPreprocessor = IceOverlay; }
        sealed class OverlayText : ITextPreprocessor
        {
            readonly bool ice;
            internal OverlayText(bool ice){this.ice=ice;}
            public string PreprocessText(string text) { return ice?IceText(text):Text(text); }
        }
    }
}
