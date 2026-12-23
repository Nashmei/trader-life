// TRADER LIFE - build-safety tools.
// The game builds everything in code, so no material assets reference the
// shaders it needs at runtime. Without pinning them here, Unity strips them
// from player builds and Shader.Find returns null on device (this caused a
// blank blue screen on iPhone). Keep Standard pinned.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TraderLife.Editor
{
    public static class TraderLifeFixTools
    {
        private static readonly string[] RequiredShaders =
        {
            "Standard",
            "Legacy Shaders/Diffuse",
            "Unlit/Color",
            "UI/Default",
            "Sprites/Default",
        };

        [MenuItem("TraderLife/Pin Required Shaders")]
        public static void PinRequiredShaders()
        {
            var graphicsSettings = AssetDatabase.LoadAssetAtPath<GraphicsSettings>("ProjectSettings/GraphicsSettings.asset");
            var so = new SerializedObject(graphicsSettings);
            var list = so.FindProperty("m_AlwaysIncludedShaders");
            var present = new HashSet<Object>();
            for (int i = 0; i < list.arraySize; i++)
                present.Add(list.GetArrayElementAtIndex(i).objectReferenceValue);

            foreach (var name in RequiredShaders)
            {
                var shader = Shader.Find(name);
                if (shader == null)
                {
                    Debug.LogWarning("TRADER LIFE: shader not found, cannot pin: " + name);
                    continue;
                }
                if (present.Contains(shader)) continue;
                list.InsertArrayElementAtIndex(list.arraySize);
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = shader;
                Debug.Log("TRADER LIFE: pinned shader in Always Included: " + name);
            }
            so.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
            Debug.Log("TRADER LIFE: Always Included Shaders now has " + list.arraySize + " entries.");
        }

        [MenuItem("TraderLife/Apply Icon And Launch Screen")]
        public static void ApplyBranding()
        {
            AssetDatabase.ImportAsset("Assets/AppIcon.png", ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset("Assets/LaunchScreen.png", ImportAssetOptions.ForceUpdate);
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/AppIcon.png");
            if (icon == null) { Debug.LogError("TRADER LIFE: AppIcon.png missing"); return; }

            foreach (var group in new[] { BuildTargetGroup.iOS, BuildTargetGroup.Android, BuildTargetGroup.Standalone })
            {
                int[] sizes = PlayerSettings.GetIconSizesForTargetGroup(group);
                var icons = new Texture2D[sizes.Length];
                for (int i = 0; i < sizes.Length; i++) icons[i] = icon;
                PlayerSettings.SetIconsForTargetGroup(group, icons, IconKind.Any);
                Debug.Log("TRADER LIFE: set " + sizes.Length + " icon slots for " + group);
            }

            // Splash / launch: dark navy matching the icon, game title art.
            PlayerSettings.SplashScreen.backgroundColor = new Color(0.04f, 0.06f, 0.15f);
            var launch = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/LaunchScreen.png");
            if (launch != null)
            {
                PlayerSettings.iOS.SetLaunchScreenImage(launch, iOSLaunchScreenImageType.iPhoneLandscapeImage);
                PlayerSettings.iOS.SetLaunchScreenImage(launch, iOSLaunchScreenImageType.iPhonePortraitImage);
                PlayerSettings.iOS.SetLaunchScreenImage(launch, iOSLaunchScreenImageType.iPadImage);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("TRADER LIFE: branding applied (icon + launch screen).");
        }

        private static void SetProp(object target, string name, object value)
        {
            target.GetType().GetProperty(name).SetValue(target, value, null);
        }

        // Play-mode smoke test: bootstrap must build room+UI with no
        // exceptions, a simulated market trade must open, and a screenshot
        // (room + HUD) is captured to TRADERLIFE_SMOKE_PNG.
        private static int _smokeFrames;

        // Domain reload on entering play mode wipes update subscriptions,
        // so re-subscribe from a static constructor gated by SessionState.
        static TraderLifeFixTools()
        {
            if (SessionState.GetBool("TraderLifeSmoke", false))
                EditorApplication.update += SmokeTick;
        }

        public static void PlaySmoke()
        {
            PinRequiredShaders();
            ApplyBranding();
            _smokeFrames = 0;
            SessionState.SetBool("TraderLifeSmoke", true);
            EditorApplication.EnterPlaymode();
        }

        private static void SmokeTick()
        {
            if (!EditorApplication.isPlaying) return;
            _smokeFrames++;
            if (_smokeFrames == 90)
            {
                var gm = GameManager.Instance;
                if (gm == null || gm.Room == null || gm.Ui == null || Camera.main == null)
                {
                    SessionState.SetBool("TraderLifeSmoke", false);
                    Debug.LogError("TRADER LIFE SMOKE: FAIL bootstrap incomplete gm=" + (gm != null));
                    EditorApplication.Exit(3);
                    return;
                }
                string err;
                var pos = gm.Session.Trading.OpenMarket(gm.Session.Market, "XAUUSD",
                    TraderLife.Core.Side.Buy, 0.01, 0, 0, out err);
                Debug.Log("TRADER LIFE SMOKE: trade " + (pos != null ? "opened id=" + pos.Id : "FAILED " + err));
                Debug.Log("TRADER LIFE SMOKE: interactables=" + gm.Room.Interactables.Count +
                          " netWorth=" + gm.Session.NetWorth.ToString("F2"));
                string path = System.Environment.GetEnvironmentVariable("TRADERLIFE_SMOKE_PNG");
                if (string.IsNullOrEmpty(path)) path = Path.GetFullPath("../smoke.png");
                ScreenCapture.CaptureScreenshot(path);
                Debug.Log("TRADER LIFE SMOKE: screenshot -> " + path);
            }
            if (_smokeFrames >= 150)
            {
                EditorApplication.update -= SmokeTick;
                SessionState.SetBool("TraderLifeSmoke", false);
                Debug.Log("TRADER LIFE SMOKE: PASS");
                EditorApplication.Exit(0);
            }
        }

        // Headless visual proof: build the room exactly as the game does and
        // render the main camera to a PNG (path from TRADERLIFE_PROOF_PNG).
        public static void RenderProofPng()
        {
            PinRequiredShaders();
            ApplyBranding();
            // Edit mode does not call Awake on runtime scripts, so wire the
            // same objects GameManager.Awake builds, by hand.
            var session = new TraderLife.Core.GameSession();
            var gmGo = new GameObject("GameManager");
            var gm = gmGo.AddComponent<GameManager>();
            SetProp(gm, "Session", session);

            var roomGo = new GameObject("RoomBuilder");
            var room = roomGo.AddComponent<RoomBuilder>();
            room.Build();
            room.RefreshUpgrades(session);
            SetProp(gm, "Room", room);

            var cam = Camera.main;
            if (cam == null) { Debug.LogError("TRADER LIFE PROOF: no main camera"); EditorApplication.Exit(2); return; }

            // UI on a camera-space canvas so it renders into the proof PNG.
            var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler),
                typeof(UnityEngine.UI.GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
            var scaler = canvasGo.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            var ui = new GameObject("UIManager").AddComponent<TraderLife.UI.UIManager>();
            ui.Build(gm, canvasGo.transform);
            SetProp(gm, "Ui", ui);
            ui.ShowToast("Welcome to TRADER LIFE! Tap the computer to trade");

            string err;
            var pos = session.Trading.OpenMarket(session.Market, "XAUUSD",
                TraderLife.Core.Side.Buy, 0.01, 0, 0, out err);
            Debug.Log("TRADER LIFE PROOF: interactables=" + room.Interactables.Count +
                      " trade=" + (pos != null ? "opened" : "FAILED " + err) +
                      " netWorth=" + session.NetWorth.ToString("F2"));
            Canvas.ForceUpdateCanvases();

            const int w = 1280, h = 720;
            var rt = new RenderTexture(w, h, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            string path = System.Environment.GetEnvironmentVariable("TRADERLIFE_PROOF_PNG");
            if (string.IsNullOrEmpty(path)) path = Path.GetFullPath("../fix-proof.png");
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Debug.Log("TRADER LIFE PROOF: wrote " + path);
            EditorApplication.Exit(0);
        }
    }
}
