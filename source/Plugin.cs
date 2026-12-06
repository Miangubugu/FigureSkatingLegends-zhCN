using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FslVisual
{
    public sealed class Plugin : MonoBehaviour
    {
        private bool interfaceOn, lightingOn, backdropReady, sceneDirty = true;
        private PanoramaLobby lobby;
        private RacePreparation preparation;
        private readonly CompetitionHud competitionHud = new CompetitionHud();
        private readonly CompetitionResults results = new CompetitionResults();
        private readonly ScoreNotice notices = new ScoreNotice();
        private readonly TutorialOverlay tutorial = new TutorialOverlay();
        private readonly IceHudSettings iceSettings = new IceHudSettings();
        private float nextRefresh;
        private int sceneHandle = -1;
        public static Plugin Current { get; private set; }

        private void Awake()
        {
            Current = this;
            string root = Path.GetDirectoryName(typeof(Plugin).Assembly.Location);
            try { ModLanguage.Initialize(root); }
            catch(Exception ex) { Debug.LogError("[FSL language] " + ex); }
            try { gameObject.AddComponent<BladeLoading>().Initialize(root); }
            catch(Exception ex) { Debug.LogWarning("[FSL loading] " + ex); }
            try { SkatingInterface.Initialize(root); interfaceOn = true; }
            catch(Exception ex) { Debug.LogError("[FSL UI] " + ex); }
            try { MenuBackdrop.Initialize(root); backdropReady = true; }
            catch(Exception ex) { Debug.LogWarning("[FSL menu] " + ex); }
            try { SkatingLighting.Initialize(root); lightingOn = true; }
            catch(Exception ex) { Debug.LogError("[FSL lighting] " + ex); }
            try { lobby = gameObject.AddComponent<PanoramaLobby>(); lobby.Initialize(root); }
            catch(Exception ex) { Debug.LogWarning("[FSL lobby] " + ex); }
            try { preparation = gameObject.AddComponent<RacePreparation>(); }
            catch(Exception ex) { Debug.LogWarning("[FSL race preparation] " + ex); }
            Canvas.preWillRenderCanvases += BeforeRender;
            SceneManager.sceneLoaded += WatchTutorialEntry;
            WatchTutorialEntry(SceneManager.GetActiveScene(),LoadSceneMode.Single);
            Debug.Log("[FSL] Visual 1.1, Unity " + Application.unityVersion);
        }

        private void WatchTutorialEntry(Scene scene,LoadSceneMode mode)
        {
            if(!scene.IsValid() || scene.name!="Skating")return;
            foreach(var item in scene.GetRootGameObjects())
            {
                if(item.name!="Canvas" || !item.GetComponent<Canvas>())continue;
                var entry=item.transform.Find("Menu/TechTutorial");
                if(!entry || entry.GetComponent<TutorialEntryActivation>())continue;
                entry.gameObject.AddComponent<TutorialEntryActivation>();
            }
        }

        internal void NativeTutorialEntryOpened(TutorialEntryActivation entry)
        {
            if(interfaceOn && SceneManager.GetActiveScene().handle==entry.gameObject.scene.handle)
                tutorial.EntryOpened(entry);
        }

        private void BeforeRender()
        {
            if (!interfaceOn) return;
            try
            {
                SkatingInterface.SetNativeIcePresentation(HudDisplayMode.PrepareForRender());
                SkatingInterface.BeforeRender();
            }
            catch (Exception error)
            {
                Debug.LogError("[FSL UI] Render preparation failed: " + error);
                interfaceOn = false;
                tutorial.Dispose();
                competitionHud.Dispose();
                results.Dispose();
                notices.Dispose();
                if(preparation)preparation.SetEnabled(false);
                SkatingInterface.Restore();
                return;
            }
            tutorial.Refresh();
            competitionHud.Refresh();
            results.Refresh();
            notices.Refresh();
            iceSettings.Refresh();
        }

        public void SetAppearance(bool ui, bool lighting)
        {
            if (!ui) { tutorial.Dispose(); competitionHud.Dispose(); results.Dispose(); notices.Dispose(); iceSettings.Dispose(); }
            if (preparation) preparation.SetEnabled(ui);
            if (interfaceOn && !ui) { SkatingInterface.Restore(); MenuBackdrop.Restore(); }
            if (lightingOn && !lighting) SkatingLighting.Restore();
            interfaceOn = ui;
            if (lobby) lobby.SetEnabled(ui);
            lightingOn = lighting;
            sceneDirty = true;
            nextRefresh = 0;
        }

        private void LateUpdate()
        {
            BeforeRender();
            int nextHandle = SceneManager.GetActiveScene().handle;
            if (nextHandle != sceneHandle) { sceneDirty = true; sceneHandle = nextHandle; }
            if (!sceneDirty && Time.unscaledTime < nextRefresh) return;
            bool force = sceneDirty;
            sceneDirty = false;
            nextRefresh = Time.unscaledTime + 0.30f;
            if (interfaceOn)
            {
                TryRefresh(SkatingInterface.Refresh, force, ref interfaceOn);
                if (!interfaceOn) { tutorial.Dispose(); competitionHud.Dispose(); results.Dispose(); notices.Dispose(); if(preparation)preparation.SetEnabled(false); }
            }
            if (interfaceOn && backdropReady)
            {
                try { MenuBackdrop.Refresh(force); }
                catch (Exception error)
                {
                    backdropReady = false;
                    Debug.LogWarning("[FSL menu] " + error);
                    MenuBackdrop.Restore();
                }
            }
            if (lightingOn) TryRefresh(SkatingLighting.Refresh, force, ref lightingOn);
        }

        private void TryRefresh(Action<bool> refresh, bool force, ref bool active)
        {
            try { refresh(force); }
            catch (Exception error)
            {
                Debug.LogError("[FSL] " + refresh.Method.DeclaringType.Name + ": " + error);
                active = false;
                try
                {
                    if (refresh.Method.DeclaringType == typeof(SkatingInterface)) SkatingInterface.Restore();
                    else SkatingLighting.Restore();
                }
                catch (Exception restoreError) { Debug.LogError(restoreError); }
            }
        }

        private void OnDestroy()
        {
            Canvas.preWillRenderCanvases -= BeforeRender;
            SceneManager.sceneLoaded -= WatchTutorialEntry;
            SetAppearance(false, false);
            Current = null;
        }
    }
}
