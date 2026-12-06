using UnityEngine;
using UnityEngine.UI;

namespace FslVisual
{
    internal sealed class PauseAudio
    {
        readonly ManagerScript manager;
        readonly Button master, effects, louder, quieter;

        internal PauseAudio(ManagerScript manager)
        {
            this.manager = manager;
            if (!manager || !manager.pause) return;
            var settings = manager.pause.transform.Find("SettingsUi");
            master = manager.Mute ? manager.Mute : ButtonAt(settings, "Mute");
            effects = manager.MuteSounds ? manager.MuteSounds : ButtonAt(settings, "SoundEffects");
            louder = ButtonAt(settings, "MusicBar/Increase");
            quieter = ButtonAt(settings, "MusicBar/Decrease");
        }

        static Button ButtonAt(Transform root, string path)
        {
            var item = root ? root.Find(path) : null;
            return item ? item.GetComponent<Button>() : null;
        }

        // The restyled controls may hide their native counterparts. Respect the button's own enabled state.
        bool Available(Button button) { return manager && button && button.enabled && button.interactable; }
        internal bool MasterAvailable { get { return Available(master); } }
        internal bool EffectsAvailable { get { return Available(effects); } }
        internal bool MasterMuted { get { return manager && manager.isMuted; } }
        internal bool EffectsEnabled { get { return manager && manager.SoundEff; } }
        internal int MusicPercent { get { return manager ? Mathf.RoundToInt(Mathf.Clamp01(manager.musicVolume) * 100f) : 0; } }
        internal bool CanIncreaseMusic { get { return Available(louder) && manager.musicVolume < 1f; } }
        internal bool CanDecreaseMusic { get { return Available(quieter) && manager.musicVolume > 0f; } }
        static string Unavailable { get { return ModLanguage.Pick("不可用", "Unavailable"); } }
        internal string MasterStatus { get { return !MasterAvailable ? Unavailable : MasterMuted ? ModLanguage.Pick("已静音", "Muted") : ModLanguage.Pick("已开启", "On"); } }
        internal string MasterAction { get { return !MasterAvailable ? Unavailable : MasterMuted ? ModLanguage.Pick("恢复声音", "Unmute") : ModLanguage.Pick("静音", "Mute"); } }
        internal string EffectsStatus { get { return !EffectsAvailable ? Unavailable : EffectsEnabled ? ModLanguage.Pick("已开启", "On") : ModLanguage.Pick("已关闭", "Off"); } }
        internal string EffectsAction { get { return !EffectsAvailable ? Unavailable : EffectsEnabled ? ModLanguage.Pick("关闭音效", "Turn effects off") : ModLanguage.Pick("开启音效", "Turn effects on"); } }

        internal bool SetMasterMuted(bool value)
        {
            if (!MasterAvailable) return false;
            if (MasterMuted != value) master.onClick.Invoke();
            return MasterMuted == value;
        }

        internal bool SetEffectsEnabled(bool value)
        {
            if (!EffectsAvailable) return false;
            if (EffectsEnabled != value) effects.onClick.Invoke();
            return EffectsEnabled == value;
        }

        internal bool ChangeMusic(bool increase)
        {
            if (!(increase ? CanIncreaseMusic : CanDecreaseMusic)) return false;
            float previous = manager.musicVolume;
            (increase ? louder : quieter).onClick.Invoke();
            return previous != manager.musicVolume;
        }
    }
}
