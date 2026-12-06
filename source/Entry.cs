using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Doorstop
{
    public static class Entrypoint
    {
        private static bool armed;
        private static GameObject host;

        // Doorstop calls Start before the scene is ready. The scene callback runs on Unity's main thread.
        public static void Start()
        {
            if (armed) return;
            try
            {
                SceneManager.sceneLoaded += OnSceneLoaded;
                armed = true;
                Report("Waiting for the first Unity scene.");
            }
            catch (Exception error) { Report(error.ToString()); }
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (host != null) return;
            try
            {
                host = new GameObject("FSL Visual");
                UnityEngine.Object.DontDestroyOnLoad(host);
                host.AddComponent<FslVisual.Plugin>();
                SceneManager.sceneLoaded -= OnSceneLoaded;
                Report("Started in " + scene.name);
            }
            catch (Exception error)
            {
                Report(error.ToString());
                if (host != null) UnityEngine.Object.Destroy(host);
                host = null;
            }
        }

        private static void Report(string message)
        {
            try
            {
                string path = Path.Combine(Path.GetDirectoryName(typeof(Entrypoint).Assembly.Location), "startup.log");
                File.AppendAllText(path, message + Environment.NewLine);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
