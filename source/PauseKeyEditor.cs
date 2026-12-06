using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FslVisual
{
    internal sealed class PauseKeyEditor
    {
        internal sealed class Row
        {
            internal readonly string Name;
            readonly string zh,en;
            readonly Func<customControls,KeyCode> read;
            readonly PauseKeyEditor owner;
            internal readonly Button Change;

            internal Row(Transform editor,PauseKeyEditor owner,string name,string zh,string en,Func<customControls,KeyCode> read)
            {
                this.owner=owner;Name=name;this.zh=zh;this.en=en;this.read=read;
                var node=editor.Find(name+"/Change");
                Change=node?node.GetComponent<Button>():null;
            }

            internal string Caption(bool english){return english?en:zh;}
            internal bool Available { get { return owner.Controls && Usable(Change); } }
            internal string Current(bool english)
            {
                var controls=owner.Controls;
                if(!controls)return "—";
                var key=read(controls);
                if(!english)switch(key)
                {
                    case KeyCode.Space:return "空格";
                    case KeyCode.RightControl:return "右 Ctrl";
                    case KeyCode.LeftControl:return "左 Ctrl";
                    case KeyCode.RightShift:return "右 Shift";
                    case KeyCode.LeftShift:return "左 Shift";
                    case KeyCode.RightAlt:return "右 Alt";
                    case KeyCode.LeftAlt:return "左 Alt";
                    case KeyCode.KeypadEnter:return "小键盘 Enter";
                    case KeyCode.UpArrow:return "上方向键";
                    case KeyCode.DownArrow:return "下方向键";
                    case KeyCode.LeftArrow:return "左方向键";
                    case KeyCode.RightArrow:return "右方向键";
                }
                return controls.GetKeyDisplayName(key);
            }
        }

        internal readonly Row[] Rows;
        readonly Button reset;
        readonly TMP_Text warning;
        Row editing;
        bool resetDone;

        internal PauseKeyEditor(GameObject nativeEditor)
        {
            Rows=new Row[0];
            if(!nativeEditor)return;
            Transform editor=nativeEditor.transform;
            var note=editor.Find("warning");
            warning=note?note.GetComponent<TMP_Text>():null;
            var resetNode=editor.Find("Reset");
            reset=resetNode?resetNode.GetComponent<Button>():null;
            Rows=new[]{
                new Row(editor,this,"rotation","转体","Rotate",k=>k.rotateKey),
                new Row(editor,this,"jump","起跳","Jump",k=>k.jumpKey),
                new Row(editor,this,"SprintKey","冲刺","Sprint",k=>k.sprintKey),
                new Row(editor,this,"Spin","旋转","Spin",k=>k.spinKey),
                new Row(editor,this,"Step","步法 / 编舞","Step / choreography",k=>k.danceKey),
                new Row(editor,this,"tab","切换跳跃","Change jump",k=>k.tabKey),
                new Row(editor,this,"HandsUp","举手","Raise arms",k=>k.handsKey)
            };
        }

        customControls Controls { get { var k=customControls.Instance;return warning && k && k.warningText==warning?k:null; } }
        static bool Usable(Button b){return b && b.isActiveAndEnabled && b.interactable;}
        string Notice { get { return warning?warning.text??"":""; } }
        static bool Has(string value,string find){return value.IndexOf(find,StringComparison.OrdinalIgnoreCase)>=0;}
        internal bool Waiting { get { string n=Notice;return Has(n,"Press a key to rebind") || Has(n,"请按下新按键"); } }
        internal bool CanReset { get { return Controls && Usable(reset) && !Waiting; } }

        internal bool Begin(Row row)
        {
            if(row==null || !row.Available || Waiting || Array.IndexOf(Rows,row)<0)return false;
            editing=row;resetDone=false;row.Change.onClick.Invoke();return true;
        }

        internal string Hint(bool english)
        {
            string n=Notice;
            if(Waiting)return editing==null?(english?"Press a new key.":"请按下新按键。"):
                (english?"Press a new key for "+editing.Caption(true)+".":"请为“"+editing.Caption(false)+"”按下新按键。");
            if(resetDone)return english?"Default bindings restored.":"已恢复默认键位。";
            if(Has(n,"already in use") || Has(n,"已占用"))return english?"That key is in use. Select an action and try another key.":"这个键已被占用。请重新选择动作，再按其他键。";
            if(Has(n,"key changed") || Has(n,"键已更改"))return english?"Key binding updated.":"键位已更新。";
            return english?"Select an action to change its key.":"选择要改键的动作。";
        }

        internal bool Reset()
        {
            if(!CanReset)return false;
            var controls=Controls;
            // Native defaultInputs sets these fields then deletes ALL Unity preferences.
            // Restore its seven defaults and remove only the keys the game's Awake loads.
            controls.rotateKey=KeyCode.Q;controls.jumpKey=KeyCode.Return;controls.sprintKey=KeyCode.Space;
            controls.spinKey=KeyCode.RightControl;controls.danceKey=KeyCode.E;
            controls.tabKey=KeyCode.Tab;controls.handsKey=KeyCode.RightShift;
            foreach(string key in new[]{"RotateKey","JumpKey","SprintKey","SpinKey","DanceKey","TabKey","HandsKey"})
                PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
            editing=null;resetDone=true;return true;
        }
    }
}
