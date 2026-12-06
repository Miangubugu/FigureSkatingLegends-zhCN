using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FslVisual
{
    internal static partial class SkatingInterface
    {
        // Original layout keeps the game's rects, text sizes, buttons, icons and backgrounds.
        static void TranslateOriginalIce(Graphic graphic,Transform section)
        {
            if(section.name=="ScoreUi" && Sections.Add(section))OriginalScoreCaptions(section);
            var label=graphic as TMP_Text;
            if(label && !Labels.ContainsKey(label))
            {
                var input=label.GetComponentInParent<TMP_InputField>(true);
                if(input && input.textComponent==label)return;
                var original=new LabelState(label);
                Labels.Add(label,original);
                string name=section.name.Trim();
                bool nameField=name=="SpInfoObject" && label.name=="name";
                label.textPreprocessor=new Translator {
                    Previous=original.preprocessor,IceLocale=true,Dynamic=true,Protected=nameField,
                    MusicStrip=name=="musicText", CompositionClock=name=="Components Timer",OnDark=false
                };
                // Font sizes and the author's alignment stay intact. CJK glyphs need a compatible atlas.
                if(!nameField)label.font=font;
                if(name=="Information" || name=="jumps Performed")
                {
                    // In the original layout these multiline blocks meet at fixed anchors. At the
                    // Latin point size the Chinese font's lines cross that boundary on a 720p rink.
                    label.fontSize*=.84f;
                    if(label.enableAutoSizing){label.fontSizeMin*=.84f;label.fontSizeMax*=.84f;}
                    label.fontSharedMaterial=FallbackIceInk();
                }
                if(label.isActiveAndEnabled)label.ForceMeshUpdate(false,true);
                return;
            }
            var oldText=graphic as Text;
            if(oldText && !Legacy.ContainsKey(oldText))
            {
                var state=new LegacyState(oldText,section.name,true);
                Legacy.Add(oldText,state);ActiveLegacy.Add(oldText);state.Update(oldText);
            }
        }

        static void OriginalScoreCaptions(Transform root)
        {
            var board=root.GetComponent<Image>();
            if(!board || !board.sprite || board.sprite.name!="panelScore")return;
            var go=new GameObject("FSL Original score legends",typeof(RectTransform));
            var layer=(RectTransform)go.transform;
            layer.SetParent(root,false);layer.SetAsFirstSibling();
            layer.anchorMin=Vector2.zero;layer.anchorMax=Vector2.one;
            layer.offsetMin=layer.offsetMax=Vector2.zero;
            ExtraLabels.Add(go);
            // These four captions are printed into panelScore. Match its flat cell color and
            // keep the original tint, framing, numeric fields and decorative overlay.
            var cell=new Color32(232,234,237,255)*(Color)board.color;
            OriginalScoreCell(layer,"Base value","基础",23,121,155,190,cell);
            OriginalScoreCell(layer,"GOE","执行",375,121,511,190,cell);
            OriginalScoreCell(layer,"Current","当前",30,339,338,414,cell);
            OriginalScoreCell(layer,"Leader","领先",378,339,682,414,cell);
        }

        // Native sprite source is 730 x 608; its visible 710 x 570 artwork starts 8 px from the left
        // and 24 px above the bottom. Anchor cells to that artwork at any game resolution.
        static void OriginalScoreCell(RectTransform layer,string id,string title,float x0,float y0,float x1,float y1,Color color)
        {
            var panel=(RectTransform)new GameObject(id,typeof(RectTransform)).transform;
            panel.SetParent(layer,false);
            panel.anchorMin=new Vector2((8+x0)/730f,(594-y1)/608f);
            panel.anchorMax=new Vector2((8+x1)/730f,(594-y0)/608f);
            panel.offsetMin=panel.offsetMax=Vector2.zero;
            var paint=panel.gameObject.AddComponent<Image>();paint.color=color;paint.raycastTarget=false;
            var rect=(RectTransform)new GameObject("Caption",typeof(RectTransform)).transform;
            rect.SetParent(panel,false);rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;
            rect.offsetMin=rect.offsetMax=Vector2.zero;
            var label=rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font=font;label.text=title;label.fontSize=18;label.enableAutoSizing=true;
            label.fontSizeMin=5;label.fontSizeMax=18;label.textWrappingMode=TextWrappingModes.NoWrap;
            label.alignment=TextAlignmentOptions.Center;label.raycastTarget=false;label.color=Color.black;
        }
    }
}
