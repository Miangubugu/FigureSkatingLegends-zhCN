using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace FslVisual
{
    // Relay to the callbacks serialized on the game's own buttons. In particular, Menu opens
    // the original confirmation and key changes go to the original rebinding controller.
    internal sealed class PauseGameOptions
    {
        readonly ManagerScript manager;
        readonly Dictionary<string,Button> buttons=new Dictionary<string,Button>(StringComparer.Ordinal);
        readonly RectTransform pause,settings;
        const string SettingsPath="SettingsUi/";
        // Quality is a Unity-wide runtime setting. Keep the confirmed selection across race scenes.
        static string selectedQuality;

        internal PauseGameOptions(ManagerScript manager)
        {
            this.manager=manager;
            if(!manager || !manager.pause)return;
            pause=manager.pause.transform as RectTransform;
            settings=manager.settingsUi?manager.settingsUi.transform as RectTransform:null;
            Bind("resume","Resume");Bind("settings","Settings");
            Bind("left","Left");Bind("right","Right");Bind("restart","Restart");Bind("menu","Menu");
            Bind("confirm","Are You Sure?/Yes");Bind("cancel","Are You Sure?/No");
            Bind("keys",SettingsPath+"Custom Controls");
            Bind("low",SettingsPath+"Graphics/Low");Bind("medium",SettingsPath+"Graphics/Medium");Bind("high",SettingsPath+"Graphics/High");
            Bind("fog",SettingsPath+"fog");Bind("particles",SettingsPath+"particles");Bind("toys",SettingsPath+"toys");
            Bind("posters",SettingsPath+"posters");Bind("audience",SettingsPath+"Audience");Bind("arrow",SettingsPath+"Pointing Arrow");
            Bind("chart",SettingsPath+"RotationChart");Bind("instructions",SettingsPath+"Instructions");
            Bind("energy",SettingsPath+"EnergyTrainingUi/Realistic");Bind("restore-energy",SettingsPath+"EnergyTrainingUi/Restore Energy");
            Bind("clear-components","components");
        }

        void Bind(string id,string path)
        {
            var node=pause.Find(path);
            if(!node)return;
            var button=node.GetComponent<Button>();
            if(button)buttons.Add(id,button);
        }

        internal RectTransform Node(string id)
        {
            Button b;
            return id!=null && buttons.TryGetValue(id,out b) && b?b.transform as RectTransform:null;
        }

        internal bool SettingsOpen { get { return settings && settings.gameObject.activeInHierarchy; } }

        internal RectTransform NativePage
        {
            get
            {
                if(!manager)return null;
                if(manager.areYouSure && manager.areYouSure.activeInHierarchy)return manager.areYouSure.transform as RectTransform;
                if(manager.customControlsUI && manager.customControlsUI.activeInHierarchy)return manager.customControlsUI.transform as RectTransform;
                return null;
            }
        }

        internal bool Available(string id)
        {
            Button b;
            if(!pause || !pause.gameObject.activeInHierarchy || id==null || !buttons.TryGetValue(id,out b) ||
                !b || !b.enabled || !b.interactable)return false;
            // The newly drawn pause page can be opened before the author's SettingsUi.
            // Ignore only that parent and preserve original mode-specific restrictions.
            for(Transform node=b.transform;node && node!=pause;node=node.parent)
                if(node!=settings && !node.gameObject.activeSelf)return false;
            string tier=QualityName(id);
            if(tier!=null && Array.IndexOf(QualitySettings.names,tier)<0)return false;
            return true;
        }

        internal bool Perform(string id)
        {
            if(!Available(id))return false;
            var b=buttons[id];
            if(settings && b.transform.IsChildOf(settings) && !SettingsOpen)
            {
                if(!Available("settings"))return false;
                buttons["settings"].onClick.Invoke();
                if(!SettingsOpen || !Available(id))return false;
            }
            b.onClick.Invoke();
            string tier=QualityName(id);
            if(tier!=null)selectedQuality=tier;
            return true;
        }

        // Read the actual preset names the three native callbacks pass to SetQualityLevel.
        static string QualityName(string id)
        {
            switch(id){case "low":return "Low";case "medium":return "High";case "high":return "Ultra";default:return null;}
        }

        internal bool CloseNativePage()
        {
            if(!manager)return false;
            if(manager.areYouSure && manager.areYouSure.activeInHierarchy)return Perform("cancel");
            if(manager.customControlsUI && manager.customControlsUI.activeInHierarchy)return Perform("keys");
            return false;
        }

        internal bool Selected(string id)
        {
            if(!manager)return false;
            switch(id)
            {
                case "left":return manager.skater && manager.skater.rightRotation;
                case "right":return manager.skater && !manager.skater.rightRotation;
                case "low":case "medium":case "high":
                    // This player's trimmed Unity library exposes the setter but no live getter.
                    // Until a callback has set a tier, use the player's persisted Unity setting if present.
                    if(selectedQuality!=null)return selectedQuality==QualityName(id);
                    int index=PlayerPrefs.GetInt("UnityGraphicsQuality",-1);
                    var levels=QualitySettings.names;
                    return index>=0 && index<levels.Length && levels[index]==QualityName(id);
                case "fog":return manager.lighting && manager.lighting.enableFog;
                case "particles":return manager.lighting && manager.lighting.enableParticles;
                case "toys":return manager.Toys;
                case "posters":return manager.Posters;
                case "audience":return manager.Audience;
                case "arrow":return manager.Arrow;
                case "chart":return manager.statsScript && manager.statsScript.chartOn;
                case "instructions":return manager.instruction;
                case "energy":return manager.energyTraining;
                case "settings":return SettingsOpen;
                case "keys":return manager.customControlsUI && manager.customControlsUI.activeInHierarchy;
                default:return false;
            }
        }
    }
}
