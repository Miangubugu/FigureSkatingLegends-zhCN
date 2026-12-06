using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FslVisual
{
    // The game enables this initially inactive card from ManagerScript.Update after reading the save.
    internal sealed class TutorialEntryActivation : MonoBehaviour
    {
        TutorialNative.PanelMask card, backing;
        bool bridging;
        void OnEnable()
        {
            if(Plugin.Current)Plugin.Current.NativeTutorialEntryOpened(this);
        }
        internal bool Bridge()
        {
            var menu=transform.parent;
            if(!menu || !transform.Find("Play") || !transform.Find("Menu") || !transform.Find("EN") || !transform.Find("RU"))
                return false;
            var poster=menu.Find("FSL Blade briefing/Photo");
            var ice=poster?poster.GetComponent<UnityEngine.UI.RawImage>():null;
            if(!ice || !ice.isActiveAndEnabled || !ice.texture)return false;
            // Keep these groups for the scene so the full HUD can reuse them after the bridge.
            if(card==null)card=new TutorialNative.PanelMask(gameObject);
            var plate=menu.Find("Image");
            if(backing==null && plate)backing=new TutorialNative.PanelMask(plate.gameObject);
            if(!bridging)
            {
                bridging=true;card.Hide();if(backing!=null)backing.Hide();
            }
            return true;
        }
        internal void Restore()
        {
            if(!bridging)return;
            card.Reveal();if(backing!=null)backing.Reveal();
            bridging=false;
        }
        void OnDisable(){Restore();}
        void OnDestroy(){Restore();if(card!=null)card.Dispose();if(backing!=null)backing.Dispose();}
    }

    internal sealed class TutorialFrame
    {
        public int Stage, Jumps, Spins, Steps, Combos, Triples, Pickups, Spawned, SelectedGroup, ActionRevision;
        public KeyCode DetailKey = KeyCode.F2, PadDetailKey = KeyCode.None;
        public readonly int[] JumpKinds = new int[6];
        public int SelectedStep, SelectedSpin, TargetJump, StepPoints, SequenceTiles, MarkerKind, FeedbackKind;
        public bool Grounded, StepInside, ChoreoActive;
        public string SpinChoice, Feedback, Nearby, LastMusic;
        public float MusicPoints, BeatTimer, Speed01, Elapsed, Tech, SkillTime01;
        public bool Finish, Reversed, SequenceActive, HasAction, Opening, DemoAvailable, RussianSelected, Suppressed;
        public bool Mobile, Controller, SkillActive;
        public string ActionName, Base, Goe, ActionTotal, BeatHint, SkillReadout, SkillTitle;
        public string PressJump, PressTurn, PressStep, PressSpin, PressCycle, PressMove, PressBoost;
        public Texture DemoTexture;
    }

    internal sealed class TutorialOverlay : IDisposable
    {
        private TutorialFrame frame;
        private TutorialNative native;
        private TutorialView view;
        private int handle = -1, lastFrame = -1;
        private float entered, nextSearch;
        private bool failed;
        private TutorialEntryActivation bridge;
        private float bridgeUntil;

        internal void EntryOpened(TutorialEntryActivation entry)
        {
            // A pre-render/layout pass may already have sampled the inactive card this frame.
            // Bypass its stamp and retry timer on this specific native transition.
            lastFrame=-1;
            nextSearch=0;
            Refresh();
            if(!failed && (view==null || native==null || frame==null || !frame.Opening) && entry.Bridge())
            {
                bridge=entry;
                bridgeUntil=Time.realtimeSinceStartup+.75f;
            }
        }
        private void RestoreBridge()
        {
            if(bridge)bridge.Restore();
            bridge=null;
        }

        public void Refresh()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (handle != scene.handle)
            {
                Dispose();
                handle = scene.handle;
                entered = Time.unscaledTime;
            }
            if(bridge)
            {
                if(Time.realtimeSinceStartup>=bridgeUntil)RestoreBridge();
                else nextSearch=0;
            }
            if (!scene.isLoaded || scene.name != "Skating" || failed || Time.frameCount == lastFrame) return;
            lastFrame = Time.frameCount;
            try
            {
                if (native == null)
                {
                    if (Time.unscaledTime < nextSearch || !SkatingInterface.ChineseFont) return;
                    native = TutorialNative.TryBind(scene);
                    if (native == null)
                    {
                        if (Time.unscaledTime - entered > 1f) nextSearch = Time.unscaledTime + .5f;
                        return;
                    }
                    frame = new TutorialFrame();
                }
                native.StockEnglish(HudDisplayMode.NativeIce);
                if (!native.Read(frame))
                {
                    Release();
                    nextSearch = Time.unscaledTime + .1f;
                    return;
                }
                if (frame.Suppressed || (HudDisplayMode.NativeIce && !frame.Opening && !frame.Finish))
                {
                    RestoreBridge();
                    if (view != null && view.Root && view.Root.activeSelf) view.Root.SetActive(false);
                    native.Reveal();
                    return;
                }
                if (view == null)
                    view = new TutorialView(SkatingInterface.ChineseFont, native.CanvasRoot, native.Start, native.Menu, native.Restart, native.English, native.Russian);
                if (!view.Root.activeSelf) view.Root.SetActive(true);
                view.Draw(frame);
                RestoreBridge();
                native.Present(view.DemoOpen);
            }
            catch (Exception ex)
            {
                failed = true;
                RestoreBridge();
                Release();
                Debug.LogError("[FSL teaching] Restored the native tutorial after an overlay error: " + ex);
            }
        }

        private void Release()
        {
            try { if (native != null) native.Dispose(); }
            finally
            {
                native = null;
                if (view != null) view.Dispose();
                view = null;
                frame = null;
            }
        }

        public void Dispose()
        {
            RestoreBridge();
            Release();
            handle = -1;
            lastFrame = -1;
            nextSearch = 0;
            failed = false;
        }
    }
}
