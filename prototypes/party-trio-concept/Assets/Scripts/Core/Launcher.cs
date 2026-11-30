// PROTOTYPE - NOT FOR PRODUCTION
// Question: do the three party-game concepts hold up in 3D with primitive-only art? Date: 2026-11-29
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PartyTrio.Core
{
    /// <summary>
    /// Entry point. Creates itself when Play starts in any scene (even the empty default one),
    /// owns the camera and light, shows the game menu and hosts the selected game.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class Launcher : MonoBehaviour
    {
        /// <summary>Shared camera.</summary>
        public Camera Cam { get; private set; }

        /// <summary>Shared directional light.</summary>
        public Light Sun { get; private set; }

        MiniGame current;
        GameObject stage;
        float stageT;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            // The project ships without a scene file. Whatever the open scene holds
            // (Unity's default camera and light) is switched off so only our objects render.
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects()) go.SetActive(false);
            new GameObject("PartyTrio Launcher").AddComponent<Launcher>();
        }

        void Awake()
        {
            Application.targetFrameRate = 60;
            var camGo = new GameObject("Camera");
            camGo.transform.SetParent(transform, false);
            camGo.tag = "MainCamera";
            Cam = camGo.AddComponent<Camera>();
            Cam.clearFlags = CameraClearFlags.SolidColor;
            Cam.farClipPlane = 600f;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<PostFx>();
            QualitySettings.shadowDistance = 90f;
            QualitySettings.antiAliasing = 4;

            var sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(transform, false);
            Sun = sunGo.AddComponent<Light>();
            Sun.type = LightType.Directional;
            Sun.shadows = LightShadows.Soft;

            ShowMenuLook();
        }

        void ShowMenuLook()
        {
            Look.Room(Cam, Prim.Hex("#0b0e18"), new Color(0.55f, 0.6f, 0.8f), new Color(0.4f, 0.42f, 0.6f), new Color(0.2f, 0.2f, 0.3f), 18f, 60f);
            Cam.transform.position = new Vector3(0, 2.2f, -14);
            Cam.transform.rotation = Quaternion.Euler(13, 0, 0);
            Cam.fieldOfView = 40f;
            Cam.nearClipPlane = 0.3f;
            Sun.color = Color.white;
            Sun.intensity = 1.1f;
            Sun.transform.rotation = Quaternion.Euler(48, -35, 0);
            BuildStage();
        }

        // Three small displays behind the menu, one per game. Skipped piece by piece when a model is missing.
        void BuildStage()
        {
            if (stage != null) Destroy(stage);
            stage = new GameObject("MenuStage");
            stage.transform.SetParent(transform, false);
            var root = stage.transform;
            Look.Skin(Prim.Box(root, "floor", new Vector3(0, -0.1f, 6), new Vector3(60, 0.2f, 40), Prim.Hex("#232a45")), Prim.Hex("#232a45"), Look.Tiles, 15, 10);
            Color[] cols = { Prim.Hex("#39d5ff"), Prim.Hex("#ffc145"), Prim.Hex("#7dff9b") };
            for (int i = 0; i < 3; i++)
            {
                var spin = new GameObject("spin" + i).transform;
                spin.SetParent(root, false);
                spin.localPosition = new Vector3((i - 1) * 5.6f, 0, 0);
                Prim.Cyl(spin, "podium", new Vector3(0, 0.06f, 0), 3.4f, 0.12f, Prim.Hex("#161b30"));
                Prim.Cyl(spin, "rim", new Vector3(0, 0.03f, 0), 3.6f, 0.06f, cols[i], 1f);
                if (i == 0)
                {
                    Prim.Person(spin, "a", cols[0], true).localPosition = new Vector3(-0.5f, 0.12f, 0);
                    Prim.Person(spin, "b", Prim.Hex("#ff5db1"), true).localPosition = new Vector3(0.6f, 0.12f, 0.3f);
                }
                else if (i == 1)
                {
                    var bike = new GameObject("bike").transform;
                    bike.SetParent(spin, false);
                    bike.localPosition = new Vector3(0, 0.12f, 0);
                    bike.localScale = Vector3.one * 0.62f;
                    Models.Spawn(bike, "bike3", Vector3.zero, Color.white);
                    Models.Spawn(bike, "wheel", new Vector3(0, 0.38f, 2.2f), Color.white);
                    Models.Spawn(bike, "wheel", new Vector3(0, 0.38f, -2.2f), Color.white);
                    string[] hex = { "#ff5d73", "#ffc145", "#4ee3c1" };
                    string[] riders = { "rider", "rider_b", "rider_c" };
                    for (int k = 0; k < 3; k++) Models.Spawn(bike, riders[k], new Vector3(0, 1.03f, 1.05f - k * 1.15f), Prim.Hex(hex[k]), 0f, 0.3f);
                }
                else
                {
                    var crate = Models.Spawn(spin, "crate", new Vector3(0, 0.62f, 0), Prim.Hex("#c79a55"));
                    var drone = Models.Spawn(spin, "drone", new Vector3(0, 2.2f, 0), cols[2], 0f, 0.6f);
                    if (drone != null)
                    {
                        drone.transform.localScale = Vector3.one * 0.8f;
                        for (int k = 0; k < 4; k++)
                        {
                            float a = (45 + k * 90) * Mathf.Deg2Rad;
                            Models.Spawn(drone.transform, "rotor", new Vector3(Mathf.Cos(a) * 1.25f, 0.2f, Mathf.Sin(a) * 1.25f), Color.white, k * 30f);
                        }
                        if (crate != null) Prim.Stretch(Prim.Box(spin, "chain", Vector3.zero, Vector3.one, Hud.Good, 1f).transform, spin.position + new Vector3(0, 2.0f, 0), spin.position + new Vector3(0, 1.15f, 0), 0.07f);
                    }
                }
            }
        }

        void Update()
        {
            Keys.BeginFrame();
            if (Keys.Down(KeyCode.M)) Sfx.Muted = !Sfx.Muted;
            if (current != null)
            {
                if (Keys.Down(KeyCode.Escape)) Quit();
                return;
            }
            if (stage != null)
            {
                stageT += Time.deltaTime;
                foreach (Transform t in stage.transform)
                    if (t.name.StartsWith("spin")) t.localRotation = Quaternion.Euler(0, 150 + stageT * 22f, 0);
            }
            if (Keys.Down(KeyCode.Alpha1)) Launch<PartyTrio.FinalCall.FinalCallGame>("FinalCall");
            if (Keys.Down(KeyCode.Alpha2)) Launch<PartyTrio.TteRiding.TteRidingGame>("TteRiding");
            if (Keys.Down(KeyCode.Alpha3)) Launch<PartyTrio.ChainDelivery.ChainDeliveryGame>("ChainDelivery");
        }

        void OnApplicationFocus(bool focus) { if (!focus) Keys.Reset(); }

        void Launch<T>(string goName) where T : MiniGame
        {
            Keys.Reset();
            if (stage != null) Destroy(stage);
            stage = null;
            var go = new GameObject(goName);
            current = go.AddComponent<T>();
            current.Host = this;
        }

        void Quit()
        {
            if (current != null) Destroy(current.gameObject);
            current = null;
            Keys.Reset();
            ShowMenuLook();
        }

        void OnGUI()
        {
            Keys.Feed(Event.current);
            Hud.Begin();
            if (current != null)
            {
                current.DrawHud();
                Hud.Text("Esc 목록으로   M 소리 " + (Sfx.Muted ? "켜기" : "끄기"), Hud.W - 300, Hud.H - 24, 290, 22, 13, Hud.Dim, TextAnchor.MiddleRight);
                return;
            }
            DrawMenu();
        }

        void DrawMenu()
        {
            float w = Hud.W;
            Hud.Text("파티 게임 3종", 0, 28, w, 56, 42, Hud.Ink, TextAnchor.MiddleCenter, true);
            Hud.Text("유니티 3D 프로토타입  ·  일행은 컴퓨터가 맡습니다", 0, 84, w, 26, 16, Hud.Dim, TextAnchor.MiddleCenter);
            string[] names = { "1. 파이널 콜", "2. 떼라이딩", "3. 사슬 배달" };
            string[] subs =
            {
                "매번 새로 만들어지는 공항에서 일행과 할 일을 나눠 끝내고 마감 전에 탑승합니다.",
                "3인용 자전거. 조향, 동력, 정비 중 한 자리를 맡습니다. 브레이크는 없습니다.",
                "서로 사슬로 묶인 드론들이 무거운 짐 하나를 거리를 따라 옆으로 날라 옥상에 배달합니다.",
            };
            string[] ctrl =
            {
                "마우스 시점|WASD 걷기|Shift 달리기|Space 일하기",
                "← → 핸들|Space 페달|↑ ↓ 기어|1~3 자리",
                "A/D 좌우|Space 위로|Q 아래로|2인용 IJKL",
            };
            Color[] cols = { Prim.Hex("#39d5ff"), Prim.Hex("#ffc145"), Prim.Hex("#7dff9b") };
            // the upper half of the screen is left to the three turning displays; cards sit under them
            float cw = 372, gap = 24, x0 = (w - (cw * 3 + gap * 2)) / 2, y = Hud.H - 330, ch = 286;
            for (int i = 0; i < 3; i++)
            {
                float x = x0 + i * (cw + gap);
                Hud.Card(x, y, cw, ch, new Color(0.05f, 0.06f, 0.12f, 0.92f));
                Hud.Card(x + 20, y + 20, 36, 36, cols[i], false);
                Hud.Text((i + 1).ToString(), x + 20, y + 20, 36, 36, 20, Prim.Hex("#0b0e18"), TextAnchor.MiddleCenter, true);
                Hud.Text(names[i].Substring(3), x + 68, y + 18, cw - 88, 40, 27, cols[i], TextAnchor.MiddleLeft, true);
                Hud.Text(subs[i], x + 22, y + 70, cw - 44, 70, 16, Hud.Ink);
                var keys = ctrl[i].Split('|');
                float kw = (cw - 44 - 8) / 2;
                for (int k = 0; k < keys.Length; k++)
                    Hud.Chip(x + 22 + (k % 2) * (kw + 8), y + 146 + (k / 2) * 34, kw, 28, keys[k], new Color(0.14f, 0.17f, 0.3f, 1f), Hud.Ink);
                if (Hud.Button(x + 22, y + ch - 62, cw - 44, 44, "시작  (" + (i + 1) + ")", 19))
                {
                    if (i == 0) Launch<PartyTrio.FinalCall.FinalCallGame>("FinalCall");
                    if (i == 1) Launch<PartyTrio.TteRiding.TteRidingGame>("TteRiding");
                    if (i == 2) Launch<PartyTrio.ChainDelivery.ChainDeliveryGame>("ChainDelivery");
                }
            }
            Hud.Text("M 소리 " + (Sfx.Muted ? "켜기" : "끄기"), 0, Hud.H - 34, w, 26, 14, Hud.Dim, TextAnchor.MiddleCenter);
        }
    }
}
