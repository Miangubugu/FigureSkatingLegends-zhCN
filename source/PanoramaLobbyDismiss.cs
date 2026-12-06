using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace FslVisual
{
    public sealed partial class PanoramaLobby
    {
        // This stripped Unity build retains the serialized event fields, but strips the
        // public persistent-call inspection API. Back never dispatches a button click.
        static object EventField(object value,string name)
        {
            if(value==null)return null;
            for(Type t=value.GetType();t!=null;t=t.BaseType)
            {
                var field=t.GetField(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly);
                if(field!=null)return field.GetValue(value);
            }
            return null;
        }
        static object SoleCall(Button button)
        {
            if(!button)return null;
            var calls=EventField(EventField(button.onClick,"m_PersistentCalls"),"m_Calls") as IList;
            if(calls==null || calls.Count!=1)return null;
            object call=calls[0],state=EventField(call,"m_CallState");
            return state!=null && Convert.ToInt32(state)!=0?call:null;
        }
        static GameObject ProvenHide(Button button)
        {
            object call=SoleCall(button);
            if(call==null || (string)EventField(call,"m_MethodName")!="SetActive")return null;
            var target=EventField(call,"m_Target") as GameObject;
            object mode=EventField(call,"m_Mode");
            object argument=EventField(EventField(call,"m_Arguments"),"m_BoolArgument");
            if(!target || mode==null || Convert.ToInt32(mode)!=6 || !(argument is bool) || (bool)argument)return null;
            return button.transform.IsChildOf(target.transform)?target:null;
        }
        static bool AuditedMethod(Button b,string owner,string method)
        {
            object call=SoleCall(b);
            if(call==null || (string)EventField(call,"m_MethodName")!=method)return false;
            var target=EventField(call,"m_Target") as Component;
            if(!target || target.GetType().FullName!=owner || target.GetType().Assembly.GetName().Name!="Assembly-CSharp")return false;
            var callback=target.GetType().GetMethod(method,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,
                                                     null,Type.EmptyTypes,null);
            if(callback==null || callback.ReturnType!=typeof(void))return false;
            // Invoke just the inspected cancel handler. Runtime listeners may have unrelated effects.
            callback.Invoke(target,null);
            return true;
        }
        bool CloseVerifiedDialog(Transform panel,string path)
        {
            var cancel=panel.Find(path);
            if(!cancel || !cancel.gameObject.activeInHierarchy)return false;
            var target=ProvenHide(cancel.GetComponent<Button>());
            if(!target || target.transform!=cancel.parent || !target.transform.IsChildOf(panel))return false;
            Debug.Log("[FSL Panorama] Dismiss "+PathTo(cancel));
            target.SetActive(false);return true;
        }
        bool CallCancel(Transform panel,string path,string owner,string method)
        {
            var t=panel.Find(path);return t && t.gameObject.activeInHierarchy && AuditedMethod(t.GetComponent<Button>(),owner,method);
        }
        static bool IsIndependentOverlay(Transform current,Transform panel)
        {
            if(current==panel || !current.IsChildOf(panel))return false;
            var canvas=current.GetComponent<Canvas>();
            return canvas && canvas.overrideSorting;
        }
        bool CancelNativeLayer(Transform panel)
        {
            foreach(var dropdown in panel.GetComponentsInChildren<TMP_Dropdown>(false))
                if(dropdown.IsExpanded){dropdown.Hide();return true;}
            if(panel.name=="CharacterUi")
            {
                if(CloseVerifiedDialog(panel,"SaveOutfit/X"))return true;
                if(CallCancel(panel,"Randomise Settings/Button","changeSkin","OpenRandomiser"))return true;
                var picker=panel.Find("Load Files");
                if(picker && picker.gameObject.activeInHierarchy){picker.gameObject.SetActive(false);return true;}
            }
            if(panel.name=="CoachesUI" && CloseVerifiedDialog(panel,"SaveCoaching/X"))return true;

            // Compare the actual event target with the owner of the modal. Never close an
            // ordinary row, move, slot or category, even if its control looks like a close icon.
            var buttons=panel.GetComponentsInChildren<Button>(false);
            GameObject closeRoot=null;
            for(int i=buttons.Length-1;i>=0;i--)
            {
                var target=ProvenHide(buttons[i]);if(!target)continue;
                if(target.transform==panel){closeRoot=target;continue;}
                bool purchaseMessage=panel.parent && panel.parent.name=="IAP" && panel.name=="Shop" &&
                                     target.transform.parent==panel && target.name.StartsWith("Bought ",StringComparison.Ordinal);
                if(!purchaseMessage && !IsIndependentOverlay(target.transform,panel))continue;
                target.SetActive(false);return true;
            }
            if(closeRoot){closeRoot.SetActive(false);return true;}

            // This is the complete set of additional cancel handlers for this native build.
            // Each is checked against its serialized receiver and method before invocation.
            switch(PathTo(panel))
            {
                case "DeleteMedals":if(CallCancel(panel,"close","LobbyManager","ClosePlayerSettingsMenu"))return true;break;
                case "DeleteMedalConfirm":if(CallCancel(panel,"no","LobbyManager","CancelDeleteTournamentRecords"))return true;break;
                case "How To Play? UI":case "Cloud":case "Rate ME":if(CallCancel(panel,"X","RateMe","closeAll"))return true;break;
                case "XP RECOVEREDUI":if(CallCancel(panel,"Close","Leaders","closeRecoverXP"))return true;break;
                case "ResetXpUi":if(CallCancel(panel,"X","shop","closeResetXp"))return true;break;
                case "MusicImporter/UploadShortMusicUi":case "MusicImporter/UploadFreeMusicUi":
                    if(CallCancel(panel,"X","soundManager","closeUploader"))return true;break;
                case "IAP/FullVersionUi":case "IAP/TripleXP":case "IAP/TripleXP Steam":
                    if(CallCancel(panel,"Panel/X","shop","closeFullVersion"))return true;break;
            }
            if(IsPrimaryLayer(panel.name) && AuditedMethod(Target("single"),"shop","closeAllMenus"))return true;
            // For an unknown modal the presentation root can be dismissed without running
            // arbitrary game actions, including dynamically attached onClick listeners.
            panel.gameObject.SetActive(false);return true;
        }
    }
}
