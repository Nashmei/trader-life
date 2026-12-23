// TRADER LIFE - Stylized isometric cartoon room built entirely from primitives.
// Furniture is tappable (Interactable + collider), upgrades change the room,
// a little trader character idles/bobs and turns toward what you tap.
using System.Collections.Generic;
using TraderLife.Core;
using UnityEngine;

namespace TraderLife
{
    public class Interactable : MonoBehaviour
    {
        public string Id;
        public string Label;
        public TextMesh LabelMesh;
        public GameObject Ring;
        private float _pulse;

        public void SetSelected(bool selected)
        {
            if (LabelMesh != null) LabelMesh.gameObject.SetActive(selected);
            if (Ring != null) Ring.SetActive(selected);
        }

        private void Update()
        {
            if (Ring != null && Ring.activeSelf)
            {
                _pulse += Time.deltaTime * 4f;
                float s = 1f + Mathf.Sin(_pulse) * 0.06f;
                Ring.transform.localScale = new Vector3(s, 1f, s);
            }
            if (LabelMesh != null && LabelMesh.gameObject.activeSelf && Camera.main != null)
                LabelMesh.transform.rotation = Camera.main.transform.rotation;
        }
    }

    public class RoomBuilder : MonoBehaviour
    {
        public readonly List<Interactable> Interactables = new List<Interactable>();
        private readonly Dictionary<string, Material> _mats = new Dictionary<string, Material>();
        private GameObject _monitor2, _monitor3, _plant, _poster, _rug, _sofa, _clothesRack, _skyline;
        private MeshRenderer _tvScreen, _wallBack, _wallLeft, _blanket, _shirt, _pcGlow;
        private readonly List<MeshRenderer> _monitorScreens = new List<MeshRenderer>();
        private readonly List<Transform> _chartBars = new List<Transform>();
        private Transform _character;
        private float _time;
        private Interactable _selected;

        // ---------------------------------------------------------------- mats
        private static Shader _roomShader;

        // Shader.Find returns null in a player build if no asset references
        // the shader (it gets stripped) — that exact bug blanked the game to
        // a blue screen on device. Standard is also pinned in GraphicsSettings
        // Always Included Shaders; this fallback chain is belt-and-braces so
        // a missing shader can never kill room building again.
        private static Shader RoomShader()
        {
            if (_roomShader != null) return _roomShader;
            string[] candidates = { "Standard", "Legacy Shaders/Diffuse", "Unlit/Color", "Hidden/Internal-Colored" };
            foreach (var name in candidates)
            {
                _roomShader = Shader.Find(name);
                if (_roomShader != null) break;
            }
            if (_roomShader == null)
            {
                var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                var renderer = probe.GetComponent<MeshRenderer>();
                if (renderer != null && renderer.sharedMaterial != null)
                    _roomShader = renderer.sharedMaterial.shader;
                Object.Destroy(probe);
            }
            return _roomShader;
        }

        private Material Mat(string key, Color color, float emission = 0f)
        {
            Material m;
            if (_mats.TryGetValue(key, out m)) return m;
            var shader = RoomShader();
            m = shader != null ? new Material(shader) : new Material(Shader.Find("Hidden/InternalErrorShader"));
            if (m.HasProperty("_Color")) m.color = color;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.25f);
            if (emission > 0f && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", color * emission);
            }
            _mats[key] = m;
            return m;
        }

        private static Color C(float r, float g, float b) { return new Color(r, g, b); }

        // ------------------------------------------------------------ primitives
        private GameObject Box(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, bool collider = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().material = mat;
            if (!collider) Object.Destroy(go.GetComponent<BoxCollider>());
            return go;
        }

        private GameObject Cyl(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().material = mat;
            Object.Destroy(go.GetComponent<CapsuleCollider>());
            return go;
        }

        private GameObject Sph(Transform parent, string name, Vector3 pos, float diameter, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = Vector3.one * diameter;
            go.GetComponent<MeshRenderer>().material = mat;
            Object.Destroy(go.GetComponent<SphereCollider>());
            return go;
        }

        private Interactable MakeInteractable(GameObject root, string id, string label, Vector3 labelPos, float ringRadius)
        {
            var inter = root.AddComponent<Interactable>();
            inter.Id = id; inter.Label = label;
            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.8f, 0);
            col.size = new Vector3(ringRadius * 1.6f, 1.8f, ringRadius * 1.6f);

            var labelGo = new GameObject("Label");
            labelGo.transform.SetParent(root.transform, false);
            labelGo.transform.localPosition = labelPos;
            var tm = labelGo.AddComponent<TextMesh>();
            tm.text = label;
            tm.fontSize = 48;
            tm.characterSize = 0.055f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.color = new Color(1f, 0.85f, 0.35f);
            labelGo.SetActive(false);
            inter.LabelMesh = tm;

