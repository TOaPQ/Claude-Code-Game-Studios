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

            var sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(transform, false);
            Sun = sunGo.AddComponent<Light>();
            Sun.type = LightType.Directional;
            Sun.shadows = LightShadows.Soft;

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            ShowMenuLook();
        }

        void ShowMenuLook()
        {
            Cam.backgroundColor = Prim.Hex("#0b0e18");
            Cam.transform.position = new Vector3(0, 2, -10);
            Cam.transform.rotation = Quaternion.identity;
            Cam.fieldOfView = 60f;
            RenderSettings.fog = false;
            RenderSettings.ambientLight = new Color(0.35f, 0.38f, 0.5f);
            Sun.color = Color.white;
            Sun.intensity = 1f;
            Sun.transform.rotation = Quaternion.Euler(50, -30, 0);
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
            if (Keys.Down(KeyCode.Alpha1)) Launch<PartyTrio.FinalCall.FinalCallGame>("FinalCall");
            if (Keys.Down(KeyCode.Alpha2)) Launch<PartyTrio.TteRiding.TteRidingGame>("TteRiding");
            if (Keys.Down(KeyCode.Alpha3)) Launch<PartyTrio.ChainDelivery.ChainDeliveryGame>("ChainDelivery");
        }

        void OnApplicationFocus(bool focus) { if (!focus) Keys.Reset(); }

        void Launch<T>(string goName) where T : MiniGame
        {
            Keys.Reset();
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
            Hud.Text("파티 게임 3종", 0, 50, w, 60, 44, Hud.Ink, TextAnchor.MiddleCenter, true);
            Hud.Text("유니티 3D 프로토타입 · 모든 그림은 기본 도형 · 일행은 컴퓨터가 맡습니다", 0, 112, w, 30, 18, Hud.Dim, TextAnchor.MiddleCenter);
            string[] names = { "1. 파이널 콜", "2. 떼라이딩", "3. 사슬 배달" };
            string[] subs =
            {
                "매번 새로 만들어지는 공항에서 일행과 할 일을 나눠 끝내고 마감 전에 탑승합니다.",
                "3인용 자전거. 조향, 동력, 정비 중 한 자리를 맡습니다. 브레이크는 없습니다.",
                "드론들이 사슬로 묶인 무거운 짐 하나를 빌딩 사이로 끌어올려 옥상에 배달합니다.",
            };
            string[] ctrl =
            {
                "1인칭 · 마우스 시점 · WASD 걷기 · Shift 달리기 · Space 일하기",
                "← → 핸들 · Space 페달 박자 · ↑ ↓ 기어 · 1~3 자리 바꾸기",
                "WASD 이동 · Space 위로 · Q 아래로 · 2인용은 IJKL, O, U",
            };
            Color[] cols = { Prim.Hex("#39d5ff"), Prim.Hex("#ffc145"), Prim.Hex("#7dff9b") };
            float cw = 360, gap = 30, x0 = (w - (cw * 3 + gap * 2)) / 2, y = 190;
            for (int i = 0; i < 3; i++)
            {
                float x = x0 + i * (cw + gap);
                Hud.Rect(x, y, cw, 360, Hud.Panel);
                Hud.Rect(x, y, cw, 6, cols[i]);
                Hud.Text(names[i], x + 24, y + 26, cw - 48, 40, 28, cols[i], TextAnchor.MiddleLeft, true);
                Hud.Text(subs[i], x + 24, y + 82, cw - 48, 110, 18, Hud.Ink);
                Hud.Text("조작", x + 24, y + 196, cw - 48, 24, 14, Hud.Dim);
                Hud.Text(ctrl[i], x + 24, y + 220, cw - 48, 60, 16, Hud.Ink);
                if (Hud.Button(x + 24, y + 292, cw - 48, 48, "시작 (" + (i + 1) + ")", 20))
                {
                    if (i == 0) Launch<PartyTrio.FinalCall.FinalCallGame>("FinalCall");
                    if (i == 1) Launch<PartyTrio.TteRiding.TteRidingGame>("TteRiding");
                    if (i == 2) Launch<PartyTrio.ChainDelivery.ChainDeliveryGame>("ChainDelivery");
                }
            }
            Hud.Text("M 소리 " + (Sfx.Muted ? "켜기" : "끄기"), 0, 590, w, 30, 15, Hud.Dim, TextAnchor.MiddleCenter);
        }
    }
}
