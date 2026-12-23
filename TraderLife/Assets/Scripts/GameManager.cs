// TRADER LIFE - Game manager: owns the session, save/load, input raycasts,
// and wires the room + UI together. Created automatically by Bootstrap.
using TraderLife.Core;
using TraderLife.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TraderLife
{
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }
        public GameSession Session { get; private set; }
        public RoomBuilder Room { get; private set; }
        public UIManager Ui { get; private set; }

        private const string SaveKey = "traderlife_save_v1";
        private float _hudTimer, _panelTimer, _autosaveTimer;
        private bool _resetArmed;

        private void Awake()
        {
            Instance = this;
            Application.targetFrameRate = 60;
            Screen.orientation = ScreenOrientation.LandscapeLeft;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            Session = LoadOrNew();

            if (FindObjectOfType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                es.transform.SetParent(transform, false);
            }

            // Room and UI build independently: a failure in one must never
            // blank the whole game (a stripped-shader crash here once left
            // only the camera's blue background on device).
            Room = new GameObject("RoomBuilder").AddComponent<RoomBuilder>();
            Room.transform.SetParent(transform, false);
            try
            {
                Room.Build();
                Room.RefreshUpgrades(Session);
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
            }

            var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            // Safe-area root (notch / home indicator)
            var safe = new GameObject("SafeArea", typeof(RectTransform));
            safe.transform.SetParent(canvasGo.transform, false);
            ApplySafeArea(safe.GetComponent<RectTransform>());

            Ui = new GameObject("UIManager").AddComponent<UIManager>();
            Ui.transform.SetParent(transform, false);
            try
            {
                Ui.Build(this, safe.transform);
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
            }

            Toast("Welcome to TRADER LIFE! Tap the computer to trade 📈");
        }

        private void ApplySafeArea(RectTransform rt)
        {
            var area = Screen.safeArea;
            rt.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
            rt.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private GameSession LoadOrNew()
        {
            string json = PlayerPrefs.GetString(SaveKey, "");
            var session = new GameSession();
            if (!string.IsNullOrEmpty(json))
            {
                try
                {
                    var dto = JsonUtility.FromJson<GameStateDto>(json);
                    if (dto != null && dto.Version == 1)
                    {
                        session.ImportState(dto);
                        return session;
                    }
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning("TRADER LIFE: save load failed, starting fresh. " + e.Message);
                }
            }
            return session;
        }

        public void SaveGame()
        {
            try
            {
                string json = JsonUtility.ToJson(Session.ExportState());
                PlayerPrefs.SetString(SaveKey, json);
                PlayerPrefs.Save();
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("TRADER LIFE: save failed. " + e.Message);
            }
        }

        public void ConfirmReset()
        {
            if (!_resetArmed)
            {
                _resetArmed = true;
                Toast("⚠️ Tap Reset again to erase this life and start over.");
                return;
            }
            _resetArmed = false;
            PlayerPrefs.DeleteKey(SaveKey);
            PlayerPrefs.Save();
            Session = new GameSession();
            Room.RefreshUpgrades(Session);
            Ui.RefreshHud();
            Ui.Phone.Hide();
            Ui.Computer.Hide();
            Toast("New life started. $500 trading, $380 bank, $120 cash. Good luck!");
            SaveGame();
        }

        public void Toast(string message)
        {
            SoundFx.Pop();
            if (Ui != null) Ui.ShowToast(message);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            Session.AdvanceRealTime(dt);

            foreach (var toast in Session.Toasts) Toast(toast);
            Session.Toasts.Clear();

            // Exhaustion / starvation warnings + forced sleep
            if (Session.Life.Exhausted && !Ui.AnyPanelOpen)
            {
                Toast("😴 You collapsed from exhaustion and slept 6 hours.");
                Session.Sleep(6);
                SaveGame();
            }

            _hudTimer += dt;
            if (_hudTimer > 0.25f) { _hudTimer = 0; Ui.RefreshHud(); }
            _panelTimer += dt;
            if (_panelTimer > 0.6f) { _panelTimer = 0; Ui.TickPanels(); }
            _autosaveTimer += dt;
            if (_autosaveTimer > 15f) { _autosaveTimer = 0; SaveGame(); }

            HandleTap();
        }

        private void HandleTap()
        {
            bool tapped = false;
            Vector2 screenPos = Vector2.zero;
            if (Input.GetMouseButtonDown(0)) { tapped = true; screenPos = Input.mousePosition; }
            else if (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began)
            {
                tapped = true;
                screenPos = Input.GetTouch(0).position;
            }
            if (!tapped) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
            if (Camera.main == null) return;

            Ray ray = Camera.main.ScreenPointToRay(screenPos);
            RaycastHit hit;
            if (Physics.Raycast(ray, out hit, 100f))
            {
                var inter = hit.collider.GetComponentInParent<Interactable>();
                if (inter != null)
                {
                    SoundFx.Tap();
                    Room.Select(inter);
                    Ui.OpenObject(inter.Id);
                }
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) SaveGame();
        }

        private void OnApplicationQuit()
        {
            SaveGame();
        }
    }

    /// <summary>Zero-setup bootstrap: press Play in any empty scene and the game builds itself.</summary>
    public static class Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            if (Object.FindObjectOfType<GameManager>() != null) return;
            var go = new GameObject("TRADER LIFE");
            go.AddComponent<GameManager>();
            Object.DontDestroyOnLoad(go);
        }
    }
}