            var ring = Cyl(root.transform, "Ring", new Vector3(0, 0.03f, 0),
                           new Vector3(ringRadius * 2f, 0.03f, ringRadius * 2f),
                           Mat("ring", C(1f, 0.75f, 0.2f), 0.9f));
            ring.SetActive(false);
            inter.Ring = ring;
            Interactables.Add(inter);
            return inter;
        }

        public void Select(Interactable inter)
        {
            if (_selected != null) _selected.SetSelected(false);
            _selected = inter;
            if (_selected != null)
            {
                _selected.SetSelected(true);
                if (_character != null)
                {
                    Vector3 target = _selected.transform.position;
                    target.y = _character.position.y;
                    _character.LookAt(target);
                }
            }
        }

        // ---------------------------------------------------------------- build
        public void Build()
        {
            BuildEnvironment();
            BuildRoomShell();
            BuildBed();
            BuildDeskAndPc();
            BuildFridge();
            BuildTv();
            BuildWardrobe();
            BuildExtras();
            BuildCharacter();
        }

        private void BuildEnvironment()
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = C(0.42f, 0.68f, 0.92f);
            cam.fieldOfView = 31f;
            camGo.transform.position = new Vector3(9.6f, 8.6f, 9.6f);
            camGo.transform.LookAt(new Vector3(0, 0.6f, 0));
            camGo.AddComponent<AudioListener>();

            var sunGo = new GameObject("Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = C(1f, 0.93f, 0.82f);
            sun.intensity = 1.25f;
            sun.shadowStrength = 0.75f;
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(48f, -38f, 0f);

            var lampGo = new GameObject("RoomLight");
            var lamp = lampGo.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.color = C(1f, 0.85f, 0.6f);
            lamp.intensity = 0.55f;
            lamp.range = 12f;
            lampGo.transform.position = new Vector3(0, 3.4f, 0.5f);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = C(0.70f, 0.70f, 0.78f);
        }

        private void BuildRoomShell()
        {
            var root = new GameObject("Room").transform;
            root.SetParent(transform, false);

            // Dollhouse base slab + soft ground disc so the room sits in the
            // scene instead of floating on the background color.
            Box(root, "BaseSlab", new Vector3(0, -0.32f, 0), new Vector3(8.7f, 0.45f, 8.7f), Mat("base", C(0.36f, 0.42f, 0.58f)));
            Cyl(root, "Ground", new Vector3(0, -0.62f, 0), new Vector3(24f, 0.12f, 24f), Mat("ground", C(0.42f, 0.72f, 0.52f)));

            // Floor: warm wood planks
            var floorMats = new[] { Mat("wood1", C(0.82f, 0.64f, 0.44f)), Mat("wood2", C(0.76f, 0.57f, 0.38f)) };
            for (int i = 0; i < 8; i++)
                Box(root, "Plank", new Vector3(-3.5f + i, -0.05f, 0), new Vector3(1f, 0.1f, 8f), floorMats[i % 2]);

            // Walls (back + left) - dollhouse style, open toward camera
            var wallMat = Mat("wall", C(0.93f, 0.88f, 0.80f));
            _wallBack = Box(root, "WallBack", new Vector3(0, 1.9f, -4f), new Vector3(8.2f, 3.8f, 0.2f), wallMat).GetComponent<MeshRenderer>();
            _wallLeft = Box(root, "WallLeft", new Vector3(-4f, 1.9f, 0), new Vector3(0.2f, 3.8f, 8.2f), Mat("wallL", C(0.86f, 0.90f, 0.94f))).GetComponent<MeshRenderer>();
            Box(root, "SkirtBack", new Vector3(0, 0.12f, -3.88f), new Vector3(8f, 0.24f, 0.06f), Mat("skirt", C(1f, 1f, 1f)));
            Box(root, "SkirtLeft", new Vector3(-3.88f, 0.12f, 0), new Vector3(0.06f, 0.24f, 8f), Mat("skirt", C(1f, 1f, 1f)));

            // Window with sky + sun + skyline (skyline appears with apartment upgrade)
            var win = new GameObject("Window").transform;
            win.SetParent(root, false);
            win.localPosition = new Vector3(2.2f, 2.2f, -3.88f);
            Box(win, "Sky", new Vector3(0, 0, -0.04f), new Vector3(2.2f, 1.7f, 0.04f), Mat("sky", C(0.55f, 0.80f, 1f), 0.55f));
            Sph(win, "SunDisc", new Vector3(0.65f, 0.45f, 0f), 0.42f, Mat("sundisc", C(1f, 0.85f, 0.3f), 1.2f));
            _skyline = new GameObject("Skyline");
            _skyline.transform.SetParent(win, false);
            var cityMat = Mat("city", C(0.35f, 0.45f, 0.65f), 0.15f);
            float[] heights = { 0.5f, 0.85f, 0.62f, 1.0f, 0.7f, 0.55f };
            for (int i = 0; i < heights.Length; i++)
                Box(_skyline.transform, "Tower", new Vector3(-0.9f + i * 0.36f, -0.85f + heights[i] / 2f, 0.01f),
                    new Vector3(0.3f, heights[i], 0.03f), cityMat);
            _skyline.SetActive(false);
            var frameMat = Mat("frame", C(1f, 1f, 1f));
            Box(win, "FrameT", new Vector3(0, 0.88f, 0.03f), new Vector3(2.36f, 0.1f, 0.08f), frameMat);
            Box(win, "FrameB", new Vector3(0, -0.88f, 0.03f), new Vector3(2.36f, 0.1f, 0.08f), frameMat);
            Box(win, "FrameL", new Vector3(-1.14f, 0, 0.03f), new Vector3(0.1f, 1.86f, 0.08f), frameMat);
            Box(win, "FrameR", new Vector3(1.14f, 0, 0.03f), new Vector3(0.1f, 1.86f, 0.08f), frameMat);
            Box(win, "FrameM", new Vector3(0, 0, 0.03f), new Vector3(0.06f, 1.7f, 0.06f), frameMat);

            // Rug
            _rug = Cyl(root, "Rug", new Vector3(0.2f, 0.02f, 0.6f), new Vector3(3.4f, 0.03f, 2.6f), Mat("rug", C(0.75f, 0.35f, 0.38f)));
            Cyl(root, "RugInner", new Vector3(0.2f, 0.035f, 0.6f), new Vector3(2.7f, 0.03f, 1.95f), Mat("rug2", C(0.92f, 0.78f, 0.55f)));
        }

        private void BuildBed()
        {
            var bed = new GameObject("Bed");
            bed.transform.SetParent(transform, false);
            bed.transform.localPosition = new Vector3(-2.9f, 0, -2.6f);
            var wood = Mat("bedwood", C(0.55f, 0.38f, 0.24f));
            Box(bed.transform, "Frame", new Vector3(0, 0.28f, 0), new Vector3(1.5f, 0.35f, 2.6f), wood);
            Box(bed.transform, "Headboard", new Vector3(0, 0.85f, -1.28f), new Vector3(1.5f, 1.3f, 0.14f), wood);
            Box(bed.transform, "Mattress", new Vector3(0, 0.55f, 0), new Vector3(1.38f, 0.22f, 2.45f), Mat("mattress", C(0.97f, 0.96f, 0.93f)));
            _blanket = Box(bed.transform, "Blanket", new Vector3(0, 0.68f, 0.45f), new Vector3(1.42f, 0.14f, 1.7f),
                           Mat("blanket", C(0.25f, 0.55f, 0.85f))).GetComponent<MeshRenderer>();
            Box(bed.transform, "Pillow", new Vector3(0, 0.72f, -0.95f), new Vector3(0.95f, 0.18f, 0.55f), Mat("pillow", C(1f, 1f, 1f)));
            // Nightstand + phone
            Box(bed.transform, "Nightstand", new Vector3(1.15f, 0.35f, -1.05f), new Vector3(0.55f, 0.7f, 0.55f), wood);
            var phone = new GameObject("Phone");
            phone.transform.SetParent(transform, false);
            phone.transform.localPosition = new Vector3(-1.75f, 0.74f, -3.65f);
            phone.transform.rotation = Quaternion.Euler(-65f, 20f, 0f);
            Box(phone.transform, "PhoneBody", Vector3.zero, new Vector3(0.30f, 0.58f, 0.05f), Mat("phonebody", C(0.12f, 0.12f, 0.16f)));
            Box(phone.transform, "PhoneScreen", new Vector3(0, 0, -0.035f), new Vector3(0.26f, 0.52f, 0.02f),
                Mat("phonescreen", C(0.30f, 0.85f, 0.55f), 0.9f));
            MakeInteractable(bed, "bed", "🛏 Bed - Sleep", new Vector3(0, 2.0f, 0), 1.25f);
            MakeInteractable(phone, "phone", "📱 Phone", new Vector3(0, 0.85f, 0), 0.55f);
        }

        private GameObject BuildMonitor(Transform parent, Vector3 pos, float yaw, string name)
        {
            var mon = new GameObject(name);
            mon.transform.SetParent(parent, false);
            mon.transform.localPosition = pos;
            mon.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var dark = Mat("darkplastic", C(0.13f, 0.14f, 0.18f));
            Box(mon.transform, "Stand", new Vector3(0, 0.16f, 0.05f), new Vector3(0.09f, 0.34f, 0.09f), dark);
            Box(mon.transform, "Base", new Vector3(0, 0.02f, 0.05f), new Vector3(0.5f, 0.04f, 0.34f), dark);
            Box(mon.transform, "Bezel", new Vector3(0, 0.62f, 0), new Vector3(1.18f, 0.72f, 0.06f), dark);
            var screen = Box(mon.transform, "Screen", new Vector3(0, 0.62f, 0.04f), new Vector3(1.08f, 0.62f, 0.02f),
                             Mat("screen" + name, C(0.08f, 0.16f, 0.14f), 0.7f));
            _monitorScreens.Add(screen.GetComponent<MeshRenderer>());
            // Mini candlesticks on the screen
            var upMat = Mat("candleup", C(0.15f, 0.85f, 0.45f), 0.9f);
            var dnMat = Mat("candledn", C(0.95f, 0.35f, 0.35f), 0.9f);
            for (int i = 0; i < 9; i++)
            {
                float h = 0.12f + (Mathf.Sin(i * 1.7f) * 0.5f + 0.5f) * 0.30f;
                var bar = Box(mon.transform, "Bar", new Vector3(-0.44f + i * 0.11f, 0.40f + h / 2f, 0.06f),
                              new Vector3(0.07f, h, 0.015f), i % 3 == 2 ? dnMat : upMat);
                _chartBars.Add(bar.transform);
            }
            return mon;
        }

        private void BuildDeskAndPc()
        {
            var desk = new GameObject("Desk");
            desk.transform.SetParent(transform, false);
            desk.transform.localPosition = new Vector3(0.4f, 0, -3.15f);
            var top = Mat("desktop", C(0.62f, 0.45f, 0.30f));
            var leg = Mat("deskleg", C(0.25f, 0.26f, 0.30f));
            Box(desk.transform, "Top", new Vector3(0, 0.92f, 0), new Vector3(3.1f, 0.1f, 1.05f), top);
            foreach (var x in new[] { -1.42f, 1.42f })
                Box(desk.transform, "Leg", new Vector3(x, 0.45f, 0), new Vector3(0.1f, 0.9f, 0.9f), leg);
            // Keyboard + mug + notebook
            Box(desk.transform, "Keyboard", new Vector3(0, 0.99f, 0.28f), new Vector3(1.05f, 0.04f, 0.36f), Mat("kbd", C(0.16f, 0.17f, 0.22f)));
            Cyl(desk.transform, "Mug", new Vector3(0.85f, 1.06f, 0.30f), new Vector3(0.17f, 0.20f, 0.17f), Mat("mug", C(0.95f, 0.45f, 0.25f)));
            Box(desk.transform, "Notebook", new Vector3(-0.95f, 0.985f, 0.28f), new Vector3(0.5f, 0.03f, 0.36f), Mat("notebook", C(0.98f, 0.95f, 0.85f)));
            // PC tower with glowing strip
            Box(desk.transform, "PcTower", new Vector3(1.28f, 0.42f, -0.1f), new Vector3(0.42f, 0.84f, 0.8f), Mat("pctower", C(0.15f, 0.16f, 0.22f)));
            _pcGlow = Box(desk.transform, "PcGlow", new Vector3(1.06f, 0.42f, 0.31f), new Vector3(0.03f, 0.7f, 0.05f),
                          Mat("pcglow", C(0.3f, 0.7f, 1f), 1.1f)).GetComponent<MeshRenderer>();

            BuildMonitor(desk.transform, new Vector3(0, 0.97f, -0.22f), 0f, "Monitor1");
            _monitor2 = BuildMonitor(desk.transform, new Vector3(-1.22f, 0.97f, -0.10f), 22f, "Monitor2");
            _monitor3 = BuildMonitor(desk.transform, new Vector3(1.22f, 0.97f, -0.10f), -22f, "Monitor3");
            _monitor2.SetActive(false);
            _monitor3.SetActive(false);

            // Chair
            var chair = new GameObject("Chair");
            chair.transform.SetParent(transform, false);
            chair.transform.localPosition = new Vector3(0.4f, 0, -1.95f);
            var chairMat = Mat("chair", C(0.20f, 0.22f, 0.30f));
            Box(chair.transform, "Seat", new Vector3(0, 0.58f, 0), new Vector3(0.72f, 0.12f, 0.68f), chairMat);
            Box(chair.transform, "Back", new Vector3(0, 1.12f, 0.34f), new Vector3(0.68f, 1.0f, 0.12f), chairMat);
            Cyl(chair.transform, "Pole", new Vector3(0, 0.30f, 0), new Vector3(0.09f, 0.55f, 0.09f), leg);
            Cyl(chair.transform, "ChairBase", new Vector3(0, 0.05f, 0), new Vector3(0.75f, 0.07f, 0.75f), leg);

            MakeInteractable(desk, "computer", "💻 Computer - Trade", new Vector3(0, 2.35f, 0), 1.55f);
            MakeInteractable(chair, "desk", "📚 Desk - Study / Work", new Vector3(0, 2.05f, 0), 0.75f);
        }

        private void BuildFridge()
        {
            var fridge = new GameObject("Fridge");
            fridge.transform.SetParent(transform, false);
            fridge.transform.localPosition = new Vector3(3.35f, 0, -3.25f);
            Box(fridge.transform, "Body", new Vector3(0, 1.0f, 0), new Vector3(1.0f, 2.0f, 0.9f), Mat("fridge", C(0.88f, 0.92f, 0.96f)));
            Box(fridge.transform, "DoorLine", new Vector3(0, 1.35f, 0.46f), new Vector3(0.96f, 0.03f, 0.02f), Mat("fridgeline", C(0.6f, 0.65f, 0.72f)));
            Box(fridge.transform, "Handle", new Vector3(-0.38f, 1.15f, 0.50f), new Vector3(0.05f, 0.55f, 0.05f), Mat("handle", C(0.55f, 0.58f, 0.65f)));
            var magnetColors = new[] { C(0.95f, 0.4f, 0.4f), C(0.4f, 0.8f, 0.5f), C(0.4f, 0.6f, 1f), C(1f, 0.8f, 0.3f) };
            for (int i = 0; i < 4; i++)
                Cyl(fridge.transform, "Magnet", new Vector3(-0.25f + (i % 2) * 0.45f, 1.65f - (i / 2) * 0.35f, 0.47f),
                    new Vector3(0.11f, 0.03f, 0.11f), Mat("magnet" + i, magnetColors[i], 0.2f))
                    .transform.rotation = Quaternion.Euler(90f, 0, 0);
            MakeInteractable(fridge, "fridge", "🧊 Fridge - Eat", new Vector3(0, 2.45f, 0), 0.85f);
        }

        private void BuildTv()
        {
            var tv = new GameObject("TV");
            tv.transform.SetParent(transform, false);
            tv.transform.localPosition = new Vector3(3.45f, 0, 0.6f);
            tv.transform.rotation = Quaternion.Euler(0, -90f, 0);
            Box(tv.transform, "Stand", new Vector3(0, 0.32f, 0), new Vector3(2.0f, 0.55f, 0.55f), Mat("tvstand", C(0.45f, 0.33f, 0.22f)));
            Box(tv.transform, "Bezel", new Vector3(0, 1.25f, 0), new Vector3(1.9f, 1.12f, 0.09f), Mat("darkplastic", C(0.13f, 0.14f, 0.18f)));
            _tvScreen = Box(tv.transform, "TvScreen", new Vector3(0, 1.25f, 0.055f), new Vector3(1.78f, 1.0f, 0.02f),
                            Mat("tvscreen", C(0.25f, 0.55f, 0.95f), 0.85f)).GetComponent<MeshRenderer>();
            MakeInteractable(tv, "tv", "📺 TV - Relax", new Vector3(0, 2.3f, 0), 1.1f);

            // Sofa (appears with apartment upgrade)
            _sofa = new GameObject("Sofa");
            _sofa.transform.SetParent(transform, false);
            _sofa.transform.localPosition = new Vector3(1.7f, 0, 0.6f);
            _sofa.transform.rotation = Quaternion.Euler(0, 90f, 0);
            var sofaMat = Mat("sofa", C(0.30f, 0.55f, 0.62f));
            Box(_sofa.transform, "SofaBase", new Vector3(0, 0.42f, 0), new Vector3(2.0f, 0.55f, 0.95f), sofaMat);
            Box(_sofa.transform, "SofaBack", new Vector3(0, 0.85f, -0.40f), new Vector3(2.0f, 0.85f, 0.28f), sofaMat);
            Box(_sofa.transform, "ArmL", new Vector3(-1.02f, 0.68f, 0), new Vector3(0.28f, 0.75f, 0.95f), sofaMat);
            Box(_sofa.transform, "ArmR", new Vector3(1.02f, 0.68f, 0), new Vector3(0.28f, 0.75f, 0.95f), sofaMat);
            Box(_sofa.transform, "Cushion", new Vector3(-0.45f, 0.72f, 0.05f), new Vector3(0.55f, 0.16f, 0.55f), Mat("cushion", C(1f, 0.75f, 0.3f)));
            _sofa.SetActive(false);
        }

        private void BuildWardrobe()
        {
            var ward = new GameObject("Wardrobe");
            ward.transform.SetParent(transform, false);
            ward.transform.localPosition = new Vector3(-3.45f, 0, 0.9f);
            ward.transform.rotation = Quaternion.Euler(0, 90f, 0);
            var wood = Mat("wardwood", C(0.60f, 0.44f, 0.30f));
            Box(ward.transform, "Body", new Vector3(0, 1.25f, 0), new Vector3(1.7f, 2.5f, 0.7f), wood);
            Box(ward.transform, "DoorL", new Vector3(-0.43f, 1.25f, 0.37f), new Vector3(0.80f, 2.34f, 0.04f), Mat("warddoor", C(0.68f, 0.51f, 0.36f)));
            Box(ward.transform, "DoorR", new Vector3(0.43f, 1.25f, 0.37f), new Vector3(0.80f, 2.34f, 0.04f), Mat("warddoor", C(0.68f, 0.51f, 0.36f)));
            Sph(ward.transform, "KnobL", new Vector3(-0.08f, 1.25f, 0.43f), 0.09f, Mat("knob", C(0.85f, 0.70f, 0.30f), 0.3f));
            Sph(ward.transform, "KnobR", new Vector3(0.08f, 1.25f, 0.43f), 0.09f, Mat("knob", C(0.85f, 0.70f, 0.30f), 0.3f));
            MakeInteractable(ward, "wardrobe", "👔 Wardrobe", new Vector3(0, 3.0f, 0), 1.0f);

            // Clothes rack (designer outfit upgrade)
            _clothesRack = new GameObject("ClothesRack");
            _clothesRack.transform.SetParent(transform, false);
            _clothesRack.transform.localPosition = new Vector3(-3.3f, 0, 2.6f);
            var metal = Mat("metal", C(0.7f, 0.72f, 0.78f));
            Cyl(_clothesRack.transform, "PoleL", new Vector3(-0.55f, 0.85f, 0), new Vector3(0.06f, 1.7f, 0.06f), metal);
            Cyl(_clothesRack.transform, "PoleR", new Vector3(0.55f, 0.85f, 0), new Vector3(0.06f, 1.7f, 0.06f), metal);
            var rail = Cyl(_clothesRack.transform, "Rail", new Vector3(0, 1.68f, 0), new Vector3(0.06f, 1.2f, 0.06f), metal);
            rail.transform.rotation = Quaternion.Euler(0, 0, 90f);
            var shirtColors = new[] { C(0.9f, 0.35f, 0.4f), C(0.3f, 0.6f, 0.95f), C(0.95f, 0.9f, 0.85f), C(0.25f, 0.25f, 0.3f) };
            for (int i = 0; i < 4; i++)
                Box(_clothesRack.transform, "Shirt", new Vector3(-0.42f + i * 0.28f, 1.28f, 0),
                    new Vector3(0.24f, 0.72f, 0.07f), Mat("shirt" + i, shirtColors[i]));
            _clothesRack.SetActive(false);
        }

        private void BuildExtras()
        {
            // Plant
            _plant = new GameObject("Plant");
            _plant.transform.SetParent(transform, false);
            _plant.transform.localPosition = new Vector3(3.4f, 0, 2.9f);
            Cyl(_plant.transform, "Pot", new Vector3(0, 0.28f, 0), new Vector3(0.55f, 0.55f, 0.55f), Mat("pot", C(0.85f, 0.45f, 0.30f)));
            Cyl(_plant.transform, "Stem", new Vector3(0, 0.85f, 0), new Vector3(0.08f, 0.7f, 0.08f), Mat("stem", C(0.3f, 0.55f, 0.3f)));
            var leaf = Mat("leaf", C(0.25f, 0.70f, 0.35f));
            Sph(_plant.transform, "LeafBall", new Vector3(0, 1.45f, 0), 0.85f, leaf);
            Sph(_plant.transform, "LeafBall2", new Vector3(0.32f, 1.15f, 0.15f), 0.55f, leaf);
            Sph(_plant.transform, "LeafBall3", new Vector3(-0.32f, 1.20f, -0.1f), 0.5f, leaf);
            _plant.SetActive(false);

            // Bull poster on back wall
            _poster = new GameObject("Poster");
            _poster.transform.SetParent(transform, false);
            _poster.transform.localPosition = new Vector3(-1.6f, 2.45f, -3.87f);
            Box(_poster.transform, "PosterBg", Vector3.zero, new Vector3(1.35f, 1.0f, 0.03f), Mat("posterbg", C(0.10f, 0.35f, 0.22f), 0.25f));
            var gold = Mat("postergold", C(1f, 0.78f, 0.25f), 0.7f);
            for (int i = 0; i < 5; i++)
            {
                float h = 0.18f + i * 0.13f;
                Box(_poster.transform, "PosterBar", new Vector3(-0.45f + i * 0.22f, -0.38f + h / 2f, 0.03f),
                    new Vector3(0.15f, h, 0.02f), gold);
            }
            _poster.SetActive(false);

            // Wall clock + shelf with books
            var clock = Cyl(transform, "Clock", new Vector3(-3.87f, 2.7f, -1.6f), new Vector3(0.62f, 0.06f, 0.62f),
                            Mat("clockface", C(1f, 1f, 1f)));
            clock.transform.rotation = Quaternion.Euler(0, 0, 90f);
            var shelf = new GameObject("Shelf");
            shelf.transform.SetParent(transform, false);
            shelf.transform.localPosition = new Vector3(-0.9f, 2.15f, -3.80f);
            Box(shelf.transform, "ShelfBoard", Vector3.zero, new Vector3(1.5f, 0.07f, 0.34f), Mat("shelfwood", C(0.6f, 0.44f, 0.3f)));
            var bookColors = new[] { C(0.85f, 0.35f, 0.35f), C(0.3f, 0.55f, 0.9f), C(0.35f, 0.75f, 0.45f), C(0.95f, 0.75f, 0.3f), C(0.6f, 0.4f, 0.85f) };
            for (int i = 0; i < 5; i++)
                Box(shelf.transform, "Book", new Vector3(-0.55f + i * 0.20f, 0.24f, 0),
                    new Vector3(0.15f, 0.42f + (i % 3) * 0.05f, 0.26f), Mat("book" + i, bookColors[i]));

            // Floor lamp
            var lamp = new GameObject("FloorLamp");
            lamp.transform.SetParent(transform, false);
            lamp.transform.localPosition = new Vector3(-3.4f, 0, -0.9f);
            Cyl(lamp.transform, "LampBase", new Vector3(0, 0.05f, 0), new Vector3(0.45f, 0.08f, 0.45f), Mat("lampmetal", C(0.3f, 0.3f, 0.35f)));
            Cyl(lamp.transform, "LampPole", new Vector3(0, 0.95f, 0), new Vector3(0.06f, 1.8f, 0.06f), Mat("lampmetal", C(0.3f, 0.3f, 0.35f)));
            Cyl(lamp.transform, "LampShade", new Vector3(0, 1.95f, 0), new Vector3(0.62f, 0.55f, 0.62f), Mat("lampshade", C(1f, 0.85f, 0.55f), 0.65f));
        }

        private void BuildCharacter()
        {
            var ch = new GameObject("Trader");
            ch.transform.SetParent(transform, false);
            ch.transform.localPosition = new Vector3(0.3f, 0, 0.4f);
            ch.transform.rotation = Quaternion.Euler(0, 35f, 0); // face the camera
            _character = ch.transform;
            var skin = Mat("skin", C(0.96f, 0.76f, 0.60f));
            // Legs + shoes
            Box(ch.transform, "LegL", new Vector3(-0.16f, 0.42f, 0), new Vector3(0.24f, 0.84f, 0.28f), Mat("pants", C(0.22f, 0.28f, 0.45f)));
            Box(ch.transform, "LegR", new Vector3(0.16f, 0.42f, 0), new Vector3(0.24f, 0.84f, 0.28f), Mat("pants", C(0.22f, 0.28f, 0.45f)));
            Box(ch.transform, "ShoeL", new Vector3(-0.16f, 0.07f, 0.06f), new Vector3(0.27f, 0.14f, 0.42f), Mat("shoes", C(0.95f, 0.95f, 0.97f)));
            Box(ch.transform, "ShoeR", new Vector3(0.16f, 0.07f, 0.06f), new Vector3(0.27f, 0.14f, 0.42f), Mat("shoes", C(0.95f, 0.95f, 0.97f)));
            // Torso (shirt color changes with clothing upgrades)
            _shirt = Box(ch.transform, "Torso", new Vector3(0, 1.22f, 0), new Vector3(0.72f, 0.82f, 0.44f),
                         Mat("shirtmain", C(0.30f, 0.62f, 0.95f))).GetComponent<MeshRenderer>();
            // Arms
            var armL = Box(ch.transform, "ArmL", new Vector3(-0.48f, 1.18f, 0), new Vector3(0.20f, 0.78f, 0.24f), Mat("shirtmain", C(0.30f, 0.62f, 0.95f)));
            var armR = Box(ch.transform, "ArmR", new Vector3(0.48f, 1.18f, 0), new Vector3(0.20f, 0.78f, 0.24f), Mat("shirtmain", C(0.30f, 0.62f, 0.95f)));
            armL.transform.rotation = Quaternion.Euler(0, 0, 8f);
            armR.transform.rotation = Quaternion.Euler(0, 0, -8f);
            Sph(ch.transform, "HandL", new Vector3(-0.54f, 0.78f, 0), 0.20f, skin);
            Sph(ch.transform, "HandR", new Vector3(0.54f, 0.78f, 0), 0.20f, skin);
            // Head + hair + eyes
            Sph(ch.transform, "Head", new Vector3(0, 1.95f, 0), 0.62f, skin);
            var hair = Sph(ch.transform, "Hair", new Vector3(0, 2.10f, -0.05f), 0.66f, Mat("hair", C(0.16f, 0.11f, 0.08f)));
            hair.transform.localScale = new Vector3(0.66f, 0.52f, 0.66f);
            Sph(ch.transform, "EyeL", new Vector3(-0.12f, 1.98f, 0.29f), 0.07f, Mat("eyes", C(0.08f, 0.08f, 0.10f)));
            Sph(ch.transform, "EyeR", new Vector3(0.12f, 1.98f, 0.29f), 0.07f, Mat("eyes", C(0.08f, 0.08f, 0.10f)));
        }

        // ------------------------------------------------------------- upgrades
        public void RefreshUpgrades(GameSession session)
        {
            var eco = session.Economy;
            if (_monitor2 != null) _monitor2.SetActive(eco.MonitorCount >= 2);
            if (_monitor3 != null) _monitor3.SetActive(eco.MonitorCount >= 3);
            if (_plant != null) _plant.SetActive(eco.Owns("plant"));
            if (_poster != null) _poster.SetActive(eco.Owns("poster"));
            if (_clothesRack != null) _clothesRack.SetActive(eco.Owns("clothes2"));
            if (_sofa != null) _sofa.SetActive(eco.RoomTier >= 2);
            if (_skyline != null) _skyline.SetActive(eco.RoomTier >= 2);
            if (_rug != null) _rug.GetComponent<MeshRenderer>().material =
                eco.Owns("rug2") ? Mat("rugpersian", C(0.55f, 0.18f, 0.30f)) : Mat("rug", C(0.75f, 0.35f, 0.38f));
            if (_blanket != null) _blanket.material =
                eco.Owns("bed2") ? Mat("blanketlux", C(0.85f, 0.65f, 0.25f)) : Mat("blanket", C(0.25f, 0.55f, 0.85f));
            if (_shirt != null) _shirt.material =
                eco.Owns("clothes3") ? Mat("suit", C(0.12f, 0.12f, 0.18f)) :
                eco.Owns("clothes2") ? Mat("designer", C(0.75f, 0.25f, 0.45f)) :
                Mat("shirtmain", C(0.30f, 0.62f, 0.95f));
            if (_wallBack != null) _wallBack.material =
                eco.RoomTier == 3 ? Mat("wallpent", C(0.88f, 0.84f, 0.92f)) :
                eco.RoomTier == 2 ? Mat("wallapt", C(0.88f, 0.92f, 0.88f)) :
                Mat("wall", C(0.93f, 0.88f, 0.80f));
            if (_pcGlow != null) _pcGlow.material =
                eco.PcTier >= 3 ? Mat("pcglow3", C(1f, 0.45f, 0.9f), 1.3f) :
                eco.PcTier == 2 ? Mat("pcglow2", C(0.3f, 0.95f, 0.6f), 1.2f) :
                Mat("pcglow", C(0.3f, 0.7f, 1f), 1.1f);
        }

        private void Update()
        {
            _time += Time.deltaTime;
            // Character idle bob + breathing
            if (_character != null)
            {
                var p = _character.localPosition;
                p.y = Mathf.Abs(Mathf.Sin(_time * 2.2f)) * 0.045f;
                _character.localPosition = p;
            }
            // TV color cycling (market news channel vibes)
            if (_tvScreen != null)
            {
                float hue = Mathf.Repeat(_time * 0.03f, 1f);
                var col = Color.HSVToRGB(hue, 0.55f, 0.95f);
                _tvScreen.material.SetColor("_EmissionColor", col * 0.85f);
                _tvScreen.material.color = col;
            }
            // Monitor chart bars dance
            for (int i = 0; i < _chartBars.Count; i++)
            {
                var bar = _chartBars[i];
                if (bar == null) continue;
                float h = 0.16f + (Mathf.Sin(_time * 2.4f + i * 1.35f) * 0.5f + 0.5f) * 0.34f;
                var s = bar.localScale; s.y = h; bar.localScale = s;
                var pos = bar.localPosition; pos.y = 0.40f + h / 2f; bar.localPosition = pos;
            }
        }
    }
}
