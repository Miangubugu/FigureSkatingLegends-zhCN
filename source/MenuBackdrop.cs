using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FslVisual
{
    internal static class MenuBackdrop
    {
        private static string assetPath;
        private static bool reportedLoadFailure;
        private static int activeScene = -1;
        private static Camera camera;
        private static SpriteRenderer header, repeat;
        private static Transform oldParent;
        private static Vector3 oldPosition, oldScale;
        private static Quaternion oldRotation;
        private static Color oldColor;
        private static bool repeatEnabled;
        private static Sprite original, replacement;
        private static Texture2D picture;

        public static void Initialize(string pluginDir)
        {
            assetPath = Path.Combine(pluginDir, "menu-rink.jpg");
            reportedLoadFailure = false;
        }

        public static void Refresh(bool force)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded || scene.buildIndex != 0)
            {
                if (activeScene != -1) Restore();
                return;
            }
            if (activeScene != -1 && scene.handle != activeScene) Restore();
            if (!header)
            {
                GameObject originalHeader = GameObject.Find("header");
                GameObject main = GameObject.Find("Main Camera");
                if (!originalHeader || !main || originalHeader.scene.handle != scene.handle) return;
                SpriteRenderer source = originalHeader.GetComponent<SpriteRenderer>();
                Camera menuCamera = main.GetComponent<Camera>();
                if (!source || !source.sprite || source.sprite.name != "Header 3" || !menuCamera) return;
                if (!LoadPicture()) return;
                activeScene = scene.handle;
                header = source;
                camera = menuCamera;
                Transform t = header.transform;
                oldParent = t.parent;
                oldPosition = t.localPosition;
                oldRotation = t.localRotation;
                oldScale = t.localScale;
                oldColor = header.color;
                original = header.sprite;
                Transform copy = t.Find("header (1)");
                if (copy) repeat = copy.GetComponent<SpriteRenderer>();
                if (repeat) { repeatEnabled = repeat.enabled; repeat.enabled = false; }
                // Keep the original sprite renderer behind the player preview and outside the UI canvas.
                t.SetParent(camera.transform,false);
                t.localRotation = Quaternion.identity;
                header.sprite = replacement;
                header.color = Color.white;
            }
            if (!camera || !replacement) return;
            float distance = Mathf.Min(camera.farClipPlane * .8f, 90f);
            float height = camera.orthographic ? 2f * camera.orthographicSize
                : 2f * distance * Mathf.Tan(camera.fieldOfView * .00872664626f);
            float width = height * camera.aspect;
            Vector3 imageSize = replacement.bounds.size;
            float cover = Mathf.Max(width / imageSize.x, height / imageSize.y) * 1.001f;
            header.transform.localPosition = new Vector3(0f,0f,distance);
            header.transform.localScale = new Vector3(cover,cover,1f);
        }

        private static bool LoadPicture()
        {
            if (replacement) return true;
            if (reportedLoadFailure || string.IsNullOrEmpty(assetPath) || !File.Exists(assetPath)) return false;
            picture = new Texture2D(2,2,TextureFormat.RGB24,false);
            if (!ImageConversion.LoadImage(picture,File.ReadAllBytes(assetPath),false))
            {
                Debug.LogWarning("[FSL] Could not decode menu-rink.jpg.");
                reportedLoadFailure = true;
                Object.Destroy(picture);
                picture = null;
                return false;
            }
            picture.name = "FSL menu arena";
            picture.wrapMode = TextureWrapMode.Clamp;
            picture.filterMode = FilterMode.Bilinear;
            replacement = Sprite.Create(picture,new Rect(0f,0f,picture.width,picture.height),
                new Vector2(.5f,.5f),100f);
            replacement.name = "FSL menu arena";
            return true;
        }

        public static void Restore()
        {
            if (header)
            {
                header.sprite = original;
                header.color = oldColor;
                Transform t = header.transform;
                t.SetParent(oldParent,false);
                t.localPosition = oldPosition;
                t.localRotation = oldRotation;
                t.localScale = oldScale;
            }
            if (repeat) repeat.enabled = repeatEnabled;
            if (replacement) Object.Destroy(replacement);
            if (picture) Object.Destroy(picture);
            header = null; repeat = null; camera = null; oldParent = null;
            original = null; replacement = null; picture = null; activeScene = -1;
        }
    }
}
